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

        byte[]? infoPool = null;
        byte[]? pixelsPool = null;
        byte[]? alphaPool = null;
        try
        {
            ReadOnlySpan<byte> info = OpenSection(infoSlice, infoSize, infoPacked, name, "information", out infoPool);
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
            ReadOnlySpan<byte> pixels = OpenSection(dataSlice, dataSize, dataPacked, name, "pixels", out pixelsPool);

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
                    alpha = OpenSection(alphaSlice, alphaSize, alphaPacked, name, "alpha", out alphaPool);
                    hasAlpha = true;
                }
            }

            int sourceRowBytes = checked((checked(width * sourceBpp) + 7) / 8);
            int sourceStride = checked((sourceRowBytes + 3) & ~3);
            if ((long)sourceStride * height > pixels.Length)
                throw new InvalidDataException($"{name}: pixel section is shorter than its bitmap stride");

            var rgba = new byte[checked((int)pixelCount * 4)];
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
            if (alphaPool != null) ArrayPool<byte>.Shared.Return(alphaPool);
            if (pixelsPool != null) ArrayPool<byte>.Shared.Return(pixelsPool);
            if (infoPool != null) ArrayPool<byte>.Shared.Return(infoPool);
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
        ReadOnlySpan<byte> source, int expanded, int packed, string name, string section, out byte[]? rented)
    {
        if (expanded == packed)
        {
            rented = null;
            return source;
        }
        rented = ArrayPool<byte>.Shared.Rent(expanded);
        Span<byte> target = rented.AsSpan(0, expanded);
        LzssDecoder.DecodeInto(source, target, $"{name}: {section}");
        return target;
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
