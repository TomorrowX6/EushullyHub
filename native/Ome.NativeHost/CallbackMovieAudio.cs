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
        private nint _stream = stream;
        public void StartHeld()
        {
            nint s = Volatile.Read(ref _stream);
            if (s != 0 && callbacks.Resume != null) callbacks.Resume(s, 0);
        }
        public void Resume()
        {
            nint s = Volatile.Read(ref _stream);
            if (s != 0 && callbacks.Resume != null) callbacks.Resume(s, 1);
        }
        public int FramesFree
        {
            get
            {
                nint s = Volatile.Read(ref _stream);
                return s != 0 && callbacks.FreeFrames != null ? callbacks.FreeFrames(s) : 0;
            }
        }
        public double HeardSeconds
        {
            get
            {
                nint s = Volatile.Read(ref _stream);
                return s != 0 && callbacks.Heard != null ? callbacks.Heard(s) : 0.0;
            }
        }
        public int Underruns
        {
            get
            {
                nint s = Volatile.Read(ref _stream);
                return s != 0 && callbacks.Underruns != null ? callbacks.Underruns(s) : 0;
            }
        }
        public bool Push(float[] interleaved, int offsetFrames, int frames)
        {
            nint s = Volatile.Read(ref _stream);
            if (s == 0 || callbacks.Push == null) return false;
            if (frames == 0) return true;
            if (interleaved == null || offsetFrames < 0 || frames < 0) return false;
            long neededSamples = ((long)offsetFrames + frames) * 2L;
            if (neededSamples > interleaved.Length) return false;
            fixed (float* samples = interleaved)
                return callbacks.Push(s, samples + (long)offsetFrames * 2L, frames) != 0;
        }
        public bool PushSilence(int frames)
        {
            nint s = Volatile.Read(ref _stream);
            if (s == 0 || callbacks.Push == null || frames < 0) return false;
            return callbacks.Push(s, null, frames) != 0;
        }
        public void SetRate(double rate)
        {
            nint s = Volatile.Read(ref _stream);
            if (s != 0 && callbacks.Rate != null) callbacks.Rate(s, rate);
        }
        public void Dispose()
        {
            nint s = Interlocked.Exchange(ref _stream, 0);
            if (s == 0) return;
            if (callbacks.Close != null) callbacks.Close(s);
        }
    }
}
