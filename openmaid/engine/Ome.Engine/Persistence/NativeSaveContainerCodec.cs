using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using Ome.Engine.Sys4;

namespace Ome.Engine.Persistence;

public enum NativeSaveMagic
{
    S3SD,
    S4SD,
    S5SD,
}

public readonly record struct NativeSystemTime(
    ushort Year,
    ushort Month,
    ushort DayOfWeek,
    ushort Day,
    ushort Hour,
    ushort Minute,
    ushort Second,
    ushort Milliseconds)
{
    public static NativeSystemTime FromLocalDateTime(DateTime value)
    {
        DateTime local = value.Kind == DateTimeKind.Local ? value : value.ToLocalTime();
        return new NativeSystemTime(
            (ushort)local.Year, (ushort)local.Month, (ushort)local.DayOfWeek, (ushort)local.Day,
            (ushort)local.Hour, (ushort)local.Minute, (ushort)local.Second, (ushort)local.Millisecond);
    }
}

public sealed record NativeSaveMetadata(
    NativeSaveMagic Magic,
    uint CompatibilityId,
    string GameId,
    NativeSystemTime Timestamp,
    uint AccumulatedPlaySeconds,
    int SaveVersion1,
    int SaveVersion2);

public sealed record NativeSaveDocument(
    NativeSaveMetadata Metadata,
    byte[] Payload,
    int BytesConsumed);

public sealed record NativeSaveEncodingOptions(uint XorSeed, ushort Multiplier)
{
    public static NativeSaveEncodingOptions Random()
    {
        Span<byte> random = stackalloc byte[6];
        // Native AGE uses rand() for this non-cryptographic save obfuscation seed/multiplier.
        // Random.Shared uses Bionic arc4random_buf@LIBC on Android with zero OpenSSL dependency.
        System.Random.Shared.NextBytes(random);
        uint seed = BinaryPrimitives.ReadUInt32LittleEndian(random);
        ushort multiplier = (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(random[4..]) | 1);
        return new NativeSaveEncodingOptions(seed, multiplier);
    }
}

/// <summary>
/// AGE's common S3SD/S4SD wrapper used by shared SAVE.DAT and numbered SAVE##.DAT files.
/// Payload serializers own the bytes inside this wrapper; this class owns the native header,
/// integrity checks, optional LZSS layer, and reversible DWORD transform.
/// </summary>
public static class NativeSaveContainerCodec
{
    public const int HeaderSize = 0x124;
    public const int Sys5HeaderSize = 0x214;
    public const int CodecFrameSize = 0x14;
    public const int FixedPrefixSize = HeaderSize + CodecFrameSize;
    public const int Sys5FixedPrefixSize = Sys5HeaderSize + CodecFrameSize;
    /// <summary>The game id is a NUL-terminated string in header bytes 0x08..0xf0 (0x10..0x1e0 UTF-16LE for S5SD).</summary>
    public const int GameIdAreaSize = 0xe8;
    public const int Sys5GameIdAreaSize = 0x1d0;
    /// <summary>Header +0xf0 (or +0x1e0 for S5SD): the byte length of the checked logical buffer (the payload plus its two CRC
    /// DWORDs). AGE's readers allocate <c>length / 4 + 1</c> DWORDs from it before decoding (shared
    /// <c>shared_profile_payload_read</c> and the numbered loader), so a zero makes them decode into a single DWORD
    /// and fail ("out of memory" on load). Every native file holds it; decoding does not need it.</summary>
    public const int CheckedLogicalLengthOffset = 0xf0;
    public const int Sys5CheckedLogicalLengthOffset = 0x1e0;

    public static int HeaderSizeFor(NativeSaveMagic magic)
        => magic == NativeSaveMagic.S5SD ? Sys5HeaderSize : HeaderSize;

    public static int FixedPrefixSizeFor(NativeSaveMagic magic)
        => HeaderSizeFor(magic) + CodecFrameSize;

    private static bool IsSys5Magic(ReadOnlySpan<byte> source)
        => source.Length >= 8
           && source[0] == (byte)'S' && source[1] == 0
           && source[2] == (byte)'5' && source[3] == 0
           && source[4] == (byte)'S' && source[5] == 0
           && source[6] == (byte)'D' && source[7] == 0;

    private const uint SeedIncrement = 0x0b0b0b0b;
    private const ushort MultiplierIncrement = 0x0b02;
    private const uint MsbPolynomial = 0x04c11db7;
    private const uint ReflectedPolynomial = 0xedb88320;
    private const int ArrayPoolMaxBufferBytes = 256 * 1024;
    private static readonly uint[] Crc32MsbTable = BuildMsbTable();
    private static readonly uint[] Crc32ReflectedTable = BuildReflectedTable();
    private static readonly Encoding ShiftJis = CreateShiftJis();
    private static readonly Encoding ShiftJisReplacing = CreateShiftJisReplacing();
    private static readonly Encoding GbkStrict = CreateGbkStrict();
    private static readonly Encoding Utf8Strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static byte[] Encode(
        ReadOnlySpan<byte> payload,
        NativeSaveMetadata metadata,
        NativeSaveEncodingOptions? options = null)
    {
        if ((payload.Length & 3) != 0)
            throw new ArgumentException("Native save payload length must be DWORD-aligned.", nameof(payload));
        if (metadata.SaveVersion2 < 0)
            throw new ArgumentOutOfRangeException(nameof(metadata), "SaveVersion2 cannot be negative.");

        options ??= NativeSaveEncodingOptions.Random();
        ValidateMultiplier(options.Multiplier);

        int checkedLogicalLength = checked(payload.Length + 8);
        uint logicalMsb = Crc32Msb(payload);
        uint logicalReflected = Crc32Reflected(payload);
        int headerSize = HeaderSizeFor(metadata.Magic);
        int fixedPrefixSize = headerSize + CodecFrameSize;
        int checkedLogicalOffset = metadata.Magic == NativeSaveMagic.S5SD
            ? Sys5CheckedLogicalLengthOffset
            : CheckedLogicalLengthOffset;

        if (!Compresses(metadata))
        {
            // Stream directly into the final container with zero intermediate copies or ArrayPool rentals.
            int encodedLength = checked(checkedLogicalLength * 2);
            byte[] result = new byte[checked(fixedPrefixSize + encodedLength)];
            WriteHeader(result.AsSpan(0, headerSize), metadata);
            BinaryPrimitives.WriteUInt32LittleEndian(
                result.AsSpan(checkedLogicalOffset), checked((uint)checkedLogicalLength));

            Span<byte> encoded = result.AsSpan(fixedPrefixSize, encodedLength);
            uint seed = options.XorSeed;
            ushort multiplier = options.Multiplier;
            int outOffset = 0;
            ExpandDword(logicalMsb, encoded, ref outOffset, ref seed, ref multiplier);
            ExpandDword(logicalReflected, encoded, ref outOffset, ref seed, ref multiplier);
            for (int input = 0; input < payload.Length; input += 4)
                ExpandDword(BinaryPrimitives.ReadUInt32LittleEndian(payload[input..]), encoded, ref outOffset, ref seed, ref multiplier);

            WriteCodecFrame(result.AsSpan(headerSize, CodecFrameSize), encoded, options);
            return result;
        }

        // Compressed path: build checkedLogical, LZSS-encode into `stored`, and release `checkedLogical` BEFORE
        // allocating the final container. Never rent giant (>256 KiB) arrays from ArrayPool<byte>.Shared, which would
        // pin 16+ MiB power-of-two buckets in process memory across auto-saves on 512 MiB Android devices.
        byte[] stored;
        byte[]? rentedCheckedLogical = null;
        try
        {
            byte[] checkedLogicalBuffer = checkedLogicalLength <= ArrayPoolMaxBufferBytes
                ? (rentedCheckedLogical = ArrayPool<byte>.Shared.Rent(checkedLogicalLength))
                : new byte[checkedLogicalLength];
            Span<byte> checkedLogical = checkedLogicalBuffer.AsSpan(0, checkedLogicalLength);
            BinaryPrimitives.WriteUInt32LittleEndian(checkedLogical, logicalMsb);
            BinaryPrimitives.WriteUInt32LittleEndian(checkedLogical[4..], logicalReflected);
            payload.CopyTo(checkedLogical[8..]);
            stored = LzssEncoder.EncodeOrVerbatim(checkedLogical);
        }
        finally
        {
            if (rentedCheckedLogical != null)
                ArrayPool<byte>.Shared.Return(rentedCheckedLogical);
        }

        // Stream the native 3-DWORD LZSS wrapper header + `stored` + zero-padded tail directly into `result`
        // without allocating or pooling an intermediate wrapper buffer.
        int nativeDwordCount = checked(stored.Length / 4 + 0x0d);
        int encodedCompressedLength = checked(nativeDwordCount * 8);
        byte[] compressedResult = new byte[checked(fixedPrefixSize + encodedCompressedLength)];
        WriteHeader(compressedResult.AsSpan(0, headerSize), metadata);
        BinaryPrimitives.WriteUInt32LittleEndian(
            compressedResult.AsSpan(checkedLogicalOffset), checked((uint)checkedLogicalLength));

        Span<byte> compressedEncoded = compressedResult.AsSpan(fixedPrefixSize, encodedCompressedLength);
        uint cSeed = options.XorSeed;
        ushort cMultiplier = options.Multiplier;
        int cOut = 0;
        ExpandDword(checked((uint)checkedLogicalLength), compressedEncoded, ref cOut, ref cSeed, ref cMultiplier);
        ExpandDword(checked((uint)checkedLogicalLength), compressedEncoded, ref cOut, ref cSeed, ref cMultiplier);
        ExpandDword(checked((uint)stored.Length), compressedEncoded, ref cOut, ref cSeed, ref cMultiplier);

        int fullDwords = stored.Length / 4;
        for (int i = 0; i < fullDwords; i++)
            ExpandDword(BinaryPrimitives.ReadUInt32LittleEndian(stored.AsSpan(i * 4, 4)), compressedEncoded, ref cOut, ref cSeed, ref cMultiplier);

        int writtenDwords = 3 + fullDwords;
        int tailBytes = stored.Length & 3;
        if (tailBytes != 0)
        {
            uint tail = 0;
            int tailOffset = fullDwords * 4;
            for (int b = 0; b < tailBytes; b++)
                tail |= (uint)stored[tailOffset + b] << (b * 8);
            ExpandDword(tail, compressedEncoded, ref cOut, ref cSeed, ref cMultiplier);
            writtenDwords++;
        }
        for (int d = writtenDwords; d < nativeDwordCount; d++)
            ExpandDword(0u, compressedEncoded, ref cOut, ref cSeed, ref cMultiplier);

        WriteCodecFrame(compressedResult.AsSpan(headerSize, CodecFrameSize), compressedEncoded, options);
        return compressedResult;
    }

    private static void WriteCodecFrame(Span<byte> frame, ReadOnlySpan<byte> encoded, NativeSaveEncodingOptions options)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(frame, checked((uint)(encoded.Length / 4)));
        BinaryPrimitives.WriteUInt32LittleEndian(frame[4..], Crc32Msb(encoded));
        BinaryPrimitives.WriteUInt32LittleEndian(frame[8..], Crc32Reflected(encoded));
        BinaryPrimitives.WriteUInt32LittleEndian(frame[12..], options.XorSeed);
        BinaryPrimitives.WriteUInt32LittleEndian(frame[16..], options.Multiplier);
    }

    private static void ExpandDword(uint value, Span<byte> encoded, ref int output, ref uint seed, ref ushort multiplier)
    {
        uint mixed = value ^ seed;
        BinaryPrimitives.WriteUInt32LittleEndian(encoded[output..], (mixed >> 16) * multiplier);
        BinaryPrimitives.WriteUInt32LittleEndian(encoded[(output + 4)..], (mixed & 0xffff) * multiplier);
        output += 8;
        seed = unchecked(seed + SeedIncrement);
        multiplier = unchecked((ushort)(multiplier + MultiplierIncrement));
    }

    public static NativeSaveDocument Decode(ReadOnlySpan<byte> source)
    {
        bool isSys5 = IsSys5Magic(source);
        int headerSize = isSys5 ? Sys5HeaderSize : HeaderSize;
        int fixedPrefixSize = headerSize + CodecFrameSize;
        if (source.Length < fixedPrefixSize)
            throw new InvalidDataException("Native save container is shorter than its fixed header.");

        NativeSaveMetadata metadata = ReadMetadata(source);
        ReadOnlySpan<byte> frame = source.Slice(headerSize, CodecFrameSize);
        uint encodedDwordCount = BinaryPrimitives.ReadUInt32LittleEndian(frame);
        if ((encodedDwordCount & 1) != 0)
            throw new InvalidDataException("Native save encoded DWORD count is not even.");
        if (encodedDwordCount > int.MaxValue / 4)
            throw new InvalidDataException("Native save encoded DWORD count is too large.");
        int encodedLength = (int)encodedDwordCount * 4;
        if (encodedLength > source.Length - fixedPrefixSize)
            throw new InvalidDataException("Native save encoded payload is truncated.");

        ReadOnlySpan<byte> encoded = source.Slice(fixedPrefixSize, encodedLength);
        uint expectedMsb = BinaryPrimitives.ReadUInt32LittleEndian(frame[4..]);
        uint expectedReflected = BinaryPrimitives.ReadUInt32LittleEndian(frame[8..]);
        if (Crc32Msb(encoded) != expectedMsb || Crc32Reflected(encoded) != expectedReflected)
            throw new InvalidDataException("Native save encoded payload checksum mismatch.");

        uint seed = BinaryPrimitives.ReadUInt32LittleEndian(frame[12..]);
        uint storedMultiplier = BinaryPrimitives.ReadUInt32LittleEndian(frame[16..]);
        if ((storedMultiplier & 0xffff0000) != 0)
            throw new InvalidDataException("Native save multiplier contains unexpected high bits.");
        ushort multiplier = (ushort)storedMultiplier;
        ValidateMultiplier(multiplier);

        byte[] transformInput = InverseTransform(encoded, seed, multiplier);
        byte[] checkedLogical = Compresses(metadata)
            ? DecodeCompressedWrapper(transformInput)
            : transformInput;
        if (checkedLogical.Length < 8 || (checkedLogical.Length & 3) != 0)
            throw new InvalidDataException("Native save logical payload has an invalid length.");

        ReadOnlySpan<byte> payload = checkedLogical.AsSpan(8);
        uint logicalMsb = BinaryPrimitives.ReadUInt32LittleEndian(checkedLogical);
        uint logicalReflected = BinaryPrimitives.ReadUInt32LittleEndian(checkedLogical.AsSpan(4));
        if (Crc32Msb(payload) != logicalMsb || Crc32Reflected(payload) != logicalReflected)
            throw new InvalidDataException("Native save logical payload checksum mismatch.");

        return new NativeSaveDocument(
            metadata,
            payload.ToArray(),
            checked(fixedPrefixSize + encodedLength));
    }

    /// <summary>Whether the logical buffer goes through the LZSS wrapper: where the major version, SaveVersion1 at
    /// header +0x11c, is 2 or more. The writer (4.24J save_container_encode_and_write@0x42fac0, 4.15D 0x42a6f0) tests
    /// the argument it stores at +0x11c, and the reader (4.24J 0x42ff80) the major version it expects; 戦女神ZERO's
    /// 3.0 is compressed (docs/sys4-format-notes.md).</summary>
    public static bool Compresses(NativeSaveMetadata metadata) => metadata.SaveVersion1 >= 2;

    /// <summary>Read only the fixed native header, matching metadata-query opcode 0x1a0.</summary>
    public static NativeSaveMetadata ReadMetadata(ReadOnlySpan<byte> source)
    {
        if (IsSys5Magic(source))
        {
            if (source.Length < Sys5HeaderSize)
                throw new InvalidDataException("Native S5SD save container is shorter than its metadata header.");
            return ReadSys5Header(source[..Sys5HeaderSize]);
        }
        if (source.Length < HeaderSize)
            throw new InvalidDataException("Native save container is shorter than its metadata header.");
        return ReadHeader(source[..HeaderSize]);
    }

    public static uint Crc32Msb(ReadOnlySpan<byte> data)
    {
        if (Ome.Engine.Hosting.NativeAcceleration.Crc32Msb is { } nativeCrc)
            return nativeCrc(data);
        uint[] table = Crc32MsbTable;
        uint crc = uint.MaxValue;
        for (int i = 0; i < data.Length; i++)
            crc = (crc << 8) ^ table[(byte)(crc >> 24) ^ data[i]];
        return ~crc;
    }

    public static uint Crc32Reflected(ReadOnlySpan<byte> data)
    {
        if (Ome.Engine.Hosting.NativeAcceleration.Crc32Reflected is { } nativeCrc)
            return nativeCrc(data);
        uint[] table = Crc32ReflectedTable;
        uint crc = uint.MaxValue;
        for (int i = 0; i < data.Length; i++)
            crc = (crc >> 8) ^ table[(byte)(crc ^ data[i])];
        return ~crc;
    }

    private static void WriteHeader(Span<byte> header, NativeSaveMetadata metadata)
    {
        if (metadata.Magic == NativeSaveMagic.S5SD)
        {
            WriteSys5Header(header, metadata);
            return;
        }
        header.Clear();
        WriteMagic(header, metadata.Magic);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], metadata.CompatibilityId);

        if (metadata.GameId.Contains('\0'))
            throw new ArgumentException("Native save game id cannot contain NUL.", nameof(metadata));
        // Use CP932 replacing encoder (never throws EncoderFallbackException on non-CP932 characters,
        // and stays Shift-JIS compatible even when CP936 or word.mai is active for script strings).
        byte[] gameId = Sys4TextEncoding.ActiveCodePage == 932 && !Sys4TextEncoding.IsWordMaiActive
            ? Sys4TextEncoding.Replacing.GetBytes(metadata.GameId)
            : ShiftJisReplacing.GetBytes(metadata.GameId);
        if (gameId.Length >= GameIdAreaSize)
            throw new ArgumentException(
                $"Native save game id must fit in {GameIdAreaSize - 1} Shift-JIS bytes.", nameof(metadata));
        gameId.CopyTo(header[8..]);

        WriteTimestampAndVersions(header, 0x108, metadata);
    }

    private static void WriteSys5Header(Span<byte> header, NativeSaveMetadata metadata)
    {
        header.Clear();
        header[0] = (byte)'S';
        header[2] = (byte)'5';
        header[4] = (byte)'S';
        header[6] = (byte)'D';
        uint compat = metadata.CompatibilityId;
        for (int i = 0; i < 4; i++)
            header[8 + i * 2] = (byte)((compat >> (i * 8)) & 0xff);

        if (metadata.GameId.Contains('\0'))
            throw new ArgumentException("Native save game id cannot contain NUL.", nameof(metadata));
        byte[] gameId = Encoding.Unicode.GetBytes(metadata.GameId);
        if (gameId.Length > Sys5GameIdAreaSize - 2)
            throw new ArgumentException(
                $"Native S5SD save game id must fit in {Sys5GameIdAreaSize - 2} UTF-16LE bytes.", nameof(metadata));
        gameId.CopyTo(header[0x10..]);

        WriteTimestampAndVersions(header, 0x1f8, metadata);
    }

    private static void WriteTimestampAndVersions(Span<byte> header, int timeOffset, NativeSaveMetadata metadata)
    {
        Span<byte> systemTime = header.Slice(timeOffset, 16);
        BinaryPrimitives.WriteUInt16LittleEndian(systemTime, metadata.Timestamp.Year);
        BinaryPrimitives.WriteUInt16LittleEndian(systemTime[2..], metadata.Timestamp.Month);
        BinaryPrimitives.WriteUInt16LittleEndian(systemTime[4..], metadata.Timestamp.DayOfWeek);
        BinaryPrimitives.WriteUInt16LittleEndian(systemTime[6..], metadata.Timestamp.Day);
        BinaryPrimitives.WriteUInt16LittleEndian(systemTime[8..], metadata.Timestamp.Hour);
        BinaryPrimitives.WriteUInt16LittleEndian(systemTime[10..], metadata.Timestamp.Minute);
        BinaryPrimitives.WriteUInt16LittleEndian(systemTime[12..], metadata.Timestamp.Second);
        BinaryPrimitives.WriteUInt16LittleEndian(systemTime[14..], metadata.Timestamp.Milliseconds);
        BinaryPrimitives.WriteUInt32LittleEndian(header[(timeOffset + 0x10)..], metadata.AccumulatedPlaySeconds);
        BinaryPrimitives.WriteInt32LittleEndian(header[(timeOffset + 0x14)..], metadata.SaveVersion1);
        BinaryPrimitives.WriteInt32LittleEndian(header[(timeOffset + 0x18)..], metadata.SaveVersion2);
    }

    private static NativeSaveMetadata ReadSys5Header(ReadOnlySpan<byte> header)
    {
        if (!IsSys5Magic(header))
            throw new InvalidDataException("Native S5SD save magic is invalid.");
        Span<byte> compatBytes = stackalloc byte[4];
        for (int i = 0; i < 4; i++)
            compatBytes[i] = header[8 + i * 2];
        uint compatibilityId = BinaryPrimitives.ReadUInt32LittleEndian(compatBytes);

        ReadOnlySpan<byte> gameIdBytes = header.Slice(0x10, Sys5GameIdAreaSize);
        int end = -1;
        for (int i = 0; i + 1 < gameIdBytes.Length; i += 2)
        {
            if (gameIdBytes[i] == 0 && gameIdBytes[i + 1] == 0)
            {
                end = i;
                break;
            }
        }
        if (end < 0)
            throw new InvalidDataException("Native S5SD save game id is not NUL-terminated.");
        string gameId = Encoding.Unicode.GetString(gameIdBytes[..end]);

        ReadOnlySpan<byte> systemTime = header.Slice(0x1f8, 16);
        var timestamp = new NativeSystemTime(
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[2..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[4..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[6..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[8..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[10..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[12..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[14..]));

        return new NativeSaveMetadata(
            NativeSaveMagic.S5SD,
            compatibilityId,
            gameId,
            timestamp,
            BinaryPrimitives.ReadUInt32LittleEndian(header[0x208..]),
            BinaryPrimitives.ReadInt32LittleEndian(header[0x20c..]),
            BinaryPrimitives.ReadInt32LittleEndian(header[0x210..]));
    }

    private static NativeSaveMetadata ReadHeader(ReadOnlySpan<byte> header)
    {
        NativeSaveMagic magic = ReadMagic(header);
        uint compatibilityId = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
        ReadOnlySpan<byte> gameIdBytes = header.Slice(8, GameIdAreaSize);
        int terminator = gameIdBytes.IndexOf((byte)0);
        if (terminator < 0)
            throw new InvalidDataException("Native save game id is not NUL-terminated.");
        ReadOnlySpan<byte> rawGameId = gameIdBytes[..terminator];
        string gameId = DecodeHeaderGameId(rawGameId);

        ReadOnlySpan<byte> systemTime = header[0x108..0x118];
        var timestamp = new NativeSystemTime(
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[2..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[4..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[6..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[8..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[10..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[12..]),
            BinaryPrimitives.ReadUInt16LittleEndian(systemTime[14..]));

        return new NativeSaveMetadata(
            magic,
            compatibilityId,
            gameId,
            timestamp,
            BinaryPrimitives.ReadUInt32LittleEndian(header[0x118..]),
            BinaryPrimitives.ReadInt32LittleEndian(header[0x11c..]),
            BinaryPrimitives.ReadInt32LittleEndian(header[0x120..]));
    }

    private static byte[] DecodeCompressedWrapper(ReadOnlySpan<byte> wrapper)
    {
        if (wrapper.Length < 12)
            throw new InvalidDataException("Native save compressed wrapper is truncated.");
        uint originalLength = BinaryPrimitives.ReadUInt32LittleEndian(wrapper);
        uint consumedLength = BinaryPrimitives.ReadUInt32LittleEndian(wrapper[4..]);
        uint storedLength = BinaryPrimitives.ReadUInt32LittleEndian(wrapper[8..]);
        const uint MaxOriginalLength = 64u * 1024u * 1024u;
        if (originalLength != consumedLength)
            throw new InvalidDataException("Native save LZSS wrapper length fields disagree.");
        if (originalLength > MaxOriginalLength || storedLength > int.MaxValue ||
            storedLength > (uint)(wrapper.Length - 12))
            throw new InvalidDataException("Native save LZSS wrapper length is invalid.");

        ReadOnlySpan<byte> stored = wrapper.Slice(12, (int)storedLength);
        return storedLength == originalLength
            ? stored.ToArray()
            : LzssDecoder.Decode(stored, (int)originalLength, "native save LZSS");
    }

    private static byte[] InverseTransform(ReadOnlySpan<byte> encoded, uint seed, ushort multiplier)
    {
        if ((encoded.Length & 7) != 0)
            throw new InvalidDataException("Native save encoded transform length is invalid.");
        byte[] source = new byte[encoded.Length / 2];
        for (int input = 0, output = 0; input < encoded.Length; input += 8, output += 4)
        {
            uint highProduct = BinaryPrimitives.ReadUInt32LittleEndian(encoded[input..]);
            uint lowProduct = BinaryPrimitives.ReadUInt32LittleEndian(encoded[(input + 4)..]);
            if (highProduct % multiplier != 0 || lowProduct % multiplier != 0)
                throw new InvalidDataException("Native save transform product is not exactly divisible.");
            uint high = highProduct / multiplier;
            uint low = lowProduct / multiplier;
            if (high > ushort.MaxValue || low > ushort.MaxValue)
                throw new InvalidDataException("Native save transform quotient exceeds 16 bits.");

            uint mixed = high << 16 | low;
            BinaryPrimitives.WriteUInt32LittleEndian(source.AsSpan(output), mixed ^ seed);
            seed = unchecked(seed + SeedIncrement);
            multiplier = unchecked((ushort)(multiplier + MultiplierIncrement));
        }
        return source;
    }

    private static void WriteMagic(Span<byte> destination, NativeSaveMagic magic)
    {
        destination[0] = (byte)'S';
        destination[1] = magic == NativeSaveMagic.S3SD ? (byte)'3' : (byte)'4';
        destination[2] = (byte)'S';
        destination[3] = (byte)'D';
    }

    private static NativeSaveMagic ReadMagic(ReadOnlySpan<byte> source)
    {
        if (source[0] != 'S' || source[2] != 'S' || source[3] != 'D')
            throw new InvalidDataException("Native save magic is invalid.");
        return source[1] switch
        {
            (byte)'3' => NativeSaveMagic.S3SD,
            (byte)'4' => NativeSaveMagic.S4SD,
            _ => throw new InvalidDataException("Native save generation is unsupported."),
        };
    }

    private static void ValidateMultiplier(ushort multiplier)
    {
        if (multiplier == 0 || (multiplier & 1) == 0)
            throw new InvalidDataException("Native save multiplier must be a nonzero odd value.");
    }

    private static string DecodeHeaderGameId(ReadOnlySpan<byte> rawGameId)
    {
        try
        {
            return ShiftJis.GetString(rawGameId);
        }
        catch (DecoderFallbackException shiftJisError)
        {
            // Translated installs may write UTF-8 or GBK (CP936) titles into the save header.
            // Check strict UTF-8 before GBK because UTF-8 multi-byte sequences have strict framing and
            // would otherwise frequently decode as GBK mojibake.
            try
            {
                return Utf8Strict.GetString(rawGameId);
            }
            catch (DecoderFallbackException) { }

            try
            {
                return GbkStrict.GetString(rawGameId);
            }
            catch (DecoderFallbackException)
            {
                throw new InvalidDataException("Native save game id is not valid Shift-JIS, UTF-8, or GBK.", shiftJisError);
            }
        }
    }

    private static Encoding CreateShiftJis()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    }

    private static Encoding CreateShiftJisReplacing()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(932, EncoderFallback.ReplacementFallback, DecoderFallback.ExceptionFallback);
    }

    private static Encoding CreateGbkStrict()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    }

    private static uint[] BuildMsbTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i << 24;
            for (int bit = 0; bit < 8; bit++)
                c = (c & 0x80000000) != 0 ? (c << 1) ^ MsbPolynomial : c << 1;
            table[i] = c;
        }
        return table;
    }

    private static uint[] BuildReflectedTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int bit = 0; bit < 8; bit++)
                c = (c & 1) != 0 ? (c >> 1) ^ ReflectedPolynomial : c >> 1;
            table[i] = c;
        }
        return table;
    }
}
