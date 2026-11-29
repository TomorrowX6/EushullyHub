using System.Runtime.InteropServices;

namespace Ome.NativeHost;

[StructLayout(LayoutKind.Sequential)]
public unsafe struct OmeHostCallbacks
{
    // Logging: level 0=info, 1=warn, 2=error
    public delegate* unmanaged[Cdecl]<int, byte*, void> LogMsg;

    // Audio device (IAudioDevice)
    // encoding: 0 = Wave, 1 = OggVorbis
    public delegate* unmanaged[Cdecl]<int, int, byte*, int, int, byte*, void> AudioLoad;
    public delegate* unmanaged[Cdecl]<int, int, float, int, void> AudioPlay;
    public delegate* unmanaged[Cdecl]<int, void> AudioStop;
    public delegate* unmanaged[Cdecl]<int, void> AudioUnload;
    public delegate* unmanaged[Cdecl]<int, int, void> AudioSetPaused;
    public delegate* unmanaged[Cdecl]<int, float, void> AudioSetVolume;
    public delegate* unmanaged[Cdecl]<int, float, void> AudioSetBusVolume;
    public delegate* unmanaged[Cdecl]<int, int, void> AudioSetBusMuted;
    public delegate* unmanaged[Cdecl]<int*, int*, int> AudioPollEnded;

    // Glyph rasterizer (FreeType2)
    public delegate* unmanaged[Cdecl]<byte*, byte*, int, int> FontRegisterMemory;
    public delegate* unmanaged[Cdecl]<
        int, byte*, int, int, int, int,
        int*, int*, int*, int*, int*, int*, int*,
        byte*, int, int> FontRasterize;

    // Cursor device (ICursorDevice)
    public delegate* unmanaged[Cdecl]<byte*, int, int, int, int, void> CursorSet;
    public delegate* unmanaged[Cdecl]<void> CursorClear;
    public delegate* unmanaged[Cdecl]<int, int, void> CursorWarp;

    // Window & shell dialogs
    public delegate* unmanaged[Cdecl]<int, void> WindowSetMode;
    public delegate* unmanaged[Cdecl]<byte*, byte*, int, void> DialogMessage;
    public delegate* unmanaged[Cdecl]<byte*, byte*, int, byte*, int, int> DialogTextEntry;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe struct OmeCreateConfig
{
    public byte* GameRoot;
    public byte* SaveDir;
    public byte* GameId;
    public byte* FontDirs;
    public int CodePage;       // 0 or 932 = CP932 (Shift-JIS), 936 = CP936 (GBK Chinese patch)
    public int Selftest;       // 1 = run built-in synthetic self-test scene
    public float InitialSpeed; // 1.0f default
}

internal static unsafe class NativeUtf8
{
    public static string? Read(byte* ptr)
        => ptr == null ? null : Marshal.PtrToStringUTF8((nint)ptr);

    public static int Write(string? value, byte* buf, int cap)
    {
        if (buf == null || cap <= 0) return 0;
        if (string.IsNullOrEmpty(value))
        {
            buf[0] = 0;
            return 0;
        }
        int maxBytes = cap - 1;
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(value);
        int count = Math.Min(bytes.Length, maxBytes);
        fixed (byte* src = bytes)
        {
            Buffer.MemoryCopy(src, buf, maxBytes, count);
        }
        buf[count] = 0;
        return count;
    }

    public static void CallWithUtf8(string text, Action<nint> action)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        byte[] nul = new byte[bytes.Length + 1];
        Buffer.BlockCopy(bytes, 0, nul, 0, bytes.Length);
        fixed (byte* ptr = nul)
        {
            action((nint)ptr);
        }
    }
}
