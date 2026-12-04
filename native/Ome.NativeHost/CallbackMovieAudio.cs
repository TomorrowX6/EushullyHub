using System.Runtime.InteropServices;
using Ome.Engine.Devices;

namespace Ome.NativeHost;

[StructLayout(LayoutKind.Sequential)]
public unsafe struct OmeMovieAudioCallbacks
{
    public delegate* unmanaged[Cdecl]<int, int, int, nint> Open;
    public delegate* unmanaged[Cdecl]<nint, void> Close;
    public delegate* unmanaged[Cdecl]<nint, int, void> Resume;
    public delegate* unmanaged[Cdecl]<nint, int> FreeFrames;
    public delegate* unmanaged[Cdecl]<nint, float*, int, int> Push;
    public delegate* unmanaged[Cdecl]<nint, double> Heard;
    public delegate* unmanaged[Cdecl]<nint, int> Underruns;
    public delegate* unmanaged[Cdecl]<nint, double, void> Rate;
}

internal sealed unsafe class CallbackMovieAudio(OmeMovieAudioCallbacks callbacks) : IAudioStreamDevice
{
    public IAudioStream Open(int sampleRate, AudioBus bus, bool muted)
    {
        nint handle = callbacks.Open != null ? callbacks.Open(sampleRate, (int)bus, muted ? 1 : 0) : 0;
        return new Stream(callbacks, handle);
    }

    private sealed class Stream(OmeMovieAudioCallbacks callbacks, nint stream) : IAudioStream
    {
        private readonly object _gate = new();
        private nint _stream = stream;
        public void StartHeld()
        {
            lock (_gate)
            {
                if (_stream != 0 && callbacks.Resume != null) callbacks.Resume(_stream, 0);
            }
        }
        public void Resume()
        {
            lock (_gate)
            {
                if (_stream != 0 && callbacks.Resume != null) callbacks.Resume(_stream, 1);
            }
        }
        public int FramesFree
        {
            get
            {
                lock (_gate)
                {
                    return _stream != 0 && callbacks.FreeFrames != null ? callbacks.FreeFrames(_stream) : 0;
                }
            }
        }
        public double HeardSeconds
        {
            get
            {
                lock (_gate)
                {
                    return _stream != 0 && callbacks.Heard != null ? callbacks.Heard(_stream) : 0.0;
                }
            }
        }
        public int Underruns
        {
            get
            {
                lock (_gate)
                {
                    return _stream != 0 && callbacks.Underruns != null ? callbacks.Underruns(_stream) : 0;
                }
            }
        }
        public bool Push(float[] interleaved, int offsetFrames, int frames)
        {
            if (frames == 0)
            {
                lock (_gate) return _stream != 0 && callbacks.Push != null;
            }
            if (interleaved == null || offsetFrames < 0 || frames < 0) return false;
            long neededSamples = ((long)offsetFrames + frames) * 2L;
            if (neededSamples > interleaved.Length) return false;
            lock (_gate)
            {
                if (_stream == 0 || callbacks.Push == null) return false;
                fixed (float* samples = interleaved)
                    return callbacks.Push(_stream, samples + (long)offsetFrames * 2L, frames) != 0;
            }
        }
        public bool PushSilence(int frames)
        {
            if (frames < 0) return false;
            lock (_gate)
            {
                if (_stream == 0 || callbacks.Push == null) return false;
                return callbacks.Push(_stream, null, frames) != 0;
            }
        }
        public void SetRate(double rate)
        {
            lock (_gate)
            {
                if (_stream != 0 && callbacks.Rate != null) callbacks.Rate(_stream, rate);
            }
        }
        public void Dispose()
        {
            lock (_gate)
            {
                nint s = _stream;
                if (s == 0) return;
                _stream = 0;
                if (callbacks.Close != null) callbacks.Close(s);
            }
        }
    }
}
