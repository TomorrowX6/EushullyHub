using System.Runtime.InteropServices;
using System.Text.Unicode;

namespace Ome.NativeHost;

internal static class OmeGpuConsts
{
    public const uint BlendOpaque      = 0;
    public const uint BlendAlpha       = 1;
    public const uint BlendAdditive    = 2;
    public const uint BlendSubtractive = 3;
    public const uint BlendCopy        = 4;
    public const uint BlendCopyAll     = 5;

    public const uint FilterNearest    = 0;
    public const uint FilterLinear     = 1;

    public const uint CmdQuads         = 0;
    public const uint CmdPolygon       = 1;

    public const int TransNone         = 0;
    public const int TransFade         = 1;
    public const int TransPatterned    = 2;
    public const int TransMosaic       = 3;
}

[StructLayout(LayoutKind.Sequential)]
public struct OmeGpuQuadVertex
{
    public float X, Y;
    public float U, V;
    public float MR, MG, MB, MA;
    public float LR, LG, LB, LS;
}

[StructLayout(LayoutKind.Sequential)]
public struct OmeGpuPolyVertex
{
    public float X, Y;
    public float U, V;
    public float R, G, B, A;
}

[StructLayout(LayoutKind.Sequential)]
public struct OmeGpuDrawCmd
{
    public ulong Tex0;
    public ulong Tex1;
    public uint Kind;
    public uint Blend;
    public uint Filter;
    public uint Offset;
    public uint Count;
    public uint Pad;
}

[StructLayout(LayoutKind.Sequential)]
public struct OmeGpuRect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe struct OmeGpuFrame
{
    public int CanvasW;
    public int CanvasH;
    public uint BackgroundRgb;
    public int PreserveExisting;

    public OmeGpuQuadVertex* QuadVerts;
    public int QuadVertCount;
    public int Pad0;

    public OmeGpuPolyVertex* PolyVerts;
    public int PolyVertCount;
    public int Pad1;

    public OmeGpuDrawCmd* Cmds;
    public int CmdCount;
    public int TargetCmdCount;

    public int TransitionKind;
    public uint TransitionOverlayRgb;
    public int TransitionAlpha;
    public int TransitionMosaicDot;

    public OmeGpuRect* RevealRects;
    public int RevealRectCount;
    public int Pad2;
}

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

    // Optional GPU renderer callbacks (null = software ReferenceRenderer fallback)
    public delegate* unmanaged[Cdecl]<ulong, int, int, byte*, int, int> GpuTexUpload;
    public delegate* unmanaged[Cdecl]<ulong, void> GpuTexDelete;
    public delegate* unmanaged[Cdecl]<OmeGpuFrame*, void> GpuSubmitFrame;

    // Optional AI live text capture & in-place translation callbacks (null = disabled)
    public delegate* unmanaged[Cdecl]<int, byte*, int, void> AiTextCaptured;
    public delegate* unmanaged[Cdecl]<byte*, int, int, byte*, int, int> AiTranslateSync;
    public delegate* unmanaged[Cdecl]<byte*, int, int, void> AiPrefetchBatch;
}

[StructLayout(LayoutKind.Sequential)]
public unsafe struct OmeCreateConfig
{
    public byte* GameRoot;
    public byte* SaveDir;
    public byte* GameId;
    public byte* FontDirs;
    public int CodePage;       // 0 = Auto-detect (CP932 / CP936 / UTF-8), 932 = CP932 (Shift-JIS), 936 = CP936 (GBK), 65001 = UTF-8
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
        if (string.IsNullOrEmpty(value) || cap == 1)
        {
            buf[0] = 0;
            return 0;
        }
        int maxBytes = cap - 1;
        // Zero-allocation UTF-8 conversion that stops cleanly at a codepoint boundary.
        Utf8.FromUtf16(
            value.AsSpan(),
            new Span<byte>(buf, maxBytes),
            out _,
            out int written,
            replaceInvalidSequences: true,
            isFinalBlock: true);
        buf[written] = 0;
        return written;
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
