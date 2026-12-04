using System.Buffers.Binary;
using System.Text;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Persistence;
using Ome.Engine.Profiles;
using Ome.Engine.Sys4;
using Ome.Engine.Text;
using Ome.Engine.Vm;
using Xunit;

/// <summary>
/// Focused regression tests for verified P0/P1/P2 fixes across persistence, text/fonts, audio, movies, and
/// numbered-save atomicity.
/// </summary>
public class AudioTextPersistenceFixesTests
{
    private static readonly NativeSaveIdentity TestIdentity = new(
        NativeSaveMagic.S4SD,
        0x4a343234u,
        "姫狩りダンジョンマイスター",
        SaveVersion1: 3,
        SaveVersion2: 10,
        BankDimensions: new NativeSaveBankDimensions(16, 4, 8, 4, 4, 4));

    private static readonly NativeSystemTime SampleTime = new(2026, 12, 3, 4, 18, 30, 0, 0);

    private static string CreateTempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"ome-fix3-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private sealed class CountingReadTextDatStore : INativeDatStore
    {
        private readonly DirectoryNativeDatStore _inner;
        public int SaveSharedCount { get; private set; }
        public int SaveReadTextCount { get; private set; }

        public CountingReadTextDatStore(string root, NativeSaveIdentity identity)
            => _inner = new DirectoryNativeDatStore(root, identity);

        public NativeSaveIdentity Identity => _inner.Identity;
        public NativeSaveDocument? LoadShared() => _inner.LoadShared();
        public void SaveShared(ReadOnlySpan<byte> payload, NativeSystemTime timestamp, uint accumulatedPlaySeconds)
        {
            SaveSharedCount++;
            _inner.SaveShared(payload, timestamp, accumulatedPlaySeconds);
        }
        public ReadTextDatabaseSnapshot? LoadReadText() => _inner.LoadReadText();
        public void SaveReadText(ReadTextDatabaseSnapshot snapshot)
        {
            SaveReadTextCount++;
            _inner.SaveReadText(snapshot);
        }
        public NativeSaveMetadata? QueryNumberedMetadata(int slot) => _inner.QueryNumberedMetadata(slot);
        public NativeSaveDocument? LoadNumbered(int slot) => _inner.LoadNumbered(slot);
        public void SaveNumbered(int slot, ReadOnlySpan<byte> payload, NativeSystemTime timestamp, uint accumulatedPlaySeconds)
            => _inner.SaveNumbered(slot, payload, timestamp, accumulatedPlaySeconds);
        public NativeNumberedSaveFile? LoadNumberedFile(int slot) => _inner.LoadNumberedFile(slot);
        public void SaveNumberedFile(int slot, ReadOnlySpan<byte> payload, ReadOnlySpan<byte> historyTail,
            NativeSystemTime timestamp, uint accumulatedPlaySeconds)
            => _inner.SaveNumberedFile(slot, payload, historyTail, timestamp, accumulatedPlaySeconds);
        public int DeleteNumberedPair(int slot) => _inner.DeleteNumberedPair(slot);
        public int CopyNumberedPair(int sourceSlot, int destinationSlot) => _inner.CopyNumberedPair(sourceSlot, destinationSlot);
        public byte[]? LoadNumberedThumbnail(int slot) => _inner.LoadNumberedThumbnail(slot);
        public void SaveNumberedThumbnail(int slot, ReadOnlySpan<byte> data) => _inner.SaveNumberedThumbnail(slot, data);
    }

    private sealed class SquareRubyRasterizer : IGlyphMaskRasterizer
    {
        public List<GlyphRasterRequest> Requests { get; } = new();

        public GlyphMask Rasterize(GlyphRasterRequest request)
        {
            Requests.Add(request);
            int width = CharacterCells.HalfCells(request) == 1 ? request.PixelHeight / 2 : request.PixelHeight;
            return new GlyphMask(
                width: 1, height: 1, stride: 1,
                originX: 0, originY: 1,
                cellAdvanceX: width, cellAdvanceY: 0,
                cellWidth: width, cellHeight: request.PixelHeight,
                coverage: [16]);
        }
    }

    private sealed class ThrowingSurfaceListener : ISurfaceListener
    {
        public void SurfaceReleasing(int slot) => throw new IOException($"Simulated graphics failure on slot {slot}.");
        public void SurfaceRangeReleasing(int firstSlot, int count) => throw new IOException($"Simulated graphics failure on slots {firstSlot}..{firstSlot + count - 1}.");
        public void SurfaceReleased(int slot) => throw new IOException($"Simulated graphics failure on slot {slot}.");
        public void SurfaceRangeReleased(int firstSlot, int count) => throw new IOException($"Simulated graphics failure on slots {firstSlot}..{firstSlot + count - 1}.");
        public void SurfaceReplaced(int slot) => throw new IOException($"Simulated graphics failure on slot {slot}.");
        public void SurfaceMovieDeleted(int slot) { }
    }

    // ---- 1. RT.BAK fallback & crash-safe rotation ----

    [Fact]
    public void DirectoryNativeDatStoreFallsBackToRtBakWhenRtDatIsMissingOrCorrupted()
    {
        string dir = CreateTempDir();
        try
        {
            var store = new DirectoryNativeDatStore(dir, TestIdentity);
            var first = new ReadTextDatabaseSnapshot([new ReadTextScriptRecord(0x00010001u, [1u, 0u])]);
            var second = new ReadTextDatabaseSnapshot([new ReadTextScriptRecord(0x00010001u, [1u, 1u])]);

            // First save creates RT.DAT only (no RT.BAK yet).
            store.SaveReadText(first);
            Assert.True(File.Exists(Path.Combine(dir, DirectoryNativeDatStore.ReadTextFileName)));
            Assert.False(File.Exists(Path.Combine(dir, DirectoryNativeDatStore.ReadTextBackupFileName)));

            // Second save copies first -> RT.BAK before atomically replacing RT.DAT with second.
            store.SaveReadText(second);
            Assert.True(File.Exists(Path.Combine(dir, DirectoryNativeDatStore.ReadTextBackupFileName)));
            Assert.Equal([1u, 1u], store.LoadReadText()!.Records[0x00010001u]);

            // Corrupt RT.DAT -> falls back to RT.BAK (first snapshot).
            File.WriteAllBytes(Path.Combine(dir, DirectoryNativeDatStore.ReadTextFileName), [0xde, 0xad, 0xbe, 0xef]);
            ReadTextDatabaseSnapshot? fromCorrupt = store.LoadReadText();
            Assert.NotNull(fromCorrupt);
            Assert.Equal([1u, 0u], fromCorrupt!.Records[0x00010001u]);

            // Delete RT.DAT -> falls back to RT.BAK.
            File.Delete(Path.Combine(dir, DirectoryNativeDatStore.ReadTextFileName));
            ReadTextDatabaseSnapshot? fromMissing = store.LoadReadText();
            Assert.NotNull(fromMissing);
            Assert.Equal([1u, 0u], fromMissing!.Records[0x00010001u]);

            // Corrupt both RT.DAT and RT.BAK -> throws InvalidDataException wrapping AggregateException.
            File.WriteAllBytes(Path.Combine(dir, DirectoryNativeDatStore.ReadTextFileName), [1, 2, 3]);
            File.WriteAllBytes(Path.Combine(dir, DirectoryNativeDatStore.ReadTextBackupFileName), [4, 5, 6]);
            var error = Assert.Throws<InvalidDataException>(() => store.LoadReadText());
            Assert.IsType<AggregateException>(error.InnerException);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void DirectoryNativeDatStoreSaveSharedRotatesBackupWithoutLosingPreviousData()
    {
        string dir = CreateTempDir();
        try
        {
            var store = new DirectoryNativeDatStore(dir, TestIdentity);
            byte[] payload1 = [1, 2, 3, 4, 5, 6, 7, 8];
            byte[] payload2 = [9, 10, 11, 12, 13, 14, 15, 16];

            store.SaveShared(payload1, SampleTime, 10);
            Assert.False(File.Exists(Path.Combine(dir, DirectoryNativeDatStore.SharedBackupFileName)));

            store.SaveShared(payload2, SampleTime, 20);
            Assert.True(File.Exists(Path.Combine(dir, DirectoryNativeDatStore.SharedBackupFileName)));
            Assert.Equal(payload2, store.LoadShared()!.Payload);

            // Corrupt SAVE.DAT -> SAVE.BAK holds payload1 intact.
            File.WriteAllBytes(Path.Combine(dir, DirectoryNativeDatStore.SharedFileName), [0xff, 0xfe]);
            Assert.Equal(payload1, store.LoadShared()!.Payload);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ---- 2. Embedded NUL truncation in numbered saves & text history ----

    [Fact]
    public void NativeNumberedSaveCodecTruncatesEmbeddedNulWithoutShiftingFollowingStrings()
    {
        var frame = new NativeSavedScriptFrame(-1, 1u, [], 0, -1);
        var state = NativeNumberedSaveCodec.Empty([frame]) with
        {
            StringGlobals = ["alpha\0injected", "beta", "gamma\0tail", "delta"],
        };

        byte[] encoded = NativeNumberedSaveCodec.Encode(state, saveVersion1: 3);
        NativeNumberedSaveState decoded = NativeNumberedSaveCodec.Decode(encoded, saveVersion1: 3);

        Assert.Equal(["alpha", "beta", "gamma", "delta"], decoded.StringGlobals);
    }

    [Fact]
    public void NativeTextHistoryCodecTruncatesEmbeddedNulWithoutShiftingFollowingRecords()
    {
        var history = new AdvTextHistory();
        var layout = new AdvTextLayoutSnapshot(1, 0, 0, 640, 160, 0, 0, 0, 0);
        history.RestorePersistenceSnapshot(
            [new AdvTextHistoryEntry(1, 0)],
            [
                new AdvTextHistoryRecord(AdvTextHistoryRecordKind.Text, AdvTextHistoryRecordFlags.GroupStart,
                    layout, AdvTextStyle.Default, "first\0hidden", 0, 0, -1),
                new AdvTextHistoryRecord(AdvTextHistoryRecordKind.Text, AdvTextHistoryRecordFlags.None,
                    layout, AdvTextStyle.Default, "second", 0, 0, -1),
                new AdvTextHistoryRecord(AdvTextHistoryRecordKind.Text, AdvTextHistoryRecordFlags.None,
                    layout, AdvTextStyle.Default, "third\0extra", 0, 0, -1),
            ]);

        byte[] encoded = NativeTextHistoryCodec.Encode(history);
        NativeTextHistoryCodec.Decoded decoded = NativeTextHistoryCodec.Decode(encoded);

        Assert.Equal(["first", "second", "third"], decoded.Records.Select(r => r.Text));
    }

    // ---- 3. SharedProfile incremental unlock cache & dirty ReadText skip ----

    [Fact]
    public void SharedProfileIncrementalUnlockCacheMatchesUncachedOutputAndOnlyComputesNewIds()
    {
        var incremental = new SharedProfile();
        incremental.ConfigureCatalogUnlockSlots(128, [new KeyValuePair<int, int>(1, 64)]);
        incremental.MarkCatalogResourceOpened(3);
        incremental.MarkCatalogResourceOpened(17);
        incremental.MarkCatalogResourceOpened((1u << 24) | 5u);

        SharedProfilePayload snap1 = incremental.Snapshot();
        int computesAfterFirst = incremental.UnlockCipherComputeCount;
        Assert.Equal(3, computesAfterFirst);

        // Unlock one new base index and one append index reusing an already-cached index (17).
        incremental.MarkCatalogResourceOpened(42);
        incremental.MarkCatalogResourceOpened((1u << 24) | 17u);
        SharedProfilePayload snap2 = incremental.Snapshot();

        // Only index 42 was new; indices 3, 17, 5 were served from the incremental cache.
        Assert.Equal(computesAfterFirst + 1, incremental.UnlockCipherComputeCount);

        // Compare bit-for-bit against a fresh uncached profile with the exact same unlocks.
        var reference = new SharedProfile();
        reference.ConfigureCatalogUnlockSlots(128, [new KeyValuePair<int, int>(1, 64)]);
        reference.MarkCatalogResourceOpened(3);
        reference.MarkCatalogResourceOpened(17);
        reference.MarkCatalogResourceOpened(42);
        reference.MarkCatalogResourceOpened((1u << 24) | 5u);
        reference.MarkCatalogResourceOpened((1u << 24) | 17u);
        SharedProfilePayload refSnap = reference.Snapshot();

        Assert.Equal(refSnap.CatalogCompatibilityValues, snap2.CatalogCompatibilityValues);
        Assert.Equal(refSnap.ExtendedSelectorCounts, snap2.ExtendedSelectorCounts);
        Assert.Equal(refSnap.ExtendedValues, snap2.ExtendedValues);

        // Reloading the saved snapshot should populate the cache from canonical ciphers with zero recomputes.
        var reloaded = new SharedProfile();
        reloaded.Replace(snap2);
        reloaded.MarkCatalogResourceOpened(99);
        SharedProfilePayload reloadedSnap = reloaded.Snapshot();
        Assert.Equal(1, reloaded.UnlockCipherComputeCount);
        Assert.True(reloaded.IsCatalogResourceUnlocked(3));
        Assert.True(reloaded.IsCatalogResourceUnlocked(99));
        Assert.Equal(snap2.CatalogCompatibilityValues[3 + 2], reloadedSnap.CatalogCompatibilityValues[3 + 2]);
    }

    [Fact]
    public void SharedProfileSkipsRewritingRtDatWhenReadTextIsUnchanged()
    {
        string dir = CreateTempDir();
        try
        {
            var store = new CountingReadTextDatStore(dir, TestIdentity);
            var profile = new SharedProfile();

            // First save writes both SAVE.DAT and RT.DAT (ensuring RT.DAT exists on fresh profile).
            profile.Save(store, SampleTime, 10);
            Assert.Equal(1, store.SaveSharedCount);
            Assert.Equal(1, store.SaveReadTextCount);

            // Second save with only integer cell change skips rewriting RT.DAT.
            profile.StoreInteger(1, 42);
            profile.Save(store, SampleTime, 20);
            Assert.Equal(2, store.SaveSharedCount);
            Assert.Equal(1, store.SaveReadTextCount);

            // Committing a new read message marks RT.DAT dirty and writes it.
            profile.ReadText.QueueMessage(0x100u, 0, 4);
            profile.ReadText.CommitPending();
            profile.Save(store, SampleTime, 30);
            Assert.Equal(3, store.SaveSharedCount);
            Assert.Equal(2, store.SaveReadTextCount);

            // Re-reading the exact same already-read message does NOT mark RT.DAT dirty.
            profile.ReadText.QueueMessage(0x100u, 0, 4);
            profile.ReadText.CommitPending();
            profile.Save(store, SampleTime, 40);
            Assert.Equal(4, store.SaveSharedCount);
            Assert.Equal(2, store.SaveReadTextCount);

            // Loading from disk starts clean -> saving without new read messages skips RT.DAT.
            var loaded = new SharedProfile();
            Assert.True(loaded.Load(store));
            loaded.Save(store, SampleTime, 50);
            Assert.Equal(5, store.SaveSharedCount);
            Assert.Equal(2, store.SaveReadTextCount);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ---- 4. Sys4RegIniStore batching on shutdown ----

    [Fact]
    public void FlushMessageSettingsOnShutdownWritesSys4RegIniOnce()
    {
        string dir = CreateTempDir();
        try
        {
            string iniPath = Path.Combine(dir, Sys4RegIniStore.FileName);
            var store = new Sys4RegIniStore(iniPath, defaultMusicRouteValue: 0);
            var skip = SkipAndAuto.WithSystemClock();
            var graphics = Graphics.Headless();
            var text = TextManager.Headless(graphics, skip);
            var profile = new SharedProfile { ReadMessageSkipEnabled = true };
            var saves = new SavesAndSettings(profile, settings: store);

            text.SetMessageGlyphDelayMilliseconds(15);
            text.SetMessageWindowAlphaSetting(6);
            skip.SetAutoMessageTime(0, 750);
            skip.SetAutoMessageTime(1, 1500);

            string? error = saves.FlushMessageSettingsOnShutdown(text, skip);
            Assert.Null(error);
            Assert.Equal(1, store.WriteCount);

            // Reload fresh store from disk to verify all batched keys persisted accurately.
            var verify = new Sys4RegIniStore(iniPath, defaultMusicRouteValue: 0);
            Assert.Equal(15, verify.LoadMessageInt(Sys4RegIniStore.MessageSpeedKey, -1));
            Assert.Equal(6, verify.LoadMessageInt(Sys4RegIniStore.MesWinAlphaKey, -1));
            Assert.Equal(750, verify.LoadMessageInt(Sys4RegIniStore.AutoMessageTime0Key, -1));
            Assert.Equal(1500, verify.LoadMessageInt(Sys4RegIniStore.AutoMessageTime1Key, -1));
            Assert.True(verify.LoadReadTextSkip());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ---- 5. RubyTextLayout single-row fast-path, UTF-8 rune split & HalfCells gap ----

    [Fact]
    public void RubyTextLayoutSingleRowPreservesUnmappedUnicodeAndMultiRowSplitsOnRuneBoundaries()
    {
        // Simplified Chinese / unmapped CP932 characters must NOT degrade into '?' on a single row.
        string simplifiedRuby = "结界守护";
        IReadOnlyList<string> single = RubyTextLayout.SplitAcrossRows(
            "天结城堡",
            [new AdvTextRow(0, 4, 0, 0, 96, 24, false)],
            simplifiedRuby);
        Assert.Equal([simplifiedRuby], single);

        // Wrapped multi-row split over 5 multi-byte CJK runes: must split cleanly on Rune boundaries (zero U+FFFD).
        IReadOnlyList<string> wrapped = RubyTextLayout.SplitAcrossRows(
            "天结城堡",
            [new AdvTextRow(0, 3, 0, 0, 72, 24, true), new AdvTextRow(3, 1, 0, 30, 24, 54, false)],
            "一二三四五");
        Assert.Equal(["一二三", "四五"], wrapped);
        Assert.DoesNotContain('\uFFFD', wrapped[0]);
        Assert.DoesNotContain('\uFFFD', wrapped[1]);
    }

    [Fact]
    public void RubyTextLayoutSingleRowGapUsesHalfCellsNotUtf8ByteLength()
    {
        var rasterizer = new SquareRubyRasterizer();
        var style = AdvTextStyle.Default with { PrimaryFontSize = 24, RubyFontSize = 8, RenderMode = 3, EffectOffsetY = 1 };

        // 4 fullwidth simplified Chinese chars (12 UTF-8 bytes, 8 half-cells = 32 px) over a 48 px base:
        // (48 - 32) / (8 / 2 + 1) = 16 / 5 = 3 px gap (same as 4 Japanese hiragana, NOT 16 / (12/2+1) = 2 px).
        IReadOnlyList<AdvRetainedGlyphRecord> records = RubyTextLayout.Draw(
            new RgbaImage(200, 80, new byte[200 * 80 * 4]),
            rasterizer, 10, 40, 48, "结界守护", style,
            GlyphRasterPolicy.PortableUnicode, true, RubyLayoutRules.FixedOffsets);

        Assert.Equal(new[] { 13, 24, 35, 46 }, records.Select(r => r.Left));
    }

    // ---- 6. Cp932Text.ValidateFullwidthName under UTF-8 ----

    [Fact]
    public void ValidateFullwidthNameCountsFullwidthCharactersRatherThanThreeByteUtf8Length()
    {
        // 8 fullwidth CJK characters = 24 UTF-8 bytes, 16 CP932-equivalent bytes -> valid under NativeNameByteLimit (16).
        Assert.Equal(FullwidthTextValidationError.None,
            Cp932Text.ValidateFullwidthName("あいうえおかきく", Encoding.UTF8));
        Assert.Equal(FullwidthTextValidationError.None,
            Cp932Text.ValidateFullwidthName("天结城堡大师传说", Encoding.UTF8));

        // 9 fullwidth characters -> TooLong.
        Assert.Equal(FullwidthTextValidationError.TooLong,
            Cp932Text.ValidateFullwidthName("あいうえおかきくけ", Encoding.UTF8));

        // ASCII or half-width katakana -> NonDoubleByteCharacter.
        Assert.Equal(FullwidthTextValidationError.NonDoubleByteCharacter,
            Cp932Text.ValidateFullwidthName("あA", Encoding.UTF8));
        Assert.Equal(FullwidthTextValidationError.NonDoubleByteCharacter,
            Cp932Text.ValidateFullwidthName("ｱｲ", Encoding.UTF8));

        // Embedded NUL truncates before validation.
        Assert.Equal(FullwidthTextValidationError.None,
            Cp932Text.ValidateFullwidthName("天结\0ASCII-TOO-LONG-STRING", Encoding.UTF8));
    }

    // ---- 7. OpenTypeFace streaming CFF & OpenTypeFontFamilySource resilience ----

    [Fact]
    public void OpenTypeFaceStreamingCffHasInkWorksOnLargePaddedCffAndCollectionFiles()
    {
        byte[] endchar = [14];
        byte[] line = [149, 149, 21, 189, 139, 5, 14];
        byte[] cffSmall = TestFont.Cff(endchar, line);
        // Append 512 KiB of trailing padding inside the CFF table to simulate a large multi-megabyte CFF table.
        byte[] cffPadded = new byte[cffSmall.Length + 512 * 1024];
        cffSmall.CopyTo(cffPadded, 0);

        var font1 = new TestFont { CffTable = cffPadded }.Name(1, "CffOne").Map(('A', 1));
        var font2 = new TestFont { CffTable = cffPadded }.Name(1, "CffTwo").Map(('A', 1));

        string path = Path.Combine(Path.GetTempPath(), $"ome-cff-{Guid.NewGuid():N}.ttc");
        File.WriteAllBytes(path, TestFont.Collection(font1, font2));
        try
        {
            IReadOnlyList<OpenTypeFace> faces = OpenTypeFace.ReadFile(path);
            Assert.Equal(2, faces.Count);
            Assert.All(faces, face =>
            {
                Assert.True(face.HasCffOutlines);
                Assert.False(face.HasInk(0, 15));
                Assert.True(face.HasInk(1, 15));
                Assert.False(face.HasInk(2, 15));
            });
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void OpenTypeFontFamilySourceHasGlyphReturnsFalseWhenBackingFontFileDisappears()
    {
        var font = new TestFont().Name(1, "TempFont").Map(('あ', 1));
        font.AddGlyph(TestGlyph.Box(0, 0, 100, 100));
        string path = Path.Combine(Path.GetTempPath(), $"ome-gone-{Guid.NewGuid():N}.ttf");
        File.WriteAllBytes(path, font.Build());

        InstalledFontIndex index = InstalledFontIndex.Scan([path]);
        File.Delete(path);

        var source = new OpenTypeFontFamilySource(index);
        // Lazy cmap/glyf read throws FileNotFoundException (IOException); HasGlyph must return false rather than crashing.
        Assert.False(source.HasGlyph("TempFont", 0x82a0));
    }

    // ---- 8. Audio.SoundEffects missing-clip unload & Audio.Voice seamless background loop ----

    [Fact]
    public void LoadingMissingSoundEffectUnloadsPreviouslyPlayingChannel()
    {
        var rig = new AudioRig(assets: new TestAudioAssets(99));
        rig.Audio.LoadSoundEffect(40, 2);
        rig.Audio.StartSoundEffect(2, startMode: 1);
        Assert.True(rig.Audio.IsChannelPlaying(2));
        Assert.True(rig.Device.IsLoaded(2));

        rig.Device.Commands.Clear();
        rig.Audio.LoadSoundEffect(99, 2);

        Assert.False(rig.Audio.IsChannelPlaying(2));
        Assert.False(rig.Device.IsLoaded(2));
        Assert.Contains("unload 2", rig.Device.Commands);
    }

    [Fact]
    public void ZeroDelayBackgroundVoiceLoopsSeamlesslyWhileDelayedBackgroundVoicePlaysOnce()
    {
        AudioRules rules = EngineBuilds.Age445D.Rules.Audio;
        var rig = new AudioRig(rules: rules);

        // DelayMs == 0 background voice (variant 3) loops on the audio device.
        rig.Audio.ScheduleVoicePlayback(20, playbackVariant: 3, delayMs: 0, voice: 2);
        rig.Advance(0);
        Assert.Contains("play 14 voice:20 loop 0.0dB", rig.Device.Commands);

        // DelayMs > 0 background voice plays once so CycleBackgroundVoice waits DelayMs between repeats.
        rig.Device.Commands.Clear();
        rig.Audio.StopVoice(2);
        rig.Audio.ScheduleVoicePlayback(21, playbackVariant: 3, delayMs: 300, voice: 2);
        rig.Advance(0);
        rig.Advance(300);
        Assert.Contains("play 14 voice:21 once 0.0dB", rig.Device.Commands);
    }

    // ---- 9. Movie watchdog scaling, >5 min cap, and pause exclusion ----

    [Fact]
    public void MovieWatchdogAllowsOverFiveMinutesScalesWithRateAndIgnoresPausedTime()
    {
        // Known 10-minute duration (600_000 ms) must not be clamped to 300_000 ms.
        Assert.Equal(602_000L, MovieRuntime.ComputeWatchdogMs(600_000, 0, 1.0));
        // Half-speed playback doubles duration portion of watchdog.
        Assert.Equal(22_000L, MovieRuntime.ComputeWatchdogMs(10_000, 0, 0.5));
        // Double-speed playback halves duration portion of watchdog.
        Assert.Equal(7_000L, MovieRuntime.ComputeWatchdogMs(10_000, 0, 2.0));

        // Live Movies pause test: 10s movie (12_000 ms watchdog) paused for 60s must NOT expire.
        var rig = new MovieRig(_ => new FakeMovieDecoder { StopTimeMs = 10_000 });
        Assert.Equal(10_000L, rig.Movies.PlayToSurface("TEST.BIN", resourceId: 1, surfaceSlot: 0, movieFlags: 0, startDelayMs: 0));
        rig.ServiceFrame();
        rig.Advance(5_000);
        Assert.True(rig.Movies.IsSurfaceActive(0));

        rig.Movies.SetPaused(true);
        rig.Advance(60_000);
        Assert.True(rig.Movies.IsSurfaceActive(0));
        Assert.DoesNotContain(rig.Log, line => line.Contains("watchdog", StringComparison.Ordinal));

        rig.Movies.SetPaused(false);
        // Slow to 0.5x -> watchdog expands to 22_000 ms; 10_000 ms more (15_000 ms active total) stays alive.
        rig.Movies.SetPlaybackRate(0, 0.5);
        rig.ServiceFrame();
        rig.Advance(10_000);
        Assert.True(rig.Movies.IsSurfaceActive(0));

        // Advancing past 22_000 ms active elapsed trips the scaled watchdog.
        rig.Advance(7_000);
        Assert.False(rig.Movies.IsSurfaceActive(0));
        Assert.Contains(rig.Log, line => line.Contains("forcing completion after 22000 ms", StringComparison.Ordinal));
    }

    // ---- 10. UTF-8 save header validation ----

    [Fact]
    public void SaveContainerAndReadTextCodecsAcceptUtf8CatalogTitleBytes()
    {
        // Test both a 4-char UTF-8 CJK title whose bytes also parse as valid Shift-JIS ("天结城堡")
        // and a 6-char UTF-8 title whose bytes fail Shift-JIS ("天结城堡大师").
        foreach (string utf8Title in new[] { "天结城堡", "天结城堡大师" })
        {
            byte[] rawTitleBytes = Encoding.UTF8.GetBytes(utf8Title);
            NativeSaveIdentity identity = TestIdentity.WithCatalogTitleBytes(rawTitleBytes);

            // Build a valid S4SD container and patch its header game id bytes to raw UTF-8.
            byte[] container = NativeSaveContainerCodec.Encode([1, 2, 3, 4], TestIdentity.CreateMetadata(SampleTime, 5));
            Array.Clear(container, 8, NativeSaveContainerCodec.GameIdAreaSize);
            rawTitleBytes.CopyTo(container, 8);

            NativeSaveDocument decoded = NativeSaveContainerCodec.Decode(container);
            identity.Validate(decoded.Metadata);
            if (utf8Title == "天结城堡大师")
                Assert.Equal(utf8Title, decoded.Metadata.GameId);

            // Build a valid RT.DAT and patch its header game id bytes to raw UTF-8.
            byte[] rt = ReadTextDatabaseCodec.Encode(
                new ReadTextDatabaseSnapshot([new ReadTextScriptRecord(1u, [1u])]), TestIdentity);
            Array.Clear(rt, 8, 0x100);
            rawTitleBytes.CopyTo(rt, 8);

            ReadTextDatabaseSnapshot rtDecoded = ReadTextDatabaseCodec.Decode(rt, identity);
            Assert.Equal([1u], rtDecoded.Records[1u]);
        }
    }

    // ---- 11. RetainedAdvTextLayoutPresentation O(1) RowOffset & AgeGlyphMaskCompositor fast blend ----

    [Fact]
    public void RetainedPresentationCachedRowOffsetMatchesFullScanAcrossRowsAndRuby()
    {
        var presentation = new RetainedAdvTextLayoutPresentation(
            new AdvTextLayoutPresentationBinding(1, 21, 55000, 500, -1, 0, 0));
        AdvRetainedGlyphRecord Cell(int left, int right) => new(0, left, 0, right, 24);

        presentation.AppendRun(
            [Cell(20, 44), Cell(44, 68), Cell(5, 13), Cell(10, 34), Cell(34, 90)],
            [false, false, true, false, false],
            0, 0, chainEveryRubyRecord: true,
            rows: [1, 1, 1, 2, 2]);

        int ReferenceRowOffset(AdvTextRowAlignment align, int row, int? pendingLeft = null)
        {
            int left = align.StartLeft, right = align.StartRight;
            foreach (AdvRetainedGlyphPlacement g in presentation.Glyphs)
            {
                if (g.Record.PublicationChainFlag != 0 || g.Row != row) continue;
                left = Math.Min(left, g.Record.Left);
                right = Math.Max(right, g.Record.Right);
            }
            if (pendingLeft is int pending)
            {
                left = Math.Min(left, pending);
                right = Math.Max(right, 0);
            }
            return align.Offset(left, right);
        }

        var alignment = new AdvTextRowAlignment(Mode: 1, X: 200, StartLeft: int.MaxValue, StartRight: int.MinValue);
        // Row 1 non-ruby extent is [20, 68] (ruby [5, 13] ignored).
        Assert.Equal(alignment.Offset(20, 68), presentation.RowOffset(alignment, row: 1));
        Assert.Equal(ReferenceRowOffset(alignment, row: 1), presentation.RowOffset(alignment, row: 1));
        // Row 2 non-ruby extent is [10, 90].
        Assert.Equal(alignment.Offset(10, 90), presentation.RowOffset(alignment, row: 2));
        Assert.Equal(ReferenceRowOffset(alignment, row: 2), presentation.RowOffset(alignment, row: 2));
        // Pending left extends left bound downward.
        Assert.Equal(ReferenceRowOffset(alignment, row: 1, pendingLeft: 4),
            presentation.RowOffset(alignment, row: 1, pendingLeft: 4));
        // Default StartLeft=0/StartRight=0 matches full scan across all rows including unpopulated row 3.
        var defaultAlign = new AdvTextRowAlignment(Mode: 1, X: 200);
        Assert.Equal(ReferenceRowOffset(defaultAlign, row: 1), presentation.RowOffset(defaultAlign, row: 1));
        Assert.Equal(ReferenceRowOffset(defaultAlign, row: 2), presentation.RowOffset(defaultAlign, row: 2));
        Assert.Equal(ReferenceRowOffset(defaultAlign, row: 3), presentation.RowOffset(defaultAlign, row: 3));
    }

    [Fact]
    public void AgeGlyphMaskCompositorFastBlendMatchesExactDivisionBy255AndMode3Monochrome()
    {
        // Verify exact equivalence of (v + 1 + (v >> 8)) >> 8 vs v / 255 through DrawMask across coverage levels.
        for (int dstVal = 0; dstVal <= 255; dstVal += 17)
        {
            for (int srcVal = 0; srcVal <= 255; srcVal += 17)
            {
                for (int level = 1; level <= 16; level++)
                {
                    int alpha = level * 255 / 17;
                    var img = new RgbaImage(1, 1, [(byte)dstVal, (byte)dstVal, (byte)dstVal, 128]);
                    var mask = new GlyphMask(1, 1, 1, 0, 0, 1, 0, 1, 1, [(byte)level], ascent: 0);
                    long rgb = ((long)srcVal << 16) | ((long)srcVal << 8) | (long)srcVal;
                    AgeGlyphMaskCompositor.DrawMask(img, mask, 0, 0, rgb, coverageAlpha: GlyphCoverageAlpha.Seventeenths);

                    byte expectedChannel = alpha == 255
                        ? (byte)srcVal
                        : (byte)((dstVal * (255 - alpha) + srcVal * alpha) / 255);
                    Assert.Equal(expectedChannel, img.Pixels[0]);
                    Assert.Equal((byte)Math.Max(128, alpha), img.Pixels[3]);
                }
            }
        }

        // Verify Mode 3 monochrome rendering produces identical pixels to drawing every raw Mode 3 offset.
        var monoMask = new GlyphMask(3, 3, 3, 0, 2, 3, 0, 3, 3,
            [0, 16, 0, 16, 16, 16, 0, 16, 0], ascent: 2, monochrome: true);
        var style = AdvTextStyle.Default with { RenderMode = 3, EffectOffsetX = 1, EffectOffsetY = 1, TextColor = 0xffffff, EffectColor = 0x102030 };
        var fastImg = new RgbaImage(10, 10, new byte[10 * 10 * 4]);
        var refImg = new RgbaImage(10, 10, new byte[10 * 10 * 4]);

        AgeGlyphMaskCompositor.DrawGlyph(fastImg, monoMask, 3, 3, 2, style);
        foreach ((int ox, int oy) in AgeGlyphMaskCompositor.GetMode3OutlineOffsets(1, 1))
            AgeGlyphMaskCompositor.DrawMask(refImg, monoMask, 3 + ox, 5 + oy, style.EffectColor);
        AgeGlyphMaskCompositor.DrawMask(refImg, monoMask, 3, 5, style.TextColor);

        Assert.Equal(refImg.Pixels, fastImg.Pixels);
    }

    // ---- 12. LoadNumbered validate-before-commit ----

    [Fact]
    public void LoadNumberedLeavesMemoryAndAudioUntouchedWhenGraphicsReadSaveRecordsFails()
    {
        string dir = CreateTempDir();
        try
        {
            var store = new DirectoryNativeDatStore(dir, TestIdentity);
            var skip = SkipAndAuto.WithSystemClock();
            var audioRig = new AudioRig();
            var memory = new ScriptMemory();
            var graphics = Graphics.Headless();
            var text = TextManager.Headless(graphics, skip);
            var saves = new SavesAndSettings(store: store);
            var frame = new NativeSavedScriptFrame(-1, 1u, [], 0, -1);

            // Prepare and write slot 0 with different globals & audio.
            memory.SetInteger(1, 999);
            memory.SetString(1, "saved-name");
            audioRig.Audio.PlayBgm(7);
            var records = new NumberedSaveRecords(
                memory, audioRig.Audio, graphics, text, () => [frame], releaseSurfacesOnLoad: true);
            Assert.Equal(0, saves.SaveNumbered(0, records));

            // Mutate live state to distinct values before attempting a failing load.
            memory.SetInteger(1, 123);
            memory.SetString(1, "live-name");
            audioRig.Audio.PlayBgm(5);
            graphics.CreateSurface(0, 16, 16);
            graphics.Listen(new ThrowingSurfaceListener());

            NumberedLoad outcome = saves.LoadNumbered(0, restoreHistory: false, records);
            Assert.Equal(NumberedLoad.Failed, outcome);
            Assert.Equal(123, memory.Integer(1));
            Assert.Equal("live-name", memory.String(1));
            Assert.Equal(5, audioRig.Audio.CurrentBgmTrack);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
