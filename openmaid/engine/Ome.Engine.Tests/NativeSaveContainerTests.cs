using System.Buffers.Binary;
using System.Text;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Sys4;

public class NativeSaveContainerTests
{
    private static readonly NativeSystemTime Timestamp =
        new(2026, 7, 5, 24, 13, 42, 17, 321);

    [Fact]
    public void NativeCrcVariantsMatchIndependentCheckVectors()
    {
        byte[] input = Encoding.ASCII.GetBytes("123456789");
        Assert.Equal(0xfc891918u, NativeSaveContainerCodec.Crc32Msb(input));
        Assert.Equal(0xcbf43926u, NativeSaveContainerCodec.Crc32Reflected(input));
    }

    [Fact]
    public void LzssEncoderRoundTripsTheNativeRingDialect()
    {
        byte[] input = Encoding.ASCII.GetBytes(string.Concat(
            Enumerable.Repeat("HIMEGARI-HIMEGARI-0000000000000000-", 80)));
        byte[] encoded = LzssEncoder.EncodeOrVerbatim(input);

        Assert.True(encoded.Length < input.Length);
        Assert.Equal(input, LzssDecoder.Decode(encoded, input.Length, "save test"));

        byte[] incompressible = [1, 9, 2, 8, 3, 7, 4, 6];
        Assert.Equal(incompressible, LzssEncoder.EncodeOrVerbatim(incompressible));
    }

    // A control byte of eight back-references, each the longest (18 bytes), is the densest stream: 17 bytes expand to
    // 144. It decodes; a header claiming more than 9 bytes per input byte is refused before anything is allocated.
    [Fact]
    public void LzssDecoderRefusesAnExpandedSizeNoStreamCanEncode()
    {
        byte[] densest = new byte[17];
        for (int reference = 0; reference < 8; reference++) densest[2 + reference * 2] = 0x0f;   // length 3 + 15
        Assert.Equal(new byte[144], LzssDecoder.Decode(densest, 144, "densest"));

        var error = Assert.Throws<InvalidDataException>(() => LzssDecoder.Decode(densest, 17 * 9 + 1, "header"));
        Assert.Contains("exceeds what 17 bytes can encode", error.Message);
        Assert.Contains("exceeds", Assert.Throws<InvalidDataException>(
            () => LzssDecoder.Decode(new byte[4], int.MaxValue, "hostile")).Message);
        Assert.Contains("exceeds", Assert.Throws<InvalidDataException>(
            () => LzssDecoder.Decode(ReadOnlySpan<byte>.Empty, 1, "empty")).Message);
    }

    [Fact]
    public void VersionTwoContainerWritesNativeHeaderFrameAndRoundTrips()
    {
        byte[] payload = Enumerable.Range(0, 256)
            .SelectMany(i => BitConverter.GetBytes(i % 7))
            .ToArray();
        var metadata = new NativeSaveMetadata(
            NativeSaveMagic.S4SD, 0x10203040, "姫狩りDM", Timestamp, 54321, 3, 2);
        var options = new NativeSaveEncodingOptions(0x78563412, 0x1357);

        byte[] file = NativeSaveContainerCodec.Encode(payload, metadata, options);

        Assert.Equal("S4SD", Encoding.ASCII.GetString(file, 0, 4));
        Assert.Equal(0x10203040u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4)));
        Assert.Equal((ushort)2026, BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(0x108)));
        Assert.Equal((ushort)7, BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(0x10a)));
        Assert.Equal((ushort)24, BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(0x10e)));
        Assert.Equal(54321u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(0x118)));
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(0x11c)));
        Assert.Equal(2, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(0x120)));
        Assert.Equal(0x78563412u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(0x130)));
        Assert.Equal(0x1357u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(0x134)));
        // AGE's readers size their decode buffer from +0xf0, the checked logical length (payload + two CRCs).
        Assert.Equal((uint)(payload.Length + 8), BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(0xf0)));

        byte[] checkedLogical = new byte[payload.Length + 8];
        payload.CopyTo(checkedLogical.AsSpan(8));
        BinaryPrimitives.WriteUInt32LittleEndian(
            checkedLogical, NativeSaveContainerCodec.Crc32Msb(payload));
        BinaryPrimitives.WriteUInt32LittleEndian(
            checkedLogical.AsSpan(4), NativeSaveContainerCodec.Crc32Reflected(payload));
        byte[] stored = LzssEncoder.EncodeOrVerbatim(checkedLogical);
        int expectedTransformDwords = stored.Length / 4 + 0x0d;
        Assert.Equal(
            checked((uint)(expectedTransformDwords * 2)),
            BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(0x124)));

        NativeSaveDocument decoded = NativeSaveContainerCodec.Decode(file);
        Assert.Equal(metadata, decoded.Metadata);
        Assert.Equal(payload, decoded.Payload);
        Assert.Equal(file.Length, decoded.BytesConsumed);
        Assert.Equal(metadata, NativeSaveContainerCodec.ReadMetadata(file.AsSpan(0, 0x124)));
    }

    [Fact]
    public void LegacyUncompressedContainerRoundTrips()
    {
        byte[] payload = Enumerable.Range(0, 64).Select(i => (byte)(i * 37)).ToArray();
        var metadata = new NativeSaveMetadata(
            NativeSaveMagic.S3SD, 77, "legacy", Timestamp, 9, 1, 1);

        byte[] file = NativeSaveContainerCodec.Encode(
            payload, metadata, new NativeSaveEncodingOptions(0xabcdef01, 3));
        NativeSaveDocument decoded = NativeSaveContainerCodec.Decode(file);

        Assert.Equal(metadata, decoded.Metadata);
        Assert.Equal(payload, decoded.Payload);
        Assert.Equal((uint)((payload.Length + 8) / 4 * 2),
            BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(0x124)));

        uint mixed = NativeSaveContainerCodec.Crc32Msb(payload) ^ 0xabcdef01;
        Assert.Equal((mixed >> 16) * 3,
            BinaryPrimitives.ReadUInt32LittleEndian(
                file.AsSpan(NativeSaveContainerCodec.FixedPrefixSize)));
        Assert.Equal((mixed & 0xffff) * 3,
            BinaryPrimitives.ReadUInt32LittleEndian(
                file.AsSpan(NativeSaveContainerCodec.FixedPrefixSize + 4)));
    }

    /// <summary>The major version, not the minor, decides the LZSS wrapper (the writer tests the argument it stores at
    /// +0x11c): 戦女神ZERO's 3.0 is compressed, and a 1.10 is not.</summary>
    [Theory]
    [InlineData(3, 0, true)]
    [InlineData(2, 0, true)]
    [InlineData(1, 10, false)]
    public void TheMajorVersionDecidesTheCompression(int major, int minor, bool compressed)
    {
        byte[] payload = new byte[4096];
        var metadata = new NativeSaveMetadata(NativeSaveMagic.S4SD, 1, "test", Timestamp, 0, major, minor);

        byte[] file = NativeSaveContainerCodec.Encode(payload, metadata, new NativeSaveEncodingOptions(0x12345678, 3));

        Assert.Equal(compressed, NativeSaveContainerCodec.Compresses(metadata));
        uint encodedDwords = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(0x124));
        Assert.Equal(compressed, encodedDwords < (payload.Length + 8) / 4 * 2);
        Assert.Equal(payload, NativeSaveContainerCodec.Decode(file).Payload);
    }

    [Fact]
    public void EncodedChecksumAndExactDivisionRejectCorruption()
    {
        byte[] payload = Enumerable.Range(0, 16).SelectMany(BitConverter.GetBytes).ToArray();
        var metadata = new NativeSaveMetadata(
            NativeSaveMagic.S4SD, 1, "test", Timestamp, 0, 1, 1);
        byte[] file = NativeSaveContainerCodec.Encode(
            payload, metadata, new NativeSaveEncodingOptions(0x12345678, 3));

        byte[] crcFailure = file.ToArray();
        crcFailure[^1] ^= 0x80;
        Assert.Contains("checksum", Assert.Throws<InvalidDataException>(
            () => NativeSaveContainerCodec.Decode(crcFailure)).Message);

        byte[] divisionFailure = file.ToArray();
        int encodedOffset = NativeSaveContainerCodec.FixedPrefixSize;
        uint firstProduct = BinaryPrimitives.ReadUInt32LittleEndian(divisionFailure.AsSpan(encodedOffset));
        BinaryPrimitives.WriteUInt32LittleEndian(divisionFailure.AsSpan(encodedOffset), firstProduct + 1);
        ReadOnlySpan<byte> encoded = divisionFailure.AsSpan(encodedOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(
            divisionFailure.AsSpan(0x128), NativeSaveContainerCodec.Crc32Msb(encoded));
        BinaryPrimitives.WriteUInt32LittleEndian(
            divisionFailure.AsSpan(0x12c), NativeSaveContainerCodec.Crc32Reflected(encoded));

        Assert.Contains("divisible", Assert.Throws<InvalidDataException>(
            () => NativeSaveContainerCodec.Decode(divisionFailure)).Message);
    }

    [Fact]
    public void IdentityUsesNativeLayoutTwoVersionCompatibility()
    {
        var identity = new NativeSaveIdentity(NativeSaveMagic.S4SD, 9, "game", 2, 10);
        identity.Validate(identity.CreateMetadata(Timestamp, 0) with { SaveVersion2 = 20 });

        Assert.Throws<InvalidDataException>(() =>
            identity.Validate(identity.CreateMetadata(Timestamp, 0) with { SaveVersion1 = 3 }));
        Assert.Throws<InvalidDataException>(() =>
            identity.Validate(identity.CreateMetadata(Timestamp, 0) with { GameId = "other" }));
    }

    [Fact]
    public void IdentityChecksTheGameIdButNotTheEngineCompatibilityIdLikeAge()
    {
        const string Misspelled = "蟋ｫ迢ｩ繧翫ム繝ｳ繧ｸ繝ｧ繝ｳ繝槭う繧ｹ繧ｿ繝ｼ";
        var identity = new NativeSaveIdentity(
            NativeSaveMagic.S4SD, 0x4a343234, "姫狩りダンジョンマイスター", 3, 10, LegacyGameIds: [Misspelled]);
        NativeSaveMetadata written = identity.CreateMetadata(Timestamp, 0);

        // save_container_read_and_decode compares magic, game id and versions only: a save written by an older
        // AGE.EXE ("422B") loads in the current one ("424J").
        identity.Validate(written with { CompatibilityId = 0x42323234 });
        identity.Validate(written with { GameId = Misspelled });
        Assert.Throws<InvalidDataException>(() => identity.Validate(written with { GameId = "other" }));
        Assert.Equal("姫狩りダンジョンマイスター", written.GameId);
        Assert.Equal(0x4a343234u, written.CompatibilityId);
    }

    [Fact]
    public void DirectoryStoreLoadsOtherEngineBuildsAndRewritesLegacyGameIds()
    {
        string root = Path.Combine(Path.GetTempPath(), "ome-native-identity-" + Guid.NewGuid().ToString("N"));
        try
        {
            const string Misspelled = "蟋ｫ迢ｩ繧翫ム繝ｳ繧ｸ繝ｧ繝ｳ繝槭う繧ｹ繧ｿ繝ｼ";
            var current = new NativeSaveIdentity(
                NativeSaveMagic.S4SD, 0x4a343234, "姫狩りダンジョンマイスター", 3, 10, LegacyGameIds: [Misspelled]);
            var olderEngine = current with { CompatibilityId = 0x42323234, LegacyGameIds = null };
            var earlierPort = current with { GameId = Misspelled, LegacyGameIds = null };
            byte[] payload = Enumerable.Repeat((byte)0x44, 64).ToArray();
            new DirectoryNativeDatStore(root, olderEngine).SaveNumbered(0, payload, Timestamp, 1);
            new DirectoryNativeDatStore(root, earlierPort).SaveShared(payload, Timestamp, 2);

            var store = new DirectoryNativeDatStore(root, current);
            Assert.Equal(0x42323234u, store.QueryNumberedMetadata(0)!.CompatibilityId);
            Assert.Equal(payload, store.LoadNumbered(0)!.Payload);
            Assert.Equal(Misspelled, store.LoadShared()!.Metadata.GameId);

            store.SaveShared(payload, Timestamp, 3);
            Assert.Equal("姫狩りダンジョンマイスター", store.LoadShared()!.Metadata.GameId);
            Assert.Throws<InvalidDataException>(() =>
                new DirectoryNativeDatStore(root, earlierPort).LoadNumbered(0));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DirectoryStoreKeepsSharedBackupFallbackAndDirectNumberedFiles()
    {
        string root = Path.Combine(Path.GetTempPath(), "ome-native-save-" + Guid.NewGuid().ToString("N"));
        try
        {
            var identity = new NativeSaveIdentity(NativeSaveMagic.S4SD, 123, "himegari-test", 3, 2);
            var store = new DirectoryNativeDatStore(root, identity);
            byte[] first = Enumerable.Repeat((byte)0x11, 64).ToArray();
            byte[] second = Enumerable.Repeat((byte)0x22, 64).ToArray();
            byte[] numbered = Enumerable.Repeat((byte)0x33, 64).ToArray();

            store.SaveShared(first, Timestamp, 10);
            Assert.True(File.Exists(Path.Combine(root, "SAVE.DAT")));
            Assert.False(File.Exists(Path.Combine(root, "$$SAVE.DAT")));
            Assert.False(File.Exists(Path.Combine(root, "SAVE.BAK")));

            store.SaveShared(second, Timestamp, 20);
            Assert.Equal(second, store.LoadShared()!.Payload);
            Assert.True(File.Exists(Path.Combine(root, "SAVE.BAK")));

            string primary = Path.Combine(root, "SAVE.DAT");
            byte[] corrupt = File.ReadAllBytes(primary);
            corrupt[^1] ^= 1;
            File.WriteAllBytes(primary, corrupt);
            Assert.Equal(first, store.LoadShared()!.Payload);

            store.SaveNumbered(4, numbered, Timestamp, 30);
            Assert.True(File.Exists(Path.Combine(root, "SAVE04.DAT")));
            Assert.Equal(numbered, store.LoadNumbered(4)!.Payload);
            Assert.Null(store.LoadNumbered(5));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    // Numbered saves and thumbnails are written beside the slot and moved over it, so the slot always holds a whole
    // file; the temporary does not survive the write.
    [Fact]
    public void DirectoryStoreReplacesNumberedFilesAndThumbnailsWithoutLeavingATemporary()
    {
        string root = Path.Combine(Path.GetTempPath(), "ome-native-replace-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new DirectoryNativeDatStore(root, new NativeSaveIdentity(NativeSaveMagic.S4SD, 123, "replace-test", 3, 2));
            byte[] first = Enumerable.Repeat((byte)0x11, 64).ToArray();
            byte[] second = Enumerable.Repeat((byte)0x22, 96).ToArray();

            store.SaveNumbered(4, first, Timestamp, 1);
            store.SaveNumbered(4, second, Timestamp, 2);
            Assert.Equal(second, store.LoadNumbered(4)!.Payload);
            Assert.Equal(2u, store.QueryNumberedMetadata(4)!.AccumulatedPlaySeconds);

            store.SaveNumberedFile(4, first, [1, 2, 3, 4], Timestamp, 3);
            NativeNumberedSaveFile replaced = store.LoadNumberedFile(4)!;
            Assert.Equal(first, replaced.Document.Payload);
            Assert.Equal([1, 2, 3, 4], replaced.HistoryTail);

            store.SaveNumberedThumbnail(4, [0x42, 0x4d, 1]);
            store.SaveNumberedThumbnail(4, [0x42, 0x4d, 2, 2]);
            Assert.Equal([0x42, 0x4d, 2, 2], store.LoadNumberedThumbnail(4));

            Assert.Equal(
                [DirectoryNativeDatStore.NumberedFileName(4), DirectoryNativeDatStore.NumberedThumbnailFileName(4)],
                Directory.GetFiles(root).Select(Path.GetFileName).Order(StringComparer.OrdinalIgnoreCase));
            Assert.Empty(Directory.GetFiles(root, "*.tmp"));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void RandomEncodingOptionsProduceValidOddMultipliersAndRoundTrip()
    {
        var seeds = new HashSet<uint>();
        for (int i = 0; i < 64; i++)
        {
            NativeSaveEncodingOptions options = NativeSaveEncodingOptions.Random();
            Assert.NotEqual((ushort)0, options.Multiplier);
            Assert.Equal(1, options.Multiplier & 1);
            seeds.Add(options.XorSeed);
        }
        Assert.True(seeds.Count > 1, "Expected Random() to vary XorSeed across draws.");

        byte[] payload = Enumerable.Range(0, 64).SelectMany(BitConverter.GetBytes).ToArray();
        var metadata = new NativeSaveMetadata(NativeSaveMagic.S4SD, 0x4a343234, "random-test", Timestamp, 42, 3, 10);
        byte[] encoded = NativeSaveContainerCodec.Encode(payload, metadata);

        uint storedMultiplier = BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(0x134));
        Assert.InRange(storedMultiplier, 1u, ushort.MaxValue);
        Assert.Equal(1u, storedMultiplier & 1u);

        NativeSaveDocument decoded = NativeSaveContainerCodec.Decode(encoded);
        Assert.Equal(metadata, decoded.Metadata);
        Assert.Equal(payload, decoded.Payload);
    }

    [Fact]
    public void NativeSaveContainerCodecDoesNotDependOnSystemSecurityCryptography()
    {
        // Android NativeAOT (linux-bionic-arm64) statically links System.Security.Cryptography.Native.OpenSsl
        // whenever any reachable runtime code uses System.Security.Cryptography, which dlopens libssl.so and fails on Android.
        string source = File.ReadAllText(Path.Combine(
            Paths.Repo, "engine", "Ome.Engine", "Persistence", "NativeSaveContainerCodec.cs"));
        Assert.DoesNotContain("System.Security.Cryptography", source, StringComparison.Ordinal);
        Assert.DoesNotContain("RandomNumberGenerator", source, StringComparison.Ordinal);
    }

    [Fact]
    public void SaveAndShutdownFlushCatchPlatformAndTypeInitializationFailuresWithoutCrashing()
    {
        Func<Exception>[] failures =
        [
            () => new PlatformNotSupportedException("platform unsupported"),
            () => new NotSupportedException("not supported"),
            () => new TypeInitializationException("FakeCodec", new InvalidOperationException("native init failed")),
        ];

        foreach (Func<Exception> createFailure in failures)
        {
            var store = new ThrowingDatStore(createFailure);
            var saves = new SavesAndSettings(store: store);
            SkipAndAuto skip = SkipAndAuto.WithSystemClock();
            Graphics graphics = Graphics.Headless();
            var records = new NumberedSaveRecords(
                new ScriptMemory(),
                Audio.Silent(skip),
                graphics,
                TextManager.Headless(graphics, skip),
                () => [new NativeSavedScriptFrame(0, 1, [], 0, 0)],
                releaseSurfacesOnLoad: false);

            Assert.Equal(1, saves.SaveNumbered(0, records));
            Assert.Equal(NumberedLoad.Failed, saves.LoadNumbered(0, restoreHistory: true, records));
            Assert.Null(saves.RestoringFrames);

            SharedProfileShutdownFlushResult flush = saves.FlushSharedProfileOnShutdown();
            Assert.Equal(SharedProfileShutdownFlushOutcome.Failed, flush.Outcome);
            Assert.NotNull(flush.Error);
            Assert.NotEmpty(flush.Error);
        }
    }

    [Fact]
    public void StreamingEncodeRoundTripsLargeCompressedIncompressibleAndUncompressedPayloads()
    {
        var metadataCompressed = new NativeSaveMetadata(
            NativeSaveMagic.S4SD, 0x49383434, "sankai-large", Timestamp, 1234, 3, 10);
        var metadataUncompressed = new NativeSaveMetadata(
            NativeSaveMagic.S4SD, 0x49383434, "sankai-legacy", Timestamp, 1234, 1, 10);
        var options = new NativeSaveEncodingOptions(0x5a5a1234, 0x1111);

        // > 256 KiB compressible payload (exercises non-pooled allocation path and LZSS wrapper streaming).
        byte[] largeCompressible = new byte[320 * 1024];
        for (int i = 0; i < largeCompressible.Length; i++)
            largeCompressible[i] = (byte)((i & 0x1f) ^ ((i >> 10) & 0x7));
        byte[] encodedComp = NativeSaveContainerCodec.Encode(largeCompressible, metadataCompressed, options);
        Assert.True(encodedComp.Length < largeCompressible.Length);
        NativeSaveDocument decodedComp = NativeSaveContainerCodec.Decode(encodedComp);
        Assert.Equal(metadataCompressed, decodedComp.Metadata);
        Assert.Equal(largeCompressible, decodedComp.Payload);
        Assert.Equal(encodedComp.Length, decodedComp.BytesConsumed);

        // > 256 KiB incompressible payload (falls back to verbatim inside LZSS wrapper).
        byte[] largeIncompressible = new byte[300 * 1024];
        new Random(42).NextBytes(largeIncompressible);
        byte[] encodedVerb = NativeSaveContainerCodec.Encode(largeIncompressible, metadataCompressed, options);
        NativeSaveDocument decodedVerb = NativeSaveContainerCodec.Decode(encodedVerb);
        Assert.Equal(largeIncompressible, decodedVerb.Payload);

        // Payload whose LZSS-compressed byte length is not a multiple of 4 (exercises tail zero-padding in streaming Encode).
        byte[] oddTailPayload = new byte[128];
        for (int i = 0; i < oddTailPayload.Length; i++) oddTailPayload[i] = (byte)(i < 16 ? i : 0xAA);
        byte[] encodedOdd = NativeSaveContainerCodec.Encode(oddTailPayload, metadataCompressed, options);
        Assert.Equal(oddTailPayload, NativeSaveContainerCodec.Decode(encodedOdd).Payload);

        // > 256 KiB uncompressed container (v1 < 2 streams directly into result).
        byte[] encodedRaw = NativeSaveContainerCodec.Encode(largeIncompressible, metadataUncompressed, options);
        NativeSaveDocument decodedRaw = NativeSaveContainerCodec.Decode(encodedRaw);
        Assert.Equal(metadataUncompressed, decodedRaw.Metadata);
        Assert.Equal(largeIncompressible, decodedRaw.Payload);
    }

    [Theory]
    [InlineData("天结城堡大师")]
    [InlineData("天结迷宫大师")]
    public void SaveContainerAndReadTextCodecAcceptGbkChinesePatchedGameIds(string gbkTitle)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding cp932Strict = Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        Encoding cp936Strict = Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

        byte[] gbkBytes = cp936Strict.GetBytes(gbkTitle);
        Assert.Throws<DecoderFallbackException>(() => cp932Strict.GetString(gbkBytes));

        // 1. S4SD save container (SAVE.DAT / SAVE##.DAT) with GBK bytes in header +0x08..+0x107.
        byte[] payload = Enumerable.Range(0, 64).Select(i => (byte)(i * 13)).ToArray();
        var placeholder = new NativeSaveMetadata(NativeSaveMagic.S4SD, 0x49383434, "placeholder", Timestamp, 77, 3, 10);
        byte[] encodedSave = NativeSaveContainerCodec.Encode(payload, placeholder, new NativeSaveEncodingOptions(0x13572468, 7));
        Array.Clear(encodedSave, 8, 256);
        gbkBytes.CopyTo(encodedSave, 8);

        NativeSaveMetadata meta = NativeSaveContainerCodec.ReadMetadata(encodedSave);
        Assert.Equal(gbkTitle, meta.GameId);
        NativeSaveDocument doc = NativeSaveContainerCodec.Decode(encodedSave);
        Assert.Equal(gbkTitle, doc.Metadata.GameId);
        Assert.Equal(payload, doc.Payload);

        // 2. S3RT read-text database (RT.DAT) with GBK bytes in header +0x08..+0x107.
        var canonical = new NativeSaveIdentity(NativeSaveMagic.S4SD, 0x49383434, "天結いキャッスルマイスター", 3, 10);
        var accepting = canonical.WithCatalogTitleBytes(gbkBytes);
        var snapshot = new ReadTextDatabaseSnapshot([new ReadTextScriptRecord(0x42, new uint[] { 1, 0, 1 })]);
        byte[] encodedRt = ReadTextDatabaseCodec.Encode(snapshot, canonical);
        Array.Clear(encodedRt, 8, 256);
        gbkBytes.CopyTo(encodedRt, 8);

        Assert.Throws<InvalidDataException>(() => ReadTextDatabaseCodec.Decode(encodedRt, canonical));
        ReadTextDatabaseSnapshot decodedRt = ReadTextDatabaseCodec.Decode(encodedRt, accepting);
        Assert.Equal(new uint[] { 1, 0, 1 }, decodedRt.Records[0x42]);

        // 3. Bytes invalid in BOTH CP932 and CP936 (lead byte 0x81 followed by invalid trail 0x20) are still rejected.
        byte[] invalidSave = encodedSave.ToArray();
        Array.Clear(invalidSave, 8, 256);
        invalidSave[8] = 0x81;
        invalidSave[9] = 0x20;
        Assert.Throws<InvalidDataException>(() => NativeSaveContainerCodec.ReadMetadata(invalidSave));

        byte[] invalidRt = encodedRt.ToArray();
        Array.Clear(invalidRt, 8, 256);
        invalidRt[8] = 0x81;
        invalidRt[9] = 0x20;
        Assert.Throws<InvalidDataException>(() => ReadTextDatabaseCodec.Decode(invalidRt, accepting));
    }

    [Fact]
    public void IdentityWithCatalogTitleBytesImportsGbkPcSavesWithoutChangingCanonicalWrittenGameId()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding cp936Strict = Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        string root = Path.Combine(Path.GetTempPath(), "ome-gbk-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            byte[] gbkTitleBytes = cp936Strict.GetBytes("天结城堡大师");
            byte[] collidingGbkBytes = cp936Strict.GetBytes("魔导巧壳");
            var canonical = new NativeSaveIdentity(NativeSaveMagic.S4SD, 0x49383434, "天結いキャッスルマイスター", 3, 10);
            NativeSaveIdentity withAlternates = canonical
                .WithCatalogTitleBytes(gbkTitleBytes)
                .WithCatalogTitleBytes(collidingGbkBytes);

            Assert.True(withAlternates.AcceptsGameId("天結いキャッスルマイスター"));
            Assert.True(withAlternates.AcceptsGameId("天结城堡大师"));
            Assert.True(withAlternates.AcceptsGameId("魔导巧壳"));
            Assert.False(withAlternates.AcceptsGameId("other-game"));
            Assert.Equal("天結いキャッスルマイスター", withAlternates.CreateMetadata(Timestamp, 0).GameId);

            // Simulate a PC save written by a Chinese-patched exe whose header +0x08 holds GBK bytes.
            byte[] payload = Enumerable.Repeat((byte)0x55, 64).ToArray();
            byte[] pcSave = NativeSaveContainerCodec.Encode(
                payload,
                new NativeSaveMetadata(NativeSaveMagic.S4SD, 0x49383434, "placeholder", Timestamp, 99, 3, 10),
                new NativeSaveEncodingOptions(0x22334455, 5));
            Array.Clear(pcSave, 8, 256);
            gbkTitleBytes.CopyTo(pcSave, 8);
            Directory.CreateDirectory(root);
            File.WriteAllBytes(Path.Combine(root, "SAVE02.DAT"), pcSave);

            var store = new DirectoryNativeDatStore(root, withAlternates);
            NativeSaveDocument loaded = store.LoadNumbered(2)!;
            Assert.Equal("天结城堡大师", loaded.Metadata.GameId);
            Assert.Equal(payload, loaded.Payload);

            // Saving writes back with the canonical Shift-JIS GameId.
            store.SaveNumbered(2, payload, Timestamp, 100);
            Assert.Equal("天結いキャッスルマイスター", store.QueryNumberedMetadata(2)!.GameId);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private sealed class ThrowingDatStore(Func<Exception> createFailure) : INativeDatStore
    {
        public NativeSaveIdentity Identity { get; } = new(
            NativeSaveMagic.S4SD, 0x4a343234, "throwing-test", 3, 10,
            new NativeSaveBankDimensions(16, 1, 16, 1, 1, 1));

        public NativeSaveDocument? LoadShared() => throw createFailure();
        public void SaveShared(ReadOnlySpan<byte> payload, NativeSystemTime timestamp, uint accumulatedPlaySeconds) => throw createFailure();
        public ReadTextDatabaseSnapshot? LoadReadText() => throw createFailure();
        public void SaveReadText(ReadTextDatabaseSnapshot snapshot) => throw createFailure();
        public NativeSaveMetadata? QueryNumberedMetadata(int slot) => throw createFailure();
        public NativeSaveDocument? LoadNumbered(int slot) => throw createFailure();
        public void SaveNumbered(int slot, ReadOnlySpan<byte> payload, NativeSystemTime timestamp, uint accumulatedPlaySeconds) => throw createFailure();
        public int DeleteNumberedPair(int slot) => throw createFailure();
        public int CopyNumberedPair(int sourceSlot, int destinationSlot) => throw createFailure();
        public byte[]? LoadNumberedThumbnail(int slot) => throw createFailure();
        public void SaveNumberedThumbnail(int slot, ReadOnlySpan<byte> data) => throw createFailure();
    }
}
