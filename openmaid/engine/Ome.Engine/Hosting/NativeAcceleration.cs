using System;
using System.Numerics;
using Ome.Engine.Devices;
using Ome.Engine.Sys4;

namespace Ome.Engine.Hosting;

/// <summary>
/// Optional native C/NEON acceleration hooks registered by the Switch Mono host so pixel-heavy
/// compositing, surface mutation, glyph drawing, and asset decompression bypass the Mono interpreter.
/// Null on NativeAOT platforms (Android/iOS/Linux/Desktop), where managed AOT code runs directly.
/// </summary>
public static class NativeAcceleration
{
    public delegate int LzssDecodeDelegate(ReadOnlySpan<byte> source, Span<byte> destination);

    public delegate void AgfConvertDelegate(
        ReadOnlySpan<byte> src, ReadOnlySpan<byte> alpha, ReadOnlySpan<uint> palette,
        Span<byte> dst, int width, int height, int srcStride, int bpp,
        bool hasAlpha, bool topDown, bool useSrcAlpha);

    public delegate int PngDecodeDelegate(
        ReadOnlySpan<byte> pngBytes, out int width, out int height, out byte[]? rgba);

    public delegate bool DrawGlyphDelegate(
        byte[] dst, int dstW, int dstH,
        ReadOnlySpan<byte> coverage, int maskW, int maskH, int maskStride,
        int originX, int originY, int baselineX, int baselineY,
        ReadOnlySpan<int> offsetsXy, bool monochrome, int coverageShift, int coverageAlphaMode,
        bool drawMain, long effectRgb, long textRgb);

    public delegate bool SurfaceFillRectDelegate(
        byte[] dst, int dstW, int dstH, int x, int y, int width, int height, byte alpha, long rgb);

    public delegate bool SurfaceCopyRectDelegate(
        byte[] src, int srcW, int srcH, byte[] dst, int dstW, int dstH,
        int sx, int sy, int sw, int sh, int dx, int dy);

    public delegate bool SurfaceBlitAlphaKeyDelegate(
        byte[] src, int srcW, int srcH, byte[] dst, int dstW, int dstH,
        int sx, int sy, int sw, int sh, int dx, int dy, long colorKey);

    public delegate bool SurfaceScaleBlitAlphaKeyDelegate(
        byte[] src, int srcW, int srcH, byte[] dst, int dstW, int dstH,
        int sx, int sy, int sw, int sh, int dx, int dy, int dw, int dh,
        long colorKey, int clipL, int clipT, int clipR, int clipB);

    public delegate bool SurfaceScaleCopyRectDelegate(
        byte[] src, int srcW, int srcH, byte[] dst, int dstW, int dstH,
        int sx, int sy, int sw, int sh, int dx, int dy, int dw, int dh,
        bool opaqueSource, int clipL, int clipT, int clipR, int clipB);

    public delegate bool SurfaceTintRectDelegate(
        byte[] src, int srcW, int srcH, byte[] dst, int dstW, int dstH,
        int x, int y, int w, int h, int alpha, long rgb);

    public delegate bool SurfaceBlendOverDelegate(
        byte[] src, int srcW, int srcH, byte[] bg, int bgW, int bgH, byte[] dst, int dstW, int dstH,
        int sx, int sy, int sw, int sh, int dx, int dy, int alpha, long srcColorKey);

    public delegate bool SurfaceMaskedBlendOverDelegate(
        byte[] mask, int maskW, int maskH,
        byte[] src, int srcW, int srcH, byte[] bg, int bgW, int bgH, byte[] dst, int dstW, int dstH,
        int sx, int sy, int sw, int sh, int dx, int dy);

    public delegate bool SurfaceMosaicRectDelegate(
        byte[] src, int srcW, int srcH, byte[] dst, int dstW, int dstH,
        int sx, int sy, int dx, int dy, int width, int height, int dot, bool opaque);

    public delegate bool MovieMaskExtractDelegate(
        byte[] src, int srcW, int srcH, byte[] dst, int dstW, int dstH);

    public delegate bool MovieMaskApplyDelegate(
        byte[] src, byte[] dst, int dstW, int dstH,
        ReadOnlySpan<byte> mask, int maskW, int maskH, int x, int y);

    public delegate uint Crc32Delegate(ReadOnlySpan<byte> data);

    public delegate bool RevealRectsDelegate(
        byte[] dst, byte[] src, int width, int height, ReadOnlySpan<FrameRect> rects);

    public delegate int AgercFindClashDelegate(
        int[] wallX, int[] wallY, int[] wallPoints, int[] wallBoxes, int[] wallPointCounts, int[] wallCollides,
        int wallCount, int fromX, int fromY, ref int toX, ref int toY, int radius, int radiusSquared,
        int startPoly, int startEdge, Span<int> outResult);

    public delegate int AgercPointInPolygonsDelegate(
        int[] points, int[] boxes, int[] pointCounts, int count, int x, int y);

    public delegate int LowerLeafDelegate(
        XMeshVertex[] vertices,
        int[] indices,
        int[] triMaterials,
        float[] materials,
        int materialCount,
        in Matrix4x4 viewProj,
        ReadOnlySpan<float> lights,
        int lightCount,
        float viewportW,
        float viewportH,
        float posX,
        float posY,
        float posZ,
        float rotYaw,
        float rotPitch,
        float rotRoll,
        float scale,
        float fade,
        float ambR,
        float ambG,
        float ambB,
        uint leafColorArgb,
        Span<FramePolygonVertex> outVerts);

    public static Action<byte[], int, uint>? FillU32;
    public static Action<byte[], int>? SetAlphaOpaque;
    public static Func<byte[], int, bool>? HasNonOpaqueAlpha;
    public static Action<byte[], int, int, int>? Mosaic;
    public static SurfaceMosaicRectDelegate? MosaicRect;
    public static RevealRectsDelegate? RevealRects;
    public static Crc32Delegate? Crc32Msb;
    public static Crc32Delegate? Crc32Reflected;
    public static LzssDecodeDelegate? LzssDecode;
    public static AgfConvertDelegate? AgfConvert;
    public static PngDecodeDelegate? PngDecode;
    public static DrawGlyphDelegate? DrawGlyph;
    public static SurfaceFillRectDelegate? SurfaceFillRect;
    public static SurfaceCopyRectDelegate? SurfaceCopyRect;
    public static SurfaceBlitAlphaKeyDelegate? SurfaceBlitAlphaKey;
    public static SurfaceScaleBlitAlphaKeyDelegate? SurfaceScaleBlitAlphaKey;
    public static SurfaceScaleCopyRectDelegate? SurfaceScaleCopyRect;
    public static SurfaceTintRectDelegate? SurfaceTintRect;
    public static SurfaceBlendOverDelegate? SurfaceAlphaBlendOver;
    public static SurfaceBlendOverDelegate? SurfaceAdditiveBlendOver;
    public static SurfaceMaskedBlendOverDelegate? SurfaceMaskedBlendOver;
    public static MovieMaskExtractDelegate? MovieMaskExtract;
    public static MovieMaskApplyDelegate? MovieMaskApply;
    public static LowerLeafDelegate? LowerLeaf;
    public static AgercFindClashDelegate? AgercFindClash;
    public static AgercPointInPolygonsDelegate? AgercPointInPolygons;
    public static Action? ConfigureEngineThread;

    /// <summary>True when Switch native C/NEON acceleration hooks are registered (Switch Mono interpreter).</summary>
    public static bool IsAvailable =>
        FillU32 != null || Mosaic != null || MosaicRect != null || RevealRects != null || LowerLeaf != null
        || SurfaceFillRect != null || DrawGlyph != null
        || Ome.Engine.Model.SoftwareAffineRasterizer.NativeBlit != null;
}
