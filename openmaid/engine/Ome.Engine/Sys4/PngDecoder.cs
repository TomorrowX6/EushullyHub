using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using Ome.Engine.Model;

namespace Ome.Engine.Sys4;

/// <summary>
/// Strict PNG decoder for the images a language package supplies under an image name (localization spec §12): every
/// colour type and bit depth of PNG 1.2, Adam7 interlacing and <c>tRNS</c> transparency, to straight-alpha RGBA. Gamma,
/// colour profiles and the other ancillary chunks are ignored; an unknown critical chunk, a bad CRC or a short image
/// stream is an error. A package is untrusted input, so the dimensions and the inflated size are bounded.
/// </summary>
public static class PngDecoder
{
    public static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
    /// <summary>The largest width or height accepted.</summary>
    public const int MaxDimension = 16384;

    public static bool IsPng(ReadOnlySpan<byte> file) => file.Length >= 8 && file[..8].SequenceEqual(Signature);

    public static RgbaImage Decode(ReadOnlySpan<byte> file, string name = "PNG")
    {
        if (!IsPng(file)) throw new InvalidDataException($"{name}: expected a PNG image");
        if (Ome.Engine.Hosting.NativeAcceleration.PngDecode is { } nativePng)
        {
            int rc = nativePng(file, out int nativeW, out int nativeH, out byte[]? nativeRgba);
            if (rc == 0 && nativeRgba != null)
                return new RgbaImage(nativeW, nativeH, nativeRgba);
            if (rc == -1)
                throw new InvalidDataException($"{name}: invalid or corrupt PNG image");
            // rc == -2: libpng unavailable or fallback requested; continue to managed decoder.
        }
        int width = 0, height = 0, depth = 0, colour = -1, interlace = 0;
        byte[]? palette = null, transparency = null;
        int firstIdatOffset = -1, firstIdatLength = 0;
        long idatBytes = 0;
        MemoryStream? multiIdat = null;
        bool header = false, end = false;
        int at = 8;
        try
        {
            while (!end)
            {
                if (at > file.Length - 12) throw new InvalidDataException($"{name}: the image ends inside a chunk");
                uint length = BinaryPrimitives.ReadUInt32BigEndian(file[at..]);
                if (length > int.MaxValue || length > (uint)(file.Length - at - 12))
                    throw new InvalidDataException($"{name}: a chunk runs past the end of the file");
                int chunkDataOffset = at + 8;
                ReadOnlySpan<byte> type = file.Slice(at + 4, 4);
                ReadOnlySpan<byte> data = file.Slice(chunkDataOffset, (int)length);
                uint crc = BinaryPrimitives.ReadUInt32BigEndian(file[(chunkDataOffset + (int)length)..]);
                if (Crc32.Of(file.Slice(at + 4, 4 + (int)length)) != crc)
                    throw new InvalidDataException($"{name}: chunk {Text(type)} fails its CRC");
                at += 12 + (int)length;
                string chunk = Text(type);
                if (!header && chunk != "IHDR") throw new InvalidDataException($"{name}: IHDR must come first");
                switch (chunk)
                {
                    case "IHDR":
                        if (header || data.Length != 13) throw new InvalidDataException($"{name}: bad IHDR");
                        header = true;
                        width = BinaryPrimitives.ReadInt32BigEndian(data);
                        height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                        depth = data[8];
                        colour = data[9];
                        if (width <= 0 || height <= 0 || width > MaxDimension || height > MaxDimension)
                            throw new InvalidDataException($"{name}: {width}x{height} is outside 1..{MaxDimension}");
                        if (!DepthAllowed(colour, depth))
                            throw new InvalidDataException($"{name}: colour type {colour} with bit depth {depth} is not PNG");
                        if (data[10] != 0 || data[11] != 0) throw new InvalidDataException($"{name}: unknown compression or filter method");
                        interlace = data[12];
                        if (interlace > 1) throw new InvalidDataException($"{name}: unknown interlace method {interlace}");
                        break;
                    case "PLTE":
                        if (data.Length == 0 || data.Length % 3 != 0 || data.Length > 256 * 3 || idatBytes > 0)
                            throw new InvalidDataException($"{name}: bad PLTE");
                        palette = data.ToArray();
                        break;
                    case "tRNS":
                        if (idatBytes > 0) throw new InvalidDataException($"{name}: tRNS after the image data");
                        transparency = data.ToArray();
                        break;
                    case "IDAT":
                        if (length > 0)
                        {
                            if (idatBytes == 0)
                            {
                                firstIdatOffset = chunkDataOffset;
                                firstIdatLength = (int)length;
                            }
                            else
                            {
                                if (multiIdat == null)
                                {
                                    // Pre-size using remaining file length so multi-IDAT PNGs never reallocate/copy.
                                    long capLong = (long)firstIdatLength + length + Math.Max(0, file.Length - at);
                                    int initialCap = (int)Math.Min(int.MaxValue, Math.Min((long)file.Length, capLong));
                                    multiIdat = new MemoryStream(initialCap);
                                    multiIdat.Write(file.Slice(firstIdatOffset, firstIdatLength));
                                }
                                multiIdat.Write(data);
                            }
                            idatBytes += length;
                        }
                        break;
                    case "IEND":
                        end = true;
                        break;
                    default:
                        // Lowercase first letter: ancillary, safe to skip. Uppercase: critical, and unknown.
                        if ((type[0] & 0x20) == 0) throw new InvalidDataException($"{name}: unknown critical chunk {chunk}");
                        break;
                }
            }
            if (idatBytes == 0) throw new InvalidDataException($"{name}: no image data");
            if (colour == 3 && palette == null) throw new InvalidDataException($"{name}: a paletted image without PLTE");

            int channels = colour switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, _ => 4 };
            int bitsPerPixel = channels * depth;
            var passes = interlace == 0
                ? new[] { (X: 0, Y: 0, DX: 1, DY: 1) }
                : [(0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2)];
            long expected = 0;
            foreach (var pass in passes)
            {
                long columns = Count(width, pass.X, pass.DX), rows = Count(height, pass.Y, pass.DY);
                if (columns > 0 && rows > 0) expected += rows * (1 + (columns * bitsPerPixel + 7) / 8);
            }
            if (expected > int.MaxValue) throw new InvalidDataException($"{name}: the image is too large");

            var rgba = new byte[checked(width * height * 4)];
            int bytesPerPixel = Math.Max(1, bitsPerPixel / 8);
            byte[]? rentedSingleIdat = null;
            MemoryStream? idatStream = multiIdat;
            try
            {
                if (idatStream == null)
                {
                    rentedSingleIdat = ArrayPool<byte>.Shared.Rent(firstIdatLength);
                    file.Slice(firstIdatOffset, firstIdatLength).CopyTo(rentedSingleIdat);
                    idatStream = new MemoryStream(rentedSingleIdat, 0, firstIdatLength, writable: false);
                }
                else
                {
                    idatStream.Position = 0;
                }

                long totalRead = 0;
                try
                {
                    using var zlib = new ZLibStream(idatStream, CompressionMode.Decompress, leaveOpen: true);
                    if (interlace == 0)
                    {
                        int stride = (width * bitsPerPixel + 7) / 8;
                        int scanlineBytes = 1 + stride;
                        var previous = new byte[scanlineBytes];
                        var current = new byte[scanlineBytes];
                        if (colour == 6 && depth == 8)
                        {
                            // Fast streaming 8-bit non-interlaced RGBA: read filter + row in one call, unfilter, copy.
                            for (int row = 0; row < height; row++)
                            {
                                ReadExactBytes(zlib, current, scanlineBytes, ref totalRead, expected, name);
                                Unfilter(current[0], current.AsSpan(1, stride), previous.AsSpan(1, stride), 4, name);
                                Buffer.BlockCopy(current, 1, rgba, row * stride, stride);
                                (previous, current) = (current, previous);
                            }
                        }
                        else if (colour == 2 && depth == 8)
                        {
                            // Fast streaming 8-bit non-interlaced RGB (with optional tRNS transparent key).
                            bool hasTrns = transparency is { Length: >= 6 };
                            int tr = hasTrns ? ((transparency![0] << 8) | transparency[1]) : -1;
                            int tg = hasTrns ? ((transparency![2] << 8) | transparency[3]) : -1;
                            int tb = hasTrns ? ((transparency![4] << 8) | transparency[5]) : -1;
                            int dstRowStride = width * 4;
                            for (int row = 0; row < height; row++)
                            {
                                ReadExactBytes(zlib, current, scanlineBytes, ref totalRead, expected, name);
                                Span<byte> line = current.AsSpan(1, stride);
                                Unfilter(current[0], line, previous.AsSpan(1, stride), 3, name);
                                int dst = row * dstRowStride;
                                if (!hasTrns)
                                {
                                    for (int s = 0; s < stride; s += 3, dst += 4)
                                    {
                                        rgba[dst] = line[s];
                                        rgba[dst + 1] = line[s + 1];
                                        rgba[dst + 2] = line[s + 2];
                                        rgba[dst + 3] = 255;
                                    }
                                }
                                else
                                {
                                    for (int s = 0; s < stride; s += 3, dst += 4)
                                    {
                                        byte r = line[s], g = line[s + 1], b = line[s + 2];
                                        rgba[dst] = r;
                                        rgba[dst + 1] = g;
                                        rgba[dst + 2] = b;
                                        rgba[dst + 3] = (r == tr && g == tg && b == tb) ? (byte)0 : (byte)255;
                                    }
                                }
                                (previous, current) = (current, previous);
                            }
                        }
                        else
                        {
                            for (int row = 0; row < height; row++)
                            {
                                ReadExactBytes(zlib, current, scanlineBytes, ref totalRead, expected, name);
                                Span<byte> line = current.AsSpan(1, stride);
                                Unfilter(current[0], line, previous.AsSpan(1, stride), bytesPerPixel, name);
                                int rowOffset = row * width * 4;
                                for (int column = 0; column < width; column++)
                                    Pixel(line, column, depth, colour, palette, transparency,
                                          rgba, rowOffset + column * 4, name);
                                (previous, current) = (current, previous);
                            }
                        }
                    }
                    else
                    {
                        foreach (var pass in passes)
                        {
                            int columns = (int)Count(width, pass.X, pass.DX), rows = (int)Count(height, pass.Y, pass.DY);
                            if (columns == 0 || rows == 0) continue;
                            int stride = (columns * bitsPerPixel + 7) / 8;
                            int scanlineBytes = 1 + stride;
                            var previous = new byte[scanlineBytes];
                            var current = new byte[scanlineBytes];
                            for (int row = 0; row < rows; row++)
                            {
                                ReadExactBytes(zlib, current, scanlineBytes, ref totalRead, expected, name);
                                Span<byte> line = current.AsSpan(1, stride);
                                Unfilter(current[0], line, previous.AsSpan(1, stride), bytesPerPixel, name);
                                int y = pass.Y + row * pass.DY;
                                for (int column = 0; column < columns; column++)
                                    Pixel(line, column, depth, colour, palette, transparency,
                                          rgba, (y * width + pass.X + column * pass.DX) * 4, name);
                                (previous, current) = (current, previous);
                            }
                        }
                    }
                }
                catch (InvalidDataException error) when (!error.Message.StartsWith(name, StringComparison.Ordinal))
                {
                    throw new InvalidDataException($"{name}: the image data does not inflate: {error.Message}");
                }
            }
            finally
            {
                if (rentedSingleIdat != null)
                {
                    idatStream?.Dispose();
                    ArrayPool<byte>.Shared.Return(rentedSingleIdat);
                }
            }
            return new RgbaImage(width, height, rgba);
        }
        finally
        {
            multiIdat?.Dispose();
        }
    }

    private static bool DepthAllowed(int colour, int depth) => colour switch
    {
        0 => depth is 1 or 2 or 4 or 8 or 16,
        3 => depth is 1 or 2 or 4 or 8,
        2 or 4 or 6 => depth is 8 or 16,
        _ => false,
    };

    private static long Count(int size, int start, int step) => size <= start ? 0 : (size - start + step - 1) / step;

    private static void ReadExactBytes(ZLibStream zlib, byte[] buffer, int count, ref long totalRead, long expected, string name)
    {
        int read = 0;
        while (read < count)
        {
            int n = zlib.Read(buffer, read, count - read);
            if (n == 0)
                throw new InvalidDataException($"{name}: the image data is {totalRead + read} bytes, not {expected}");
            read += n;
        }
        totalRead += count;
    }

    private static void Unfilter(byte filter, Span<byte> line, ReadOnlySpan<byte> previous, int bpp, string name)
    {
        int len = line.Length;
        switch (filter)
        {
            case 0: return;
            case 1:
                for (int i = bpp; i < len; i++) line[i] += line[i - bpp];
                return;
            case 2:
                for (int i = 0; i < len; i++) line[i] += previous[i];
                return;
            case 3:
            {
                int head = Math.Min(bpp, len);
                for (int i = 0; i < head; i++) line[i] += (byte)(previous[i] >> 1);
                for (int i = bpp; i < len; i++) line[i] += (byte)((line[i - bpp] + previous[i]) >> 1);
                return;
            }
            case 4:
            {
                int head = Math.Min(bpp, len);
                for (int i = 0; i < head; i++) line[i] += previous[i];
                for (int i = bpp; i < len; i++)
                {
                    int a = line[i - bpp], b = previous[i], c = previous[i - bpp];
                    int p = a + b - c;
                    int pa = p >= a ? p - a : a - p;
                    int pb = p >= b ? p - b : b - p;
                    int pc = p >= c ? p - c : c - p;
                    line[i] += (byte)(pa <= pb && pa <= pc ? a : pb <= pc ? b : c);
                }
                return;
            }
            default:
                throw new InvalidDataException($"{name}: unknown row filter {filter}");
        }
    }

    /// <summary>Sample <paramref name="index"/> of a row of <paramref name="depth"/>-bit samples, most significant
    /// bits first, as its raw value (16-bit samples whole).</summary>
    private static int Sample(ReadOnlySpan<byte> line, int index, int depth) => depth switch
    {
        8 => line[index],
        16 => (line[index * 2] << 8) | line[index * 2 + 1],
        _ => (line[index * depth / 8] >> (8 - depth - index * depth % 8)) & ((1 << depth) - 1),
    };

    private static byte Scale(int value, int depth) => depth switch
    {
        16 => (byte)(value >> 8),
        8 => (byte)value,
        _ => (byte)(value * 255 / ((1 << depth) - 1)),
    };

    private static void Pixel(ReadOnlySpan<byte> line, int x, int depth, int colour, byte[]? palette, byte[]? transparency,
                              byte[] rgba, int at, string name)
    {
        switch (colour)
        {
            case 0:
            {
                int value = Sample(line, x, depth);
                byte gray = Scale(value, depth);
                rgba[at] = rgba[at + 1] = rgba[at + 2] = gray;
                bool clear = transparency is { Length: >= 2 } && value == ((transparency[0] << 8) | transparency[1]);
                rgba[at + 3] = clear ? (byte)0 : (byte)255;
                return;
            }
            case 2:
            {
                int r = Sample(line, x * 3, depth), g = Sample(line, x * 3 + 1, depth), b = Sample(line, x * 3 + 2, depth);
                rgba[at] = Scale(r, depth); rgba[at + 1] = Scale(g, depth); rgba[at + 2] = Scale(b, depth);
                bool clear = transparency is { Length: >= 6 }
                    && r == ((transparency[0] << 8) | transparency[1])
                    && g == ((transparency[2] << 8) | transparency[3])
                    && b == ((transparency[4] << 8) | transparency[5]);
                rgba[at + 3] = clear ? (byte)0 : (byte)255;
                return;
            }
            case 3:
            {
                int index = Sample(line, x, depth);
                if (index * 3 + 2 >= palette!.Length)
                    throw new InvalidDataException($"{name}: palette index {index} is beyond the palette's {palette.Length / 3} entries");
                rgba[at] = palette[index * 3]; rgba[at + 1] = palette[index * 3 + 1]; rgba[at + 2] = palette[index * 3 + 2];
                rgba[at + 3] = transparency != null && index < transparency.Length ? transparency[index] : (byte)255;
                return;
            }
            case 4:
            {
                byte gray = Scale(Sample(line, x * 2, depth), depth);
                rgba[at] = rgba[at + 1] = rgba[at + 2] = gray;
                rgba[at + 3] = Scale(Sample(line, x * 2 + 1, depth), depth);
                return;
            }
            default:
                for (int channel = 0; channel < 4; channel++)
                    rgba[at + channel] = Scale(Sample(line, x * 4 + channel, depth), depth);
                return;
        }
    }

    private static string Text(ReadOnlySpan<byte> type)
    {
        Span<char> chars = stackalloc char[4];
        for (int i = 0; i < 4; i++) chars[i] = type[i] is >= 0x20 and < 0x7f ? (char)type[i] : '?';
        return new string(chars);
    }
}

/// <summary>Writes RGBA images as 8-bit RGBA PNGs, each row unfiltered (tools and tests; the engine draws nothing to
/// PNG).</summary>
public static class PngWriter
{
    public static byte[] Write(RgbaImage image)
    {
        if (image.Pixels.Length != checked(image.Width * image.Height * 4))
            throw new ArgumentException("pixel buffer size does not match the dimensions", nameof(image));
        using var output = new MemoryStream();
        output.Write(PngDecoder.Signature);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], image.Height);
        header[8] = 8;   // bit depth
        header[9] = 6;   // RGBA
        Chunk(output, "IHDR", header);
        using (var raw = new MemoryStream())
        {
            using (var zlib = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
                for (int y = 0; y < image.Height; y++)
                {
                    zlib.WriteByte(0);
                    zlib.Write(image.Pixels, y * image.Width * 4, image.Width * 4);
                }
            Chunk(output, "IDAT", raw.ToArray());
        }
        Chunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void Chunk(Stream output, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
        output.Write(word);
        var body = new byte[4 + data.Length];
        for (int i = 0; i < 4; i++) body[i] = (byte)type[i];
        data.CopyTo(body.AsSpan(4));
        output.Write(body);
        BinaryPrimitives.WriteUInt32BigEndian(word, Crc32.Of(body));
        output.Write(word);
    }
}

/// <summary>The CRC-32 of PNG chunks (ISO 3309, polynomial 0xedb88320).</summary>
internal static class Crc32
{
    private static readonly uint[] Table = Build();

    private static uint[] Build()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    public static uint Of(ReadOnlySpan<byte> data)
    {
        uint c = 0xffffffffu;
        foreach (byte b in data) c = Table[(c ^ b) & 0xff] ^ (c >> 8);
        return c ^ 0xffffffffu;
    }
}
