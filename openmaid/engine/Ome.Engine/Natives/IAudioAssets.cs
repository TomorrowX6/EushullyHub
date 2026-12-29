using Ome.Engine.Devices;
using Ome.Engine.Model;
using Ome.Engine.Sys4;

namespace Ome.Engine.Natives;

/// <summary>An open audio asset stream for zero-LOH streaming into an <see cref="IStreamedAudioDevice"/>.</summary>
public readonly record struct AudioAssetStream(string Name, AudioEncoding Encoding, Stream Stream, long ByteLength) : IDisposable
{
    public void Dispose() => Stream.Dispose();
}

/// <summary>Where the audio native finds a sound: native's three resolvers (docs/asset-resolution-re.md). Each answers
/// null for a sound the game does not have or that cannot be read.</summary>
public interface IAudioAssets
{
    /// <summary>A BGM track by its direct-name number (op 0xbf: BGM005 for 5, with its catalog audio extension).</summary>
    AudioClip? Bgm(long trackId);

    /// <summary>A voice by its packed catalog id (ops 0xc4, 0x1bd and 0x2c0).</summary>
    AudioClip? Voice(long voiceId);

    /// <summary>A sound effect by its packed resource id (op 0xb4).</summary>
    AudioClip? SoundEffect(long resourceId);

    /// <summary>Optionally opens a BGM track as a stream for <see cref="IStreamedAudioDevice"/> hosts to avoid large
    /// managed LOH allocations on uncompressed WAV BGMs.</summary>
    AudioAssetStream? TryOpenBgmStream(long trackId) => null;

    /// <summary>Optionally opens an oversized non-cached sound effect as a stream for <see cref="IStreamedAudioDevice"/>.</summary>
    AudioAssetStream? TryOpenLargeSoundEffectStream(long resourceId) => null;

    /// <summary>Resolves a sound effect's filename for error reporting without reading its payload.</summary>
    string? SoundEffectName(long resourceId) => SoundEffect(resourceId)?.Name;

    /// <summary>Clears cached audio assets and notifies host memory-pressure recovery before retrying a failed read.</summary>
    void RecoverMemoryPressure() { }
}

/// <summary>No sounds: every lookup answers null.</summary>
public sealed class NoAudioAssets : IAudioAssets
{
    public static readonly NoAudioAssets Instance = new();

    public AudioClip? Bgm(long trackId) => null;
    public AudioClip? Voice(long voiceId) => null;
    public AudioClip? SoundEffect(long resourceId) => null;
}

/// <summary>A game's sounds through its <see cref="ResourceMap"/>. A file that cannot be read is reported through
/// <paramref name="warn"/> and answers null. Short sound effects (up to <see cref="MaxCachedSoundEffectBytes"/>) are
/// kept in a byte-budgeted LRU cache so repeated UI and battle SFX avoid redundant archive reads and allocations; BGM,
/// voices, and oversized clips bypass the cache.</summary>
public sealed class ResourceAudioAssets : IAudioAssets
{
    /// <summary>Default byte budget for cached short sound effects (12 MiB).</summary>
    public const long DefaultSoundEffectCacheBudgetBytes = 12L << 20;

    /// <summary>Maximum payload size for a sound effect to enter the LRU cache (512 KiB).</summary>
    public const int MaxCachedSoundEffectBytes = 512 << 10;

    /// <summary>Default byte budget for cached short voices (4 MiB).</summary>
    public const long DefaultVoiceCacheBudgetBytes = 4L << 20;

    /// <summary>Maximum payload size for a voice clip to enter the LRU cache (512 KiB).</summary>
    public const int MaxCachedVoiceBytes = 512 << 10;

    private readonly ResourceMap _resources;
    private readonly Action<string>? _warn;
    private readonly ByteBudgetCache<int, AudioClip> _sfxCache;
    private readonly ByteBudgetCache<int, AudioClip> _voiceCache;
    private readonly int _maxCachedSoundEffectBytes;
    private readonly int _maxCachedVoiceBytes;
    private readonly object _sfxCacheLock = new();
    private readonly object _voiceCacheLock = new();
    private Action? _onMemoryPressure;

    public ResourceAudioAssets(
        ResourceMap resources,
        Action<string>? warn = null,
        long soundEffectCacheBudgetBytes = DefaultSoundEffectCacheBudgetBytes,
        int maxCachedSoundEffectBytes = MaxCachedSoundEffectBytes,
        Action? onMemoryPressure = null,
        long voiceCacheBudgetBytes = 0,
        int maxCachedVoiceBytes = MaxCachedVoiceBytes)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentOutOfRangeException.ThrowIfNegative(soundEffectCacheBudgetBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxCachedSoundEffectBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(voiceCacheBudgetBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxCachedVoiceBytes);
        _resources = resources;
        _warn = warn;
        _sfxCache = new ByteBudgetCache<int, AudioClip>(soundEffectCacheBudgetBytes);
        _voiceCache = new ByteBudgetCache<int, AudioClip>(voiceCacheBudgetBytes);
        _maxCachedSoundEffectBytes = maxCachedSoundEffectBytes;
        _maxCachedVoiceBytes = maxCachedVoiceBytes;
        _onMemoryPressure = onMemoryPressure;
    }

    /// <summary>Registers a memory-pressure recovery handler invoked once before retrying an OOM audio read.</summary>
    public void SetMemoryPressureHandler(Action? handler) => _onMemoryPressure = handler;

    public long CachedSoundEffectBytes
    {
        get { lock (_sfxCacheLock) return _sfxCache.Bytes; }
    }

    public int CachedSoundEffectCount
    {
        get { lock (_sfxCacheLock) return _sfxCache.Count; }
    }

    public long CachedVoiceBytes
    {
        get { lock (_voiceCacheLock) return _voiceCache.Bytes; }
    }

    public int CachedVoiceCount
    {
        get { lock (_voiceCacheLock) return _voiceCache.Count; }
    }

    public void ClearSoundEffectCache()
    {
        lock (_sfxCacheLock) _sfxCache.Clear();
    }

    public void ClearVoiceCache()
    {
        lock (_voiceCacheLock) _voiceCache.Clear();
    }

    public AudioClip? Bgm(long trackId) => Read(_resources.ResolveBgm(trackId));

    public AudioClip? Voice(long voiceId)
    {
        AssetEntry? asset = _resources.ResolveVoice(voiceId);
        if (asset == null) return null;

        bool cacheEnabled = _voiceCache.BudgetBytes > 0 && _maxCachedVoiceBytes > 0;
        if (cacheEnabled)
        {
            lock (_voiceCacheLock)
            {
                if (_voiceCache.TryGet(asset.PackedId, out AudioClip? cached))
                    return cached;
            }
        }

        AudioClip? clip = Read(asset);
        if (cacheEnabled && clip != null
            && clip.Bytes.Length <= _maxCachedVoiceBytes
            && clip.Bytes.LongLength <= _voiceCache.BudgetBytes)
        {
            lock (_voiceCacheLock)
            {
                _voiceCache.Set(asset.PackedId, clip, clip.Bytes.LongLength);
                _voiceCache.Trim();
            }
        }
        return clip;
    }

    public AudioAssetStream? TryOpenBgmStream(long trackId) => TryOpenStream(_resources.ResolveBgm(trackId));

    public string? SoundEffectName(long resourceId) => _resources.ResolveSoundEffect(resourceId)?.Name;

    public void RecoverMemoryPressure()
    {
        ClearSoundEffectCache();
        ClearVoiceCache();
        _onMemoryPressure?.Invoke();
    }

    public AudioAssetStream? TryOpenLargeSoundEffectStream(long resourceId)
    {
        AssetEntry? asset = _resources.ResolveSoundEffect(resourceId);
        if (asset == null || asset.Size <= _maxCachedSoundEffectBytes) return null;
        return TryOpenStream(asset);
    }

    public AudioClip? SoundEffect(long resourceId)
    {
        AssetEntry? asset = _resources.ResolveSoundEffect(resourceId);
        if (asset == null) return null;

        bool cacheEnabled = _sfxCache.BudgetBytes > 0 && _maxCachedSoundEffectBytes > 0;
        if (cacheEnabled)
        {
            lock (_sfxCacheLock)
            {
                if (_sfxCache.TryGet(asset.PackedId, out AudioClip? cached))
                    return cached;
            }
        }

        AudioClip? clip = Read(asset);
        if (cacheEnabled && clip != null
            && clip.Bytes.Length <= _maxCachedSoundEffectBytes
            && clip.Bytes.LongLength <= _sfxCache.BudgetBytes)
        {
            lock (_sfxCacheLock)
            {
                _sfxCache.Set(asset.PackedId, clip, clip.Bytes.LongLength);
                _sfxCache.Trim();
            }
        }
        return clip;
    }

    private AudioAssetStream? TryOpenStream(AssetEntry? asset)
    {
        if (asset == null) return null;
        try
        {
            (string name, Stream stream, long byteLength) = _resources.OpenAudioStream(asset);
            if (byteLength <= 0 || byteLength > int.MaxValue)
            {
                stream.Dispose();
                return null;
            }
            return new AudioAssetStream(name, EncodingOf(name), stream, byteLength);
        }
        catch (Exception e)
        {
            _warn?.Invoke($"audio open failed {asset.Name}: {e.Message}");
            return null;
        }
    }

    private AudioClip? Read(AssetEntry? asset)
    {
        if (asset == null) return null;
        try
        {
            AudioPayload payload = _resources.ReadAudio(asset);
            return new AudioClip(payload.Name, payload.Bytes, EncodingOf(payload.Name));
        }
        catch (OutOfMemoryException)
        {
            ClearSoundEffectCache();
            ClearVoiceCache();
            try { _onMemoryPressure?.Invoke(); }
            catch (OutOfMemoryException) { }
            try
            {
                AudioPayload payload = _resources.ReadAudio(asset);
                return new AudioClip(payload.Name, payload.Bytes, EncodingOf(payload.Name));
            }
            catch (Exception e)
            {
                _warn?.Invoke($"audio read failed {asset.Name}: {e.Message}");
                return null;
            }
        }
        catch (Exception e)
        {
            _warn?.Invoke($"audio read failed {asset.Name}: {e.Message}");
            return null;
        }
    }

    // Audio assets can be Ogg Vorbis, RIFF wave, or xWMA (AGE 4.72+).
    private static AudioEncoding EncodingOf(string name)
        => name.EndsWith(".OGG", StringComparison.OrdinalIgnoreCase) ? AudioEncoding.OggVorbis
         : name.EndsWith(".XWM", StringComparison.OrdinalIgnoreCase) ? AudioEncoding.Xwma
         : AudioEncoding.Wave;
}
