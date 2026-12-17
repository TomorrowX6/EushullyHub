using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Ome.Engine.Sys4;

/// <summary>Eushully's 4 KiB-ring LZSS stream used by SYS4 catalogs and AGF sections.</summary>
public static class LzssDecoder
{
    private const int RingSize = 0x1000;
    private const int RingMask = RingSize - 1;
    private const int InitialFramePos = 0xfee;

    public static byte[] Decode(ReadOnlySpan<byte> source, int expectedSize, string name = "LZSS")
    {
        ValidateSize(source.Length, expectedSize, name);
        if (expectedSize == 0) return [];
        var result = new byte[expectedSize];
        DecodeInto(source, result, name);
        return result;
    }

    /// <summary>Decode an LZSS stream directly into a caller-supplied buffer (zero temporary heap allocations).</summary>
    public static void DecodeInto(ReadOnlySpan<byte> source, Span<byte> destination, string name = "LZSS")
    {
        int expectedSize = destination.Length;
        ValidateSize(source.Length, expectedSize, name);
        if (expectedSize == 0) return;

        if (Ome.Engine.Hosting.NativeAcceleration.LzssDecode is { } nativeLzss)
        {
            int rc = nativeLzss(source, destination);
            if (rc == 0) return;
            throw rc switch
            {
                -2 => new InvalidDataException($"{name}: truncated literal"),
                -3 => new InvalidDataException($"{name}: truncated back-reference"),
                _ => new InvalidDataException($"{name}: stream ended early"),
            };
        }

        Span<byte> frame = stackalloc byte[RingSize];
        ref byte frameRef = ref MemoryMarshal.GetReference(frame);
        ref byte srcRef = ref MemoryMarshal.GetReference(source);
        ref byte dstRef = ref MemoryMarshal.GetReference(destination);

        int srcLen = source.Length;
        int framePos = InitialFramePos;
        int input = 0;
        int output = 0;

        // Fast path: while at least 17 input bytes and 144 output bytes remain, an entire 8-token control group
        // is guaranteed in-bounds without per-token bounds checks.
        int safeSrcEnd = srcLen - 17;
        int safeDstEnd = expectedSize - 144;
        while (output <= safeDstEnd && input <= safeSrcEnd)
        {
            int control = Unsafe.Add(ref srcRef, input++);
            for (int bit = 0; bit < 8; bit++)
            {
                if ((control & 1) != 0)
                {
                    byte value = Unsafe.Add(ref srcRef, input++);
                    Unsafe.Add(ref dstRef, output++) = value;
                    Unsafe.Add(ref frameRef, framePos) = value;
                    framePos = (framePos + 1) & RingMask;
                }
                else
                {
                    int lo = Unsafe.Add(ref srcRef, input++);
                    int hi = Unsafe.Add(ref srcRef, input++);
                    int readPos = ((hi & 0xf0) << 4) | lo;
                    int length = 3 + (hi & 0x0f);
                    for (int j = 0; j < length; j++)
                    {
                        byte value = Unsafe.Add(ref frameRef, readPos & RingMask);
                        readPos++;
                        Unsafe.Add(ref dstRef, output++) = value;
                        Unsafe.Add(ref frameRef, framePos) = value;
                        framePos = (framePos + 1) & RingMask;
                    }
                }
                control >>= 1;
            }
        }

        // Tail path with full exact bounds validation.
        while (output < expectedSize)
        {
            if (input >= srcLen) throw new InvalidDataException($"{name}: stream ended early");
            int control = Unsafe.Add(ref srcRef, input++);
            for (int bit = 1; bit <= 0x80 && output < expectedSize; bit <<= 1)
            {
                if ((control & bit) != 0)
                {
                    if (input >= srcLen) throw new InvalidDataException($"{name}: truncated literal");
                    byte value = Unsafe.Add(ref srcRef, input++);
                    Unsafe.Add(ref dstRef, output++) = value;
                    Unsafe.Add(ref frameRef, framePos) = value;
                    framePos = (framePos + 1) & RingMask;
                }
                else
                {
                    if (input > srcLen - 2) throw new InvalidDataException($"{name}: truncated back-reference");
                    int lo = Unsafe.Add(ref srcRef, input++);
                    int hi = Unsafe.Add(ref srcRef, input++);
                    int readPos = ((hi & 0xf0) << 4) | lo;
                    int length = 3 + (hi & 0x0f);
                    int remaining = expectedSize - output;
                    if (length > remaining) length = remaining;
                    for (int j = 0; j < length; j++)
                    {
                        byte value = Unsafe.Add(ref frameRef, readPos & RingMask);
                        readPos++;
                        Unsafe.Add(ref dstRef, output++) = value;
                        Unsafe.Add(ref frameRef, framePos) = value;
                        framePos = (framePos + 1) & RingMask;
                    }
                }
            }
        }
    }

    private static void ValidateSize(int sourceLength, int expectedSize, string name)
    {
        if (expectedSize < 0) throw new InvalidDataException($"{name}: negative expanded size");
        // A control byte and eight 2-byte back-references expand to at most 8 x 18 = 144 bytes per 17 read, so a size
        // above 9 x the input is a damaged or hostile header: refuse it before allocating.
        if (expectedSize > (long)sourceLength * 9)
            throw new InvalidDataException(
                $"{name}: expanded size {expectedSize} exceeds what {sourceLength} bytes can encode");
    }
}
