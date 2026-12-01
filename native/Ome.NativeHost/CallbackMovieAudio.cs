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
        => new Stream(callbacks, callbacks.Open(sampleRate, (int)bus, muted ? 1 : 0));

    private sealed class Stream(OmeMovieAudioCallbacks callbacks, nint stream) : IAudioStream
    {
        private nint _stream = stream;
        public void StartHeld() => callbacks.Resume(_stream, 0);
        public void Resume() => callbacks.Resume(_stream, 1);
        public int FramesFree => callbacks.FreeFrames(_stream);
        public double HeardSeconds => callbacks.Heard(_stream);
        public int Underruns => callbacks.Underruns(_stream);
        public bool Push(float[] interleaved, int offsetFrames, int frames)
        {
            fixed (float* samples = interleaved)
                return callbacks.Push(_stream, samples + offsetFrames * 2, frames) != 0;
        }
        public bool PushSilence(int frames) => callbacks.Push(_stream, null, frames) != 0;
        public void SetRate(double rate) => callbacks.Rate(_stream, rate);
        public void Dispose()
        {
            if (_stream == 0) return;
            callbacks.Close(_stream);
            _stream = 0;
        }
    }
}
