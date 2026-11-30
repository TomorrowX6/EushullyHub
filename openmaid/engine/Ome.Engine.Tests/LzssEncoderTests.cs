using System.Diagnostics;
using System.Text;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;
using Xunit;

public class LzssEncoderTests
{
    [Fact]
    public void EmptyAndTinyPayloadsRoundTripOrStayVerbatim()
    {
        Assert.Empty(LzssEncoder.EncodeOrVerbatim(ReadOnlySpan<byte>.Empty));

        foreach (byte[] tiny in new byte[][] { [0], [42], [1, 2], [0, 0], [0, 0, 0], [1, 2, 3, 4] })
        {
            byte[] encoded = LzssEncoder.EncodeOrVerbatim(tiny);
            if (encoded.Length < tiny.Length)
                Assert.Equal(tiny, LzssDecoder.Decode(encoded, tiny.Length, "tiny"));
            else
                Assert.Equal(tiny, encoded);
        }
    }

    [Fact]
    public void RingWrapAndOverlappingRunsRoundTripBitExactly()
    {
        // Craft data exercising distances 1, 2, 3, 5, 17, 4094, 4095, 4096 and multiple 4 KiB ring wraps.
        var builder = new MemoryStream();
        // RLE runs of distance 1, 2, 3, 5, 17
        builder.Write(new byte[500]);
        for (int i = 0; i < 200; i++) builder.Write([0xAA, 0x55]);
        for (int i = 0; i < 150; i++) builder.Write([1, 2, 3]);
        for (int i = 0; i < 120; i++) builder.Write([10, 20, 30, 40, 50]);
        byte[] pat17 = Enumerable.Range(0, 17).Select(i => (byte)(i + 100)).ToArray();
        for (int i = 0; i < 40; i++) builder.Write(pat17);

        // Pattern separated by exactly 4094, 4095, 4096 bytes to stress ring wraparound.
        var rng = new Random(1234);
        byte[] filler = new byte[4095];
        rng.NextBytes(filler);
        byte[] marker = Encoding.ASCII.GetBytes("RING-WRAP-MARKER-18");
        builder.Write(marker);
        builder.Write(filler.AsSpan(0, 4094 - marker.Length));
        builder.Write(marker);
        builder.Write(filler.AsSpan(0, 4095 - marker.Length));
        builder.Write(marker);
        builder.Write(filler.AsSpan(0, 4095));
        builder.Write(marker);

        byte[] input = builder.ToArray();
        byte[] encoded = LzssEncoder.EncodeOrVerbatim(input);
        Assert.True(encoded.Length < input.Length, $"expected compression: {encoded.Length} vs {input.Length}");
        Assert.Equal(input, LzssDecoder.Decode(encoded, input.Length, "ring-wrap"));

        byte[] into = new byte[input.Length];
        LzssDecoder.DecodeInto(encoded, into, "ring-wrap-into");
        Assert.Equal(input, into);
    }

    [Fact]
    public void HighEntropyPayloadAbortsEarlyAndReturnsVerbatim()
    {
        var rng = new Random(999);
        byte[] random = new byte[64 * 1024];
        rng.NextBytes(random);

        byte[] encoded = LzssEncoder.EncodeOrVerbatim(random);
        Assert.Equal(random.Length, encoded.Length);
        Assert.Equal(random, encoded);
    }

    [Fact]
    public void RandomMixedPayloadsAlwaysRoundTrip()
    {
        var rng = new Random(2026);
        foreach (int size in new[] { 19, 143, 144, 145, 4095, 4096, 4097, 8192, 32768 })
        {
            byte[] input = new byte[size];
            int pos = 0;
            while (pos < size)
            {
                int chunk = Math.Min(size - pos, rng.Next(4, 96));
                int mode = rng.Next(3);
                if (mode == 0)
                {
                    byte fill = (byte)rng.Next(256);
                    input.AsSpan(pos, chunk).Fill(fill);
                }
                else if (mode == 1 && pos > 32)
                {
                    int src = rng.Next(Math.Max(0, pos - 4095), pos);
                    for (int k = 0; k < chunk; k++)
                        input[pos + k] = input[src + (k % Math.Max(1, pos - src))];
                }
                else
                {
                    rng.NextBytes(input.AsSpan(pos, chunk));
                }
                pos += chunk;
            }

            byte[] encoded = LzssEncoder.EncodeOrVerbatim(input);
            byte[] decoded = encoded.Length < input.Length
                ? LzssDecoder.Decode(encoded, input.Length, $"mixed-{size}")
                : encoded;
            Assert.Equal(input, decoded);
        }
    }

    [Fact]
    public void Bg0SizedSavePayloadCompressesWithTinyHeapAllocationAndRoundTrips()
    {
        // 2.3 MB sparse payload matching 戦女神ZERO numbered save footprint (huge zero banks + 5% active data).
        int size = (int)(2.3 * 1024 * 1024);
        byte[] input = new byte[size];
        var rng = new Random(42);
        int nonZero = size / 20;
        for (int i = 0; i < nonZero; i++)
            input[i] = (byte)rng.Next(256);

        // Warm up ArrayPool once so measurement captures steady-state save allocations.
        _ = LzssEncoder.EncodeOrVerbatim(input.AsSpan(0, 4096));

        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        var sw = Stopwatch.StartNew();
        byte[] encoded = LzssEncoder.EncodeOrVerbatim(input);
        sw.Stop();
        long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocBefore;

        Assert.True(encoded.Length < input.Length / 4, $"expected strong compression, got {encoded.Length} bytes");
        Assert.Equal(input, LzssDecoder.Decode(encoded, input.Length, "bg0-2.3mb"));
        // Previously allocated 125-212 MB! Pooled encoder allocates only the output buffer (+ initial pool grow <= ~6 MB).
        Assert.True(allocatedBytes < 10L * 1024 * 1024,
            $"LZSS encoder allocated {allocatedBytes / (1024.0 * 1024.0):F2} MB for 2.3 MB save (expected < 10 MB)");
    }

    [Fact]
    public void NativeSaveContainerCodecHandlesNonCp932GameIdWithoutThrowing()
    {
        var metadata = new NativeSaveMetadata(
            NativeSaveMagic.S4SD,
            0x4a343234,
            "魔导巧壳-test-é",
            new NativeSystemTime(2026, 11, 1, 30, 12, 0, 0, 0),
            123,
            3,
            0);
        byte[] payload = new byte[256];

        byte[] encoded = NativeSaveContainerCodec.Encode(payload, metadata, new NativeSaveEncodingOptions(0x12345678, 3));
        NativeSaveDocument decoded = NativeSaveContainerCodec.Decode(encoded);
        Assert.Equal(payload, decoded.Payload);
        Assert.Contains("?", decoded.Metadata.GameId);
    }
}
