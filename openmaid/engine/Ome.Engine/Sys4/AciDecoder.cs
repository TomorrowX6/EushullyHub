using System.Buffers.Binary;

namespace Ome.Engine.Sys4;

/// <summary>Decoded standalone Eushully <c>.ACI</c> (<c>ACIF</c>) 8-bit alpha mask (used by SYS3 op 0x2d).</summary>
public sealed record AciMask(int Width, int Height, byte[] Alpha);

/// <summary>Decoder for standalone Eushully <c>ACIF</c> alpha mask files (e.g. <c>SO023.ACI</c> in 戦女神2).</summary>
public static class AciDecoder
{
    private const int HeaderSize = 0x24;

    public static AciMask Decode(IAssetStore store, AssetEntry entry)
        => Decode(store.ReadAll(entry), entry.Name);

    public static AciMask Decode(ReadOnlySpan<byte> file, string name = "ACI")
    {
        if (file.Length < HeaderSize || !file[..4].SequenceEqual("ACIF"u8))
            throw new InvalidDataException($"{name}: expected an ACIF alpha mask");

        int width = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(0x10, 4));
        int height = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(0x14, 4));
        int expandedSize = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(0x1c, 4));
        int packedSize = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(0x20, 4));
        if (width <= 0 || height <= 0)
            throw new InvalidDataException($"{name}: invalid ACIF dimensions {width}x{height}");
        long expectedPixels = (long)width * height;
        if (expandedSize <= 0 || expectedPixels > int.MaxValue || expandedSize != expectedPixels)
            throw new InvalidDataException($"{name}: ACIF expanded size {expandedSize} does not match {width}x{height}");
        if (packedSize <= 0 || packedSize > file.Length - HeaderSize)
            throw new InvalidDataException($"{name}: ACIF payload is truncated");

        ReadOnlySpan<byte> payload = file.Slice(HeaderSize, packedSize);
        byte[] alpha = expandedSize == packedSize
            ? payload.ToArray()
            : LzssDecoder.Decode(payload, expandedSize, $"{name}: alpha");
        return new AciMask(width, height, alpha);
    }
}
