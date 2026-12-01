using Ome.Engine.Devices;
using Ome.Engine.Model;
using Ome.Engine.Sys4;

namespace Ome.Engine.Natives;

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

    private readonly ResourceMap _resources;
    private readonly Action<string>? _warn;
    private readonly ByteBudgetCache<int, AudioClip> _sfxCache;
    private readonly int _maxCachedSoundEffectBytes;
    private readonly object _sfxCacheLock = new();

    public ResourceAudioAssets(
        ResourceMap resources,
        Action<string>? warn = null,
        long soundEffectCacheBudgetBytes = DefaultSoundEffectCacheBudgetBytes,
        int maxCachedSoundEffectBytes = MaxCachedSoundEffectBytes)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentOutOfRangeException.ThrowIfNegative(soundEffectCacheBudgetBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxCachedSoundEffectBytes);
        _resources = resources;
        _warn = warn;
        _sfxCache = new ByteBudgetCache<int, AudioClip>(soundEffectCacheBudgetBytes);
        _maxCachedSoundEffectBytes = maxCachedSoundEffectBytes;
    }

    public long CachedSoundEffectBytes
    {
        get { lock (_sfxCacheLock) return _sfxCache.Bytes; }
    }

    public int CachedSoundEffectCount
    {
        get { lock (_sfxCacheLock) return _sfxCache.Count; }
    }

    public void ClearSoundEffectCache()
    {
        lock (_sfxCacheLock) _sfxCache.Clear();
    }

    public AudioClip? Bgm(long trackId) => Read(_resources.ResolveBgm(trackId));

    public AudioClip? Voice(long voiceId) => Read(_resources.ResolveVoice(voiceId));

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

    private AudioClip? Read(AssetEntry? asset)
    {
        if (asset == null) return null;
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

    // Audio assets can be Ogg Vorbis, RIFF wave, or xWMA (AGE 4.72+).
    private static AudioEncoding EncodingOf(string name)
        => name.EndsWith(".OGG", StringComparison.OrdinalIgnoreCase) ? AudioEncoding.OggVorbis
         : name.EndsWith(".XWM", StringComparison.OrdinalIgnoreCase) ? AudioEncoding.Xwma
         : AudioEncoding.Wave;
}
