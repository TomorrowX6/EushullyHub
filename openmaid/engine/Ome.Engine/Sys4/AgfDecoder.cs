using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Ome.Engine.Model;

namespace Ome.Engine.Sys4;

/// <summary>
/// Platform-neutral Eushully AGF decoder. Format algorithm ported from GARbro's MIT-licensed
/// ArcFormats/Eushully/ImageAGF.cs (Copyright (C) 2015 morkt).
/// Uses <see cref="ArrayPool{T}"/> for temporary decompressed info/pixel/alpha sections and specialized
/// 32-bit pixel conversion loops to avoid Large Object Heap churn and per-pixel branching.
/// </summary>
public static class AgfDecoder
{
    private const int OuterHeaderSize = 0x18;
    // Small sections use ArrayPool<byte>.Shared; large sections (>256 KiB) must NOT rent power-of-two LOH buckets
    // from ArrayPool.Shared (which can pin 60+ MiB across 2/4/8/16/32 MiB buckets on Android). Instead keep a single
    // reusable bounded scratch slot per section role (<=16 MiB pixel for large scrolling HD maps, <=2 MiB alpha) and
    // let oversized one-offs be GC'd.
    private const int SmallArrayPoolMaxBytes = 256 * 1024;
    private const int MaxRetainedPixelScratchBytes = 16 * 1024 * 1024;
    private const int MaxRetainedAlphaScratchBytes = 2 * 1024 * 1024;
    private const int ScratchRoundGranularity = 512 * 1024;

    private static byte[]? s_pixelScratch;
    private static byte[]? s_alphaScratch;

    /// <summary>Releases retained large AGF decompression scratch buffers under memory pressure.</summary>
    public static void ReleaseScratchBuffers()
    {
        Interlocked.Exchange(ref s_pixelScratch, null);
        Interlocked.Exchange(ref s_alphaScratch, null);
    }

    /// <summary>
    /// Probes an AGF, BMP, or PNG image's dimensions by reading only its outer header and (for AGF) its small
    /// information section (typically 56–1,080 bytes), avoiding full RGBA LOH decoding during <c>LoadSurface</c>.
    /// </summary>
    public static bool TryProbeDimensions(
        ReadOnlySpan<byte> initialHeader, Stream stream, bool allowBmpAsAgf, out int width, out int height)
    {
        width = 0;
        height = 0;
        // PNG: 8-byte signature + 4-byte IHDR length + "IHDR" + big-endian width (4) + height (4) = 24 bytes.
        if (initialHeader.Length >= 24
            && initialHeader[0] == 0x89 && initialHeader[1] == (byte)'P'
            && initialHeader[2] == (byte)'N' && initialHeader[3] == (byte)'G'
            && initialHeader[4] == 0x0d && initialHeader[5] == 0x0a
            && initialHeader[6] == 0x1a && initialHeader[7] == 0x0a
            && initialHeader[12] == (byte)'I' && initialHeader[13] == (byte)'H'
            && initialHeader[14] == (byte)'D' && initialHeader[15] == (byte)'R')
        {
            int w = BinaryPrimitives.ReadInt32BigEndian(initialHeader.Slice(16, 4));
            int h = BinaryPrimitives.ReadInt32BigEndian(initialHeader.Slice(20, 4));
            if (w > 0 && h > 0 && (long)w * h <= int.MaxValue / 4)
            {
                width = w;
                height = h;
                return true;
            }
            return false;
        }
        // BMP: 14-byte file header + >=40-byte BITMAPINFOHEADER.
        if (initialHeader.Length >= 2 && initialHeader[0] == (byte)'B' && initialHeader[1] == (byte)'M')
        {
            if (!allowBmpAsAgf || initialHeader.Length < 30) return false;
            int dibSize = BinaryPrimitives.ReadInt32LittleEndian(initialHeader.Slice(14, 4));
            if (dibSize < 40) return false;
            int w = BinaryPrimitives.ReadInt32LittleEndian(initialHeader.Slice(18, 4));
            int rawH = BinaryPrimitives.ReadInt32LittleEndian(initialHeader.Slice(22, 4));
            ushort bpp = BinaryPrimitives.ReadUInt16LittleEndian(initialHeader.Slice(28, 2));
            if (w <= 0 || rawH == 0 || rawH == int.MinValue || bpp is not (1 or 4 or 8 or 24 or 32))
                return false;
            int h = Math.Abs(rawH);
            if ((long)w * h > int.MaxValue / 4) return false;
            width = w;
            height = h;
            return true;
        }
        // AGF: 24-byte outer header + small compressed/uncompressed info section containing width/height/bpp.
        if (initialHeader.Length < OuterHeaderSize) return false;
        if (!(initialHeader[..4].SequenceEqual("ACGF"u8) || BinaryPrimitives.ReadUInt32LittleEndian(initialHeader) == 0))
            return false;
        int type = BinaryPrimitives.ReadInt32LittleEndian(initialHeader.Slice(4, 4));
        if (type is not (1 or 2)) return false;
        int infoSize = BinaryPrimitives.ReadInt32LittleEndian(initialHeader.Slice(0x0c, 4));
        int infoPacked = BinaryPrimitives.ReadInt32LittleEndian(initialHeader.Slice(0x14, 4));
        if (infoSize < 0x20 || infoPacked <= 0 || infoSize > SmallArrayPoolMaxBytes || infoPacked > SmallArrayPoolMaxBytes)
            return false;
        if (infoSize != infoPacked && infoSize > (long)infoPacked * 9)
            return false;

        byte[] packedBuf = ArrayPool<byte>.Shared.Rent(infoPacked);
        byte[]? expandedBuf = null;
        try
        {
            int already = Math.Min(infoPacked, Math.Max(0, initialHeader.Length - OuterHeaderSize));
            if (already > 0)
                initialHeader.Slice(OuterHeaderSize, already).CopyTo(packedBuf);
            if (already < infoPacked)
            {
                int remaining = infoPacked - already;
                int got = stream.ReadAtLeast(packedBuf.AsSpan(already, remaining), remaining, throwOnEndOfStream: false);
                if (got < remaining) return false;
            }
            ReadOnlySpan<byte> info;
            if (infoSize == infoPacked)
            {
                info = packedBuf.AsSpan(0, infoSize);
            }
            else
            {
                expandedBuf = ArrayPool<byte>.Shared.Rent(infoSize);
                Span<byte> target = expandedBuf.AsSpan(0, infoSize);
                try
                {
                    LzssDecoder.DecodeInto(packedBuf.AsSpan(0, infoPacked), target, "AGF probe");
                }
                catch (InvalidDataException)
                {
                    return false;
                }
                info = target;
            }
            int w = BinaryPrimitives.ReadInt32LittleEndian(info.Slice(0x14, 4));
            int h = BinaryPrimitives.ReadInt32LittleEndian(info.Slice(0x18, 4));
            int bpp = BinaryPrimitives.ReadInt16LittleEndian(info.Slice(0x1e, 2));
            if (w <= 0 || h <= 0 || bpp is not (4 or 8 or 24 or 32) || (long)w * h > int.MaxValue / 4)
                return false;
            width = w;
            height = h;
            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(packedBuf);
            if (expandedBuf != null) ArrayPool<byte>.Shared.Return(expandedBuf);
        }
    }

    public static RgbaImage Decode(IAssetStore store, AssetEntry entry, bool allowBmpAsAgf = false)
        => Decode(store.ReadAll(entry), entry.Name, allowBmpAsAgf);

    public static RgbaImage Decode(
        ReadOnlySpan<byte> file, string name = "AGF", bool allowBmpAsAgf = false)
    {
        if (file.Length >= 2 && file[..2].SequenceEqual("BM"u8))
        {
            if (!allowBmpAsAgf)
                throw new InvalidDataException(
                    $"{name}: BMP payload under an AGF catalog name requires " +
                    AssetLaunchOptions.AllowBmpAsAgfOptionName);
            return BmpDecoder.Decode(file, name);
        }
        if (file.Length < OuterHeaderSize ||
            !(file[..4].SequenceEqual("ACGF"u8) || BinaryPrimitives.ReadUInt32LittleEndian(file) == 0))
            throw new InvalidDataException($"{name}: expected an ACGF image");

        int type = I32(file, 4, name);
        if (type is not (1 or 2)) throw new InvalidDataException($"{name}: unsupported AGF type {type}");
        int infoSize = PositiveSize(file, 0x0c, name, "information expanded size");
        int infoPacked = PositiveSize(file, 0x14, name, "information packed size");
        ReadOnlySpan<byte> infoSlice = Slice(file, OuterHeaderSize, infoPacked, name, "information section");
        ValidateExpandedSize(infoSlice.Length, infoSize, infoPacked, name, "information");

        byte[]? infoBuf = null;
        bool infoFromPool = false;
        byte[]? pixelsBuf = null;
        bool pixelsFromPool = false;
        byte[]? alphaBuf = null;
        bool alphaFromPool = false;
        try
        {
            ReadOnlySpan<byte> info = OpenSection(infoSlice, infoSize, infoPacked, name, "information",
                                                  ref s_pixelScratch, maxRetained: 0, out infoBuf, out infoFromPool);
            if (info.Length < 0x20) throw new InvalidDataException($"{name}: information header is truncated");

            int width = PositiveSize(info, 0x14, name, "width");
            int height = PositiveSize(info, 0x18, name, "height");
            int sourceBpp = I16(info, 0x1e, name);
            if (sourceBpp is not (4 or 8 or 24 or 32))
                throw new InvalidDataException($"{name}: unsupported source depth {sourceBpp}");
            long pixelCount = (long)width * height;
            if (pixelCount > int.MaxValue / 4) throw new InvalidDataException($"{name}: dimensions are too large");

            // Pre-convert palette BGRX -> packed RGBA uint (with alpha=0xFF) on stack (zero heap alloc!).
            Span<uint> paletteRgba = stackalloc uint[256];
            if (sourceBpp <= 8)
            {
                int entryCount = 1 << sourceBpp;
                if (info.Length < 0x38)
                    throw new InvalidDataException($"{name}: palette is truncated");
                int availEntries = Math.Min(entryCount, (info.Length - 0x38) / 4);
                ReadOnlySpan<byte> rawPal = info.Slice(0x38, availEntries * 4);
                for (int i = 0; i < availEntries; i++)
                {
                    int p = i * 4;
                    paletteRgba[i] = PackRgba(rawPal[p + 2], rawPal[p + 1], rawPal[p], 255);
                }
                // Translation patch tools often write trimmed 8-bit palettes; remaining entries are zero-padded RGB + opaque alpha.
                for (int i = availEntries; i < entryCount; i++)
                    paletteRgba[i] = PackRgba(0, 0, 0, 255);
            }

            int dataOffset = checked(OuterHeaderSize + infoPacked);
            ReadOnlySpan<byte> dataHeader = Slice(file, dataOffset, 12, name, "pixel section header");
            int dataSize = PositiveSize(dataHeader, 4, name, "pixel expanded size");
            int dataPacked = PositiveSize(dataHeader, 8, name, "pixel packed size");
            int dataPos = checked(dataOffset + 12);
            ReadOnlySpan<byte> dataSlice = Slice(file, dataPos, dataPacked, name, "pixel section");
            ValidateExpandedSize(dataSlice.Length, dataSize, dataPacked, name, "pixels");
            ReadOnlySpan<byte> pixels = OpenSection(dataSlice, dataSize, dataPacked, name, "pixels",
                                                    ref s_pixelScratch, MaxRetainedPixelScratchBytes,
                                                    out pixelsBuf, out pixelsFromPool);

            ReadOnlySpan<byte> alpha = default;
            bool hasAlpha = false;
            if (type == 2)
            {
                int alphaOffset = checked(dataPos + dataPacked);
                if (alphaOffset <= file.Length - 0x24 && file.Slice(alphaOffset, 4).SequenceEqual("ACIF"u8))
                {
                    ReadOnlySpan<byte> alphaHeader = file.Slice(alphaOffset, 0x24);
                    int alphaSize = PositiveSize(alphaHeader, 0x1c, name, "alpha expanded size");
                    int alphaPacked = PositiveSize(alphaHeader, 0x20, name, "alpha packed size");
                    if (alphaSize != pixelCount)
                        throw new InvalidDataException($"{name}: alpha dimensions do not match image");
                    ReadOnlySpan<byte> alphaSlice = Slice(file, alphaOffset + 0x24, alphaPacked, name, "alpha section");
                    ValidateExpandedSize(alphaSlice.Length, alphaSize, alphaPacked, name, "alpha");
                    alpha = OpenSection(alphaSlice, alphaSize, alphaPacked, name, "alpha",
                                        ref s_alphaScratch, MaxRetainedAlphaScratchBytes,
                                        out alphaBuf, out alphaFromPool);
                    hasAlpha = true;
                }
            }

            long sourceRowBytesLong = ((long)width * sourceBpp + 7L) / 8L;
            long sourceStrideLong = (sourceRowBytesLong + 3L) & ~3L;
            if (sourceStrideLong <= 0 || sourceStrideLong > int.MaxValue || sourceStrideLong * height > pixels.Length)
                throw new InvalidDataException($"{name}: pixel section is shorter than its bitmap stride");
            int sourceStride = (int)sourceStrideLong;

            var rgba = new byte[checked((int)pixelCount * 4)];
            if (Ome.Engine.Hosting.NativeAcceleration.AgfConvert is { } nativeConvert)
            {
                nativeConvert(pixels, alpha, paletteRgba, rgba, width, height, sourceStride,
                              sourceBpp, hasAlpha, topDown: false, useSrcAlpha: false);
                return new RgbaImage(width, height, rgba);
            }
            Span<uint> dstPixels = MemoryMarshal.Cast<byte, uint>(rgba.AsSpan());

            if (sourceBpp == 8)
            {
                Convert8Bpp(pixels, paletteRgba, alpha, hasAlpha, dstPixels, width, height, sourceStride);
            }
            else if (sourceBpp == 24)
            {
                Convert24Bpp(pixels, alpha, hasAlpha, dstPixels, width, height, sourceStride);
            }
            else if (sourceBpp == 32)
            {
                Convert32Bpp(pixels, alpha, hasAlpha, dstPixels, width, height, sourceStride);
            }
            else // 4bpp
            {
                Convert4Bpp(pixels, paletteRgba, alpha, hasAlpha, dstPixels, width, height, sourceStride);
            }

            return new RgbaImage(width, height, rgba);
        }
        finally
        {
            ReturnSectionBuffer(alphaBuf, alphaFromPool, ref s_alphaScratch, MaxRetainedAlphaScratchBytes);
            ReturnSectionBuffer(pixelsBuf, pixelsFromPool, ref s_pixelScratch, MaxRetainedPixelScratchBytes);
            ReturnSectionBuffer(infoBuf, infoFromPool, ref s_pixelScratch, maxRetained: 0);
        }
    }

    private static void Convert8Bpp(
        ReadOnlySpan<byte> pixels, ReadOnlySpan<uint> pal, ReadOnlySpan<byte> alpha, bool hasAlpha,
        Span<uint> dst, int width, int height, int stride)
    {
        if (!hasAlpha)
        {
            for (int y = 0; y < height; y++)
            {
                ReadOnlySpan<byte> srcRow = pixels.Slice((height - 1 - y) * stride, width);
                Span<uint> dstRow = dst.Slice(y * width, width);
                for (int x = 0; x < width; x++)
                    dstRow[x] = pal[srcRow[x]];
            }
        }
        else
        {
            for (int y = 0; y < height; y++)
            {
                ReadOnlySpan<byte> srcRow = pixels.Slice((height - 1 - y) * stride, width);
                ReadOnlySpan<byte> alphaRow = alpha.Slice(y * width, width);
                Span<uint> dstRow = dst.Slice(y * width, width);
                for (int x = 0; x < width; x++)
                    dstRow[x] = (pal[srcRow[x]] & 0x00ff_ffffu) | ((uint)alphaRow[x] << 24);
            }
        }
    }

    private static void Convert24Bpp(
        ReadOnlySpan<byte> pixels, ReadOnlySpan<byte> alpha, bool hasAlpha,
        Span<uint> dst, int width, int height, int stride)
    {
        if (!hasAlpha)
        {
            for (int y = 0; y < height; y++)
            {
                ReadOnlySpan<byte> srcRow = pixels.Slice((height - 1 - y) * stride, width * 3);
                Span<uint> dstRow = dst.Slice(y * width, width);
                int s = 0;
                for (int x = 0; x < width; x++, s += 3)
                    dstRow[x] = PackRgba(srcRow[s + 2], srcRow[s + 1], srcRow[s], 255);
            }
        }
        else
        {
            for (int y = 0; y < height; y++)
            {
                ReadOnlySpan<byte> srcRow = pixels.Slice((height - 1 - y) * stride, width * 3);
                ReadOnlySpan<byte> alphaRow = alpha.Slice(y * width, width);
                Span<uint> dstRow = dst.Slice(y * width, width);
                int s = 0;
                for (int x = 0; x < width; x++, s += 3)
                    dstRow[x] = PackRgba(srcRow[s + 2], srcRow[s + 1], srcRow[s], alphaRow[x]);
            }
        }
    }

    private static void Convert32Bpp(
        ReadOnlySpan<byte> pixels, ReadOnlySpan<byte> alpha, bool hasAlpha,
        Span<uint> dst, int width, int height, int stride)
    {
        if (!hasAlpha)
        {
            for (int y = 0; y < height; y++)
            {
                ReadOnlySpan<uint> srcRow = MemoryMarshal.Cast<byte, uint>(
                    pixels.Slice((height - 1 - y) * stride, width * 4));
                Span<uint> dstRow = dst.Slice(y * width, width);
                for (int x = 0; x < width; x++)
                {
                    uint bgra = srcRow[x];
                    dstRow[x] = ((bgra & 0x00ff_0000u) >> 16)
                              | (bgra & 0x0000_ff00u)
                              | ((bgra & 0x0000_00ffu) << 16)
                              | 0xff00_0000u;
                }
            }
        }
        else
        {
            for (int y = 0; y < height; y++)
            {
                ReadOnlySpan<uint> srcRow = MemoryMarshal.Cast<byte, uint>(
                    pixels.Slice((height - 1 - y) * stride, width * 4));
                ReadOnlySpan<byte> alphaRow = alpha.Slice(y * width, width);
                Span<uint> dstRow = dst.Slice(y * width, width);
                for (int x = 0; x < width; x++)
                {
                    uint bgra = srcRow[x];
                    dstRow[x] = ((bgra & 0x00ff_0000u) >> 16)
                              | (bgra & 0x0000_ff00u)
                              | ((bgra & 0x0000_00ffu) << 16)
                              | ((uint)alphaRow[x] << 24);
                }
            }
        }
    }

    private static void Convert4Bpp(
        ReadOnlySpan<byte> pixels, ReadOnlySpan<uint> pal, ReadOnlySpan<byte> alpha, bool hasAlpha,
        Span<uint> dst, int width, int height, int stride)
    {
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> srcRow = pixels.Slice((height - 1 - y) * stride);
            Span<uint> dstRow = dst.Slice(y * width, width);
            if (!hasAlpha)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = (srcRow[x >> 1] >> ((x & 1) == 0 ? 4 : 0)) & 0x0f;
                    dstRow[x] = pal[index];
                }
            }
            else
            {
                ReadOnlySpan<byte> alphaRow = alpha.Slice(y * width, width);
                for (int x = 0; x < width; x++)
                {
                    int index = (srcRow[x >> 1] >> ((x & 1) == 0 ? 4 : 0)) & 0x0f;
                    dstRow[x] = (pal[index] & 0x00ff_ffffu) | ((uint)alphaRow[x] << 24);
                }
            }
        }
    }

    private static uint PackRgba(byte r, byte g, byte b, byte a)
        => (uint)r | ((uint)g << 8) | ((uint)b << 16) | ((uint)a << 24);

    private static void ValidateExpandedSize(int sourceLength, int expanded, int packed, string name, string section)
    {
        if (expanded != packed && expanded > (long)sourceLength * 9)
            throw new InvalidDataException(
                $"{name}: {section}: expanded size {expanded} exceeds what {sourceLength} bytes can encode");
    }

    private static ReadOnlySpan<byte> OpenSection(
        ReadOnlySpan<byte> source, int expanded, int packed, string name, string section,
        ref byte[]? scratchSlot, int maxRetained, out byte[]? buffer, out bool fromArrayPool)
    {
        if (expanded == packed)
        {
            buffer = null;
            fromArrayPool = false;
            return source;
        }
        buffer = RentSectionBuffer(expanded, ref scratchSlot, maxRetained, out fromArrayPool);
        Span<byte> target = buffer.AsSpan(0, expanded);
        LzssDecoder.DecodeInto(source, target, $"{name}: {section}");
        return target;
    }

    private static byte[] RentSectionBuffer(int expanded, ref byte[]? scratchSlot, int maxRetained, out bool fromArrayPool)
    {
        if (expanded <= SmallArrayPoolMaxBytes)
        {
            fromArrayPool = true;
            return ArrayPool<byte>.Shared.Rent(expanded);
        }
        fromArrayPool = false;
        if (maxRetained > 0 && expanded <= maxRetained)
        {
            byte[]? cached = Interlocked.Exchange(ref scratchSlot, null);
            if (cached != null && cached.Length >= expanded)
                return cached;
            int allocSize = Math.Min(
                maxRetained,
                checked(((expanded + ScratchRoundGranularity - 1) / ScratchRoundGranularity) * ScratchRoundGranularity));
            return new byte[allocSize];
        }
        // Oversized (> maxRetained) one-off image: allocate exact size without pinning in ArrayPool.Shared.
        return new byte[expanded];
    }

    private static void ReturnSectionBuffer(byte[]? buffer, bool fromArrayPool, ref byte[]? scratchSlot, int maxRetained)
    {
        if (buffer == null) return;
        if (fromArrayPool)
        {
            ArrayPool<byte>.Shared.Return(buffer);
            return;
        }
        if (maxRetained > 0 && buffer.Length <= maxRetained)
        {
            byte[]? previous = Interlocked.Exchange(ref scratchSlot, buffer);
            if (previous != null && previous.Length > buffer.Length && previous.Length <= maxRetained)
                Interlocked.CompareExchange(ref scratchSlot, previous, buffer);
        }
    }

    private static int I32(ReadOnlySpan<byte> data, int offset, string name)
    {
        if (offset < 0 || offset > data.Length - 4) throw new InvalidDataException($"{name}: header is truncated");
        return BinaryPrimitives.ReadInt32LittleEndian(data.Slice(offset, 4));
    }
    private static int I16(ReadOnlySpan<byte> data, int offset, string name)
    {
        if (offset < 0 || offset > data.Length - 2) throw new InvalidDataException($"{name}: header is truncated");
        return BinaryPrimitives.ReadInt16LittleEndian(data.Slice(offset, 2));
    }
    private static int PositiveSize(ReadOnlySpan<byte> data, int offset, string name, string field)
    {
        int value = I32(data, offset, name);
        if (value <= 0) throw new InvalidDataException($"{name}: invalid {field} {value}");
        return value;
    }
    private static ReadOnlySpan<byte> Slice(ReadOnlySpan<byte> data, int offset, int count, string name, string field)
    {
        if (offset < 0 || count < 0 || offset > data.Length - count)
            throw new InvalidDataException($"{name}: {field} is truncated");
        return data.Slice(offset, count);
    }
}
