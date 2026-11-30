using System.Buffers;
using System.Runtime.CompilerServices;

namespace Ome.Engine.Sys4;

/// <summary>
/// Encoder for Eushully's 4 KiB-ring LZSS stream. Tokens are grouped under an LSB-first flag byte;
/// one bits are literals and zero bits are 12-bit ring offsets plus a four-bit length-minus-three.
/// Uses a pooled fixed-size 3-byte hash chain (64 KiB head + 16 KiB prev, both SOH / L2-resident)
/// and pooled 64 KiB output chunks so multi-megabyte saves compress in O(N) time with zero LOH
/// scratch allocations.
/// </summary>
public static class LzssEncoder
{
    private const int WindowSize = 0x1000;
    private const int WindowMask = WindowSize - 1;
    private const int MaxDistance = WindowSize - 1;
    private const int InitialRingPosition = 0xfee;
    private const int MinMatchLength = 3;
    private const int MaxMatchLength = 18;
    // 16,384 * 4 bytes = 64 KiB (below the 85 KB LOH threshold and L2-cache resident; load factor <= 0.25 for 4 KiB window).
    private const int HashBits = 14;
    private const int HashSize = 1 << HashBits;
    private const int MaxChainLength = 64;
    // 64 KiB output chunks stay below the 85 KB LOH threshold and avoid rounding multi-MB inputs up to 16 MB buffers.
    private const int OutputChunkSize = 65536;
    private const int MaxGroupBytes = 17; // 1 flag byte + 8 * 2-byte back-references.

    /// <summary>
    /// Compress <paramref name="source"/>. When the encoded stream would not be smaller, return the
    /// original bytes; the native container marks that case by storing equal source/stored lengths.
    /// </summary>
    public static byte[] EncodeOrVerbatim(ReadOnlySpan<byte> source)
    {
        int srcLen = source.Length;
        if (srcLen == 0) return [];
        if (srcLen < MinMatchLength) return source.ToArray();

        int[] head = ArrayPool<int>.Shared.Rent(HashSize);
        int[] prev = ArrayPool<int>.Shared.Rent(WindowSize);
        List<(byte[] Buffer, int Length)>? completedChunks = null;
        byte[] chunk = ArrayPool<byte>.Shared.Rent(OutputChunkSize);
        int chunkPos = 0;

        try
        {
            head.AsSpan(0, HashSize).Fill(-1);
            prev.AsSpan(0, WindowSize).Fill(-1);

            int position = 0;
            int totalOut = 0;
            int lastHashPos = srcLen - MinMatchLength;

            while (position < srcLen)
            {
                if (totalOut >= srcLen)
                    return source.ToArray();

                if (chunkPos > OutputChunkSize - MaxGroupBytes)
                {
                    completedChunks ??= new List<(byte[] Buffer, int Length)>(Math.Max(4, (srcLen / OutputChunkSize) + 1));
                    byte[] nextChunk = ArrayPool<byte>.Shared.Rent(OutputChunkSize);
                    completedChunks.Add((chunk, chunkPos));
                    chunk = nextChunk;
                    chunkPos = 0;
                }

                int flagIndex = chunkPos++;
                byte flags = 0;

                for (int bit = 0; bit < 8 && position < srcLen; bit++)
                {
                    int bestCandidate = -1;
                    int bestLength = MinMatchLength - 1;

                    if (position <= lastHashPos)
                    {
                        int oldestAllowed = position - MaxDistance;
                        if (oldestAllowed < 0) oldestAllowed = 0;

                        byte b0 = source[position];
                        byte b1 = source[position + 1];
                        byte b2 = source[position + 2];
                        int hash = Hash3(b0, b1, b2);
                        int limit = srcLen - position;
                        if (limit > MaxMatchLength) limit = MaxMatchLength;

                        int candidate = head[hash];
                        int remaining = MaxChainLength;
                        while (candidate >= oldestAllowed && remaining-- > 0)
                        {
                            // Checking byte at bestLength first rejects shorter candidates in 1 comparison
                            // (valid even for overlapping/RLE matches because any match >= bestLength+1
                            // must satisfy source[candidate + k] == source[position + k] for all k <= bestLength).
                            if (source[candidate + bestLength] == source[position + bestLength]
                                && source[candidate] == b0
                                && source[candidate + 1] == b1
                                && source[candidate + 2] == b2)
                            {
                                int len = MinMatchLength;
                                while (len < limit && source[candidate + len] == source[position + len])
                                    len++;

                                if (len > bestLength)
                                {
                                    bestLength = len;
                                    bestCandidate = candidate;
                                    if (len == limit) break;
                                }
                            }
                            candidate = prev[candidate & WindowMask];
                        }
                    }

                    if (bestLength >= MinMatchLength)
                    {
                        int ringOffset = (InitialRingPosition + bestCandidate) & WindowMask;
                        chunk[chunkPos++] = (byte)ringOffset;
                        chunk[chunkPos++] = (byte)(((ringOffset >> 4) & 0xf0) | (bestLength - MinMatchLength));

                        int insertEnd = position + bestLength;
                        int maxInsert = lastHashPos + 1;
                        if (insertEnd > maxInsert) insertEnd = maxInsert;

                        // Fast path for constant-byte RLE runs (e.g., large zero-filled save banks):
                        // bestCandidate == position - 1 implies source[position-1 .. position+bestLength-1] are
                        // all identical, so inserting only the final 3 positions keeps the hash head hot at ~6x speed.
                        int insertStart = (bestLength == MaxMatchLength && bestCandidate == position - 1)
                            ? Math.Max(position, insertEnd - 3)
                            : position;
                        for (int p = insertStart; p < insertEnd; p++)
                            Insert(source, p, head, prev);

                        position += bestLength;
                    }
                    else
                    {
                        flags |= (byte)(1 << bit);
                        chunk[chunkPos++] = source[position];
                        if (position <= lastHashPos)
                            Insert(source, position, head, prev);
                        position++;
                    }
                }

                chunk[flagIndex] = flags;
                totalOut += chunkPos - flagIndex;
            }

            if (totalOut >= srcLen)
                return source.ToArray();

            var result = new byte[totalOut];
            int dst = 0;
            if (completedChunks != null)
            {
                for (int i = 0; i < completedChunks.Count; i++)
                {
                    (byte[] buf, int len) = completedChunks[i];
                    Buffer.BlockCopy(buf, 0, result, dst, len);
                    dst += len;
                }
            }
            if (chunkPos > 0)
                Buffer.BlockCopy(chunk, 0, result, dst, chunkPos);
            return result;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
            if (completedChunks != null)
            {
                for (int i = 0; i < completedChunks.Count; i++)
                    ArrayPool<byte>.Shared.Return(completedChunks[i].Buffer);
            }
            ArrayPool<int>.Shared.Return(prev);
            ArrayPool<int>.Shared.Return(head);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Hash3(byte b0, byte b1, byte b2)
    {
        uint v = (uint)(b0 | (b1 << 8) | (b2 << 16));
        return (int)((v * 2654435761u) >> (32 - HashBits));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Insert(ReadOnlySpan<byte> source, int position, int[] head, int[] prev)
    {
        int hash = Hash3(source[position], source[position + 1], source[position + 2]);
        prev[position & WindowMask] = head[hash];
        head[hash] = position;
    }
}
