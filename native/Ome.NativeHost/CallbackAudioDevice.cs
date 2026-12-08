using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Ome.Engine.Devices;

namespace Ome.NativeHost;

/// <summary>
/// IAudioDevice implementation bridging OpenMaidEngine's Audio native directly to the C SDL2 float mixer.
/// Thread-safe: Load/Play/Stop/etc. may be invoked from the engine thread while TryTakeEnded polls ended plays.
/// Implements <see cref="IStreamedAudioDevice"/> so large WAV BGM files stream directly into transient native memory
/// with zero managed Large Object Heap allocations.
/// </summary>
internal sealed unsafe class CallbackAudioDevice : IAudioDevice, IStreamedAudioDevice
{
    // Rate-limit native mutex-acquiring AudioPollEnded P/Invoke calls on empty polls (~1 ms)
    // so VM instruction-boundary ticks (100k-500k ops/sec) do not storm SDL_LockMutex.
    private static readonly long EmptyPollIntervalTicks = Math.Max(1, Stopwatch.Frequency / 1000);
    private const int StreamCopyChunkBytes = 64 * 1024;

    private readonly OmeHostCallbacks _cbs;
    private readonly ConcurrentQueue<AudioChannelEnded> _ended = new();
    private long _nextPollTimestamp;

    public CallbackAudioDevice(OmeHostCallbacks cbs)
    {
        _cbs = cbs;
    }

    public bool TryLoadStream(int channel, AudioBus bus, string name, AudioEncoding encoding, Stream stream, long byteLength)
    {
        if (_cbs.AudioLoad == null) return true;
        if (byteLength <= 0 || byteLength > int.MaxValue) return false;
        int totalBytes = (int)byteLength;
        byte* nativeBuf = null;
        byte[]? chunk = null;
        try
        {
            // Release any previous clip on this channel before allocating the transient native input buffer
            // so switching large WAV BGM tracks never holds 3 copies live simultaneously.
            if (_cbs.AudioUnload != null)
                _cbs.AudioUnload(channel);

            chunk = ArrayPool<byte>.Shared.Rent(Math.Min(StreamCopyChunkBytes, totalBytes));
            nativeBuf = (byte*)NativeMemory.Alloc((nuint)totalBytes);
            int offset = 0;
            while (offset < totalBytes)
            {
                int toRead = Math.Min(chunk.Length, totalBytes - offset);
                int read = stream.Read(chunk, 0, toRead);
                if (read <= 0) return false;
                Marshal.Copy(chunk, 0, (nint)(nativeBuf + offset), read);
                offset += read;
            }
            int enc = encoding switch
            {
                AudioEncoding.OggVorbis => 1,
                AudioEncoding.Xwma => 2,
                _ => 0,
            };
            byte[] nameBytes = Encoding.UTF8.GetBytes((name ?? "") + "\0");
            fixed (byte* pName = nameBytes)
            {
                _cbs.AudioLoad(channel, (int)bus, nativeBuf, totalBytes, enc, pName);
            }
            return true;
        }
        catch (Exception ex) when (ex is OutOfMemoryException
                                       or IOException
                                       or InvalidDataException
                                       or ObjectDisposedException
                                       or UnauthorizedAccessException
                                       or NotSupportedException)
        {
            return false;
        }
        finally
        {
            if (nativeBuf != null) NativeMemory.Free(nativeBuf);
            if (chunk != null) ArrayPool<byte>.Shared.Return(chunk);
        }
    }

    public void Load(int channel, AudioBus bus, AudioClip clip)
    {
        if (_cbs.AudioLoad == null) return;
        int enc = clip.Encoding switch
        {
            AudioEncoding.OggVorbis => 1,
            AudioEncoding.Xwma => 2,
            _ => 0,
        };
        byte[] nameBytes = Encoding.UTF8.GetBytes((clip.Name ?? "") + "\0");
        byte[] payload = clip.Bytes;
        fixed (byte* pData = payload)
        fixed (byte* pName = nameBytes)
        {
            _cbs.AudioLoad(channel, (int)bus, pData, payload.Length, enc, pName);
        }
    }

    public void Play(int channel, bool loop, float volumeDb, int playId)
    {
        Volatile.Write(ref _nextPollTimestamp, 0);
        if (_cbs.AudioPlay == null)
        {
            _ended.Enqueue(new AudioChannelEnded(channel, playId));
            return;
        }
        _cbs.AudioPlay(channel, loop ? 1 : 0, volumeDb, playId);
    }

    public void Stop(int channel)
    {
        Volatile.Write(ref _nextPollTimestamp, 0);
        if (_cbs.AudioStop != null) _cbs.AudioStop(channel);
    }

    public void Unload(int channel)
    {
        Volatile.Write(ref _nextPollTimestamp, 0);
        if (_cbs.AudioUnload != null) _cbs.AudioUnload(channel);
    }

    public void SetPaused(int channel, bool paused)
    {
        if (_cbs.AudioSetPaused != null) _cbs.AudioSetPaused(channel, paused ? 1 : 0);
    }

    public void SetVolume(int channel, float volumeDb)
    {
        if (_cbs.AudioSetVolume != null) _cbs.AudioSetVolume(channel, volumeDb);
    }

    public void SetBusVolume(AudioBus bus, float volumeDb)
    {
        if (_cbs.AudioSetBusVolume != null) _cbs.AudioSetBusVolume((int)bus, volumeDb);
    }

    public void SetBusMuted(AudioBus bus, bool muted)
    {
        if (_cbs.AudioSetBusMuted != null) _cbs.AudioSetBusMuted((int)bus, muted ? 1 : 0);
    }

    public bool TryTakeEnded(out AudioChannelEnded ended)
    {
        if (_ended.TryDequeue(out ended)) return true;
        if (_cbs.AudioPollEnded != null)
        {
            long now = Stopwatch.GetTimestamp();
            if (now >= Volatile.Read(ref _nextPollTimestamp))
            {
                int ch = 0, playId = 0;
                if (_cbs.AudioPollEnded(&ch, &playId) != 0)
                {
                    ended = new AudioChannelEnded(ch, playId);
                    return true;
                }
                Volatile.Write(ref _nextPollTimestamp, now + EmptyPollIntervalTicks);
            }
        }
        ended = default;
        return false;
    }
}
