using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Persistence;

namespace Ome.Engine.Natives;

/// <summary>
/// What a numbered save holds besides the save native's own records: the natives that write and read theirs (script
/// memory's banks, audio's track and sound-effect channels, graphics' surfaces and objects, text's history tail and the
/// source glyph objects of presented text, the scripting native's mod state beside the save), and the interpreter's
/// saved frames, which are not a native. The interpreter builds it once and hands it to each save and load, so the save
/// native needs none of them to be built first.
/// </summary>
/// <param name="captureFrames">The interpreter's saved frames, up to op 0x1ad's boundary; throws
/// <see cref="InvalidDataException"/> when no frame can be saved.</param>
/// <param name="releaseSurfacesOnLoad">(CreateObject &amp; 2) &amp;&amp; (AutoFreeTex &amp; 2): a load releases every
/// surface before it restores the saved ones (docs/engine-re.md, "AutoFreeTex").</param>
/// <param name="scripting">The scripting native, or null for a VM given none: its saves carry no mod state.</param>
/// <param name="clearPolygonsOnLoad">CreateObject &amp; 2: a load clears the polygon objects (docs/engine-re.md, "Kamidori
/// against Arterial, triaged", Saves) and AGE 4.60B's Live2D models and slots ("珊海王の円環 against
/// 天結いキャッスルマイスター, triaged").</param>
public sealed class NumberedSaveRecords(
    ScriptMemory memory, Audio audio, Graphics graphics, TextManager text,
    Func<NativeSavedScriptFrame[]> captureFrames, bool releaseSurfacesOnLoad, Scripting? scripting = null,
    bool clearPolygonsOnLoad = false)
{
    public bool ClearPolygonsOnLoad { get; } = clearPolygonsOnLoad;
    public ScriptMemory Memory { get; } = memory;
    public Audio Audio { get; } = audio;
    public Graphics Graphics { get; } = graphics;
    public TextManager Text { get; } = text;
    public Scripting? Scripting { get; } = scripting;
    public bool ReleaseSurfacesOnLoad { get; } = releaseSurfacesOnLoad;
    public NativeSavedScriptFrame[] CaptureFrames() => captureFrames();
}

/// <summary>How a numbered load ended.</summary>
public enum NumberedLoad
{
    /// <summary>No save store, or no save in the slot: nothing changed.</summary>
    Missing,

    /// <summary>The save could not be read or applied; a pending full load is abandoned.</summary>
    Failed,

    /// <summary>The save's records are live.</summary>
    Loaded,
}

public sealed partial class SavesAndSettings
{
    // A full load's state until the interpreter has restored its frames (ops 0x1a1, 0xae).
    private NativeNumberedSaveState? _loaded;
    // The last load's records, carried into the next save for what the port does not model.
    private NativeNumberedSaveState? _retained;

    /// <summary>A full load's saved frames, root first, until <see cref="EndRestore"/>; null when no full load is
    /// being restored.</summary>
    public IReadOnlyList<NativeSavedScriptFrame>? RestoringFrames => _loaded?.Frames;

    /// <summary>True when the attached save store belongs to 封緘のグラセスタ (<c>fukan</c>).</summary>
    public bool IsFukan => string.Equals(_store?.Identity.GameId, FukanModifierSync.SaveGameId, StringComparison.Ordinal);

    /// <summary>The interpreter has restored every saved frame, or abandoned the restore.</summary>
    public void EndRestore() => _loaded = null;

    /// <summary>Op 0x19e: write save <paramref name="slot"/> and then the shared profile. 0 when both were written,
    /// 1 when there is no save store or a write failed. The mods' state is serialized with the other records, before
    /// the store is called, and a mod's bad state never fails the save (Lua scripting spec §11).</summary>
    public int SaveNumbered(int slot, NumberedSaveRecords records)
    {
        if (_store == null) return 1;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                // The time and play time first: the mod state records them, so a load can tell a state file that does not
                // belong to its save.
                NativeSystemTime timestamp = NativeSystemTime.FromLocalDateTime(DateTime.Now);
                uint playSeconds = AccumulatedPlaySeconds;
                NativeNumberedSaveState state = CaptureNumbered(_store, records);
                byte[] payload = NativeNumberedSaveCodec.Encode(state, _store.Identity.SaveVersion1);
                byte[] history = records.Text.WriteHistoryTail();
                if (records.Scripting is { } scripting)
                    _store.SaveNumberedFile(slot, payload, history, timestamp, playSeconds,
                        new Dictionary<string, string?>
                        {
                            [Scripting.StateFileSuffix] = scripting.WriteSaveRecord(slot, timestamp, playSeconds),
                        });
                else _store.SaveNumberedFile(slot, payload, history, timestamp, playSeconds);
                _profile.Save(_store, timestamp, playSeconds);
                _pendingPostSaveProfileFlush = true;
                _lastSharedProfileFlushMs = PlayClockMilliseconds();
                return 0;
            }
            catch (OutOfMemoryException) when (attempt == 0)
            {
                records.Graphics.RecoverMemoryPressure();
            }
            catch (Exception error) when (IsRecoverablePersistenceError(error))
            {
                LogPersistenceError($"SaveNumbered(slot={slot})", error);
                return 1;
            }
        }
        return 1;
    }

    /// <summary>Ops 0x19f (data only) and 0x1a1 (<paramref name="restoreHistory"/>: a full load, whose frames the
    /// interpreter then restores from <see cref="RestoringFrames"/>). The whole save is decoded before anything
    /// changes, so a damaged graphics record or history tail fails the load with the live globals, audio and history
    /// untouched.</summary>
    public NumberedLoad LoadNumbered(int slot, bool restoreHistory, NumberedSaveRecords records)
    {
        if (_store == null) return NumberedLoad.Missing;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                NativeNumberedSaveFile? file = _store.LoadNumberedFile(slot);
                if (file == null) return NumberedLoad.Missing;
                NativeNumberedSaveState state = NativeNumberedSaveCodec.Decode(
                    file.Document.Payload, _store.Identity.NumberedGfxRecordSize, _store.Identity.SaveVersion1);
                GfxPersistenceSnapshot gfxSnapshot = NativeGfxPersistenceCodec.Decode(state);
                NativeTextHistoryCodec.Decoded? history = restoreHistory && file.HistoryTail.Length != 0
                    ? NativeTextHistoryCodec.Decode(file.HistoryTail)
                    : null;
                // Apply graphics first because surface reloads perform asset I/O and can fail on damaged
                // media or OOM; only commit audio and script memory once graphics have succeeded.
                records.Graphics.ReadSaveRecords(gfxSnapshot, records.ReleaseSurfacesOnLoad, records.ClearPolygonsOnLoad);
                long previousBgmTrack = records.Audio.CurrentBgmTrack;
                IReadOnlyList<long> previousSfxIds = records.Audio.SoundEffectResourceIds;
                records.Audio.ReadSaveRecords(state);
                try
                {
                    records.Memory.ReadSaveRecords(state, _store.Identity.NumberedSaveKeepsFloats);
                }
                catch
                {
                    records.Audio.RestoreSaved(previousBgmTrack, previousSfxIds);
                    throw;
                }
                // Strip large dense global banks & graphics arrays so loading a save never pins 6-14+ MiB on the LOH;
                // CaptureNumbered overwrites all of them and only needs the small unmodeled records (ResourceRecords, etc.).
                NativeNumberedSaveState compactRetained = state with
                {
                    Frames = Array.Empty<NativeSavedScriptFrame>(),
                    IntegerGlobals = Array.Empty<int>(),
                    FloatGlobals = Array.Empty<int>(),
                    StringGlobals = Array.Empty<string>(),
                    PointerGlobals = Array.Empty<int>(),
                    FloatPointers = Array.Empty<int>(),
                    StringPointers = Array.Empty<int>(),
                    GfxObjects = Array.Empty<NativeSavedGfxObject>(),
                    SurfaceRecords = Array.Empty<byte>(),
                    RangeTransformRecord = Array.Empty<byte>(),
                };
                _retained = compactRetained;
                _scene.PendingPlaySeconds = file.Document.Metadata.AccumulatedPlaySeconds;
                if (restoreHistory)
                {
                    // A full load restores the root frame now (script_frame_restore_saved_layout commits); data only
                    // does not.
                    CommitLoadedPlayTime();
                    records.Text.ReadHistoryTail(history);
                    _loaded = compactRetained with { Frames = state.Frames };
                }
                else _loaded = null;
                // The state text was read with the save; the scripting native takes it only now that the load succeeded.
                records.Scripting?.ReadSaveRecord(slot, file.Sidecars, file.Document.Metadata, fullLoad: restoreHistory);
                return NumberedLoad.Loaded;
            }
            catch (OutOfMemoryException) when (attempt == 0)
            {
                records.Graphics.RecoverMemoryPressure();
            }
            catch (Exception error) when (IsRecoverablePersistenceError(error) || error is IndexOutOfRangeException)
            {
                LogPersistenceError($"LoadNumbered(slot={slot})", error);
                _loaded = null;
                return NumberedLoad.Failed;
            }
        }
        _loaded = null;
        return NumberedLoad.Failed;
    }

    /// <summary>Op 0x354 (AGE 4.72): whether <c>SAVE##.DAT</c> exists on disk.</summary>
    public bool HasNumberedSave(int slot) => _store != null && _store.HasNumberedSave(slot);

    /// <summary>Op 0x1a0: 0 with the slot's metadata, 1 when there is no store or no save or the file fails, 2 when
    /// the save is damaged. Any slot names a file (<see cref="DirectoryNativeDatStore.NumberedFileName"/>).</summary>
    public int QueryNumbered(int slot, out NativeSaveMetadata? metadata)
    {
        metadata = null;
        if (_store == null) return 1;
        try
        {
            metadata = _store.QueryNumberedMetadata(slot);
            return metadata == null ? 1 : 0;
        }
        catch (Exception error) when (error is EndOfStreamException or InvalidDataException
                                          or ArgumentOutOfRangeException or OverflowException
                                          or IndexOutOfRangeException or FormatException)
        {
            return 2;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
                                          or NotSupportedException or OutOfMemoryException)
        {
            return 1;
        }
    }

    /// <summary>Op 0x1ab: the store's result, 2 without a store or when the delete fails.</summary>
    public int DeleteNumbered(int slot)
    {
        try
        {
            int result = _store?.DeleteNumberedPair(slot) ?? 2;
            if (_store != null) _pendingPostSaveProfileFlush = true;
            return result;
        }
        catch (Exception error) when (error is ArgumentException or IOException
                                          or UnauthorizedAccessException or NotSupportedException)
        {
            LogPersistenceError($"DeleteNumbered(slot={slot})", error);
            return 2;
        }
    }

    /// <summary>Op 0x1ac: the store's result, 2 without a store or when the copy fails.</summary>
    public int CopyNumbered(int sourceSlot, int destinationSlot)
    {
        try
        {
            int result = _store?.CopyNumberedPair(sourceSlot, destinationSlot) ?? 2;
            if (_store != null) _pendingPostSaveProfileFlush = true;
            return result;
        }
        catch (Exception error) when (error is ArgumentException or IOException
                                          or UnauthorizedAccessException or NotSupportedException)
        {
            LogPersistenceError($"CopyNumbered(source={sourceSlot}, destination={destinationSlot})", error);
            return 2;
        }
    }

    /// <summary>Op 0x1ae (<see cref="NumberedSaveThumbnails.Write"/>).</summary>
    public int WriteThumbnail(Graphics graphics, int slot, int surface)
    {
        int result = NumberedSaveThumbnails.Write(graphics, _store, slot, surface);
        if (_store != null) _pendingPostSaveProfileFlush = true;
        return result;
    }

    /// <summary>Op 0x1af (<see cref="NumberedSaveThumbnails.Load"/>).</summary>
    public int LoadThumbnail(Graphics graphics, int slot, int surface)
        => NumberedSaveThumbnails.Load(graphics, _store, slot, surface);

    /// <summary>Whether save <paramref name="slot"/> has a thumbnail to load, which op 0x1af asks before it reads its
    /// surface slot, as native opens the file first: false without a save store or when the file cannot be
    /// seen.</summary>
    public bool HasThumbnail(int slot)
    {
        try
        {
            return _store?.HasNumberedThumbnail(slot) ?? false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException) { return false; }
    }

    /// <summary>A numbered save's records, in native's order of the payload: the save native's carried records and
    /// the saved frames, then each native's own.</summary>
    private NativeNumberedSaveState CaptureNumbered(INativeDatStore store, NumberedSaveRecords records)
    {
        NativeSaveBankDimensions dimensions = store.Identity.BankDimensions
            ?? throw new InvalidDataException(
                "The selected native persistence identity has no numbered-save bank dimensions.");
        NativeSavedScriptFrame[] frames = records.CaptureFrames();
        int gfxRecordSize = store.Identity.NumberedGfxRecordSize;
        // Native's header word +4 is the cutoff frame's parent context (context_state_serialize, Himegari's 0x40d320
        // and 4.60B's 0x40cd10: the frame record's first field, read at the cutoff).
        NativeNumberedSaveState state = (_retained ?? NativeNumberedSaveCodec.Empty(frames, gfxRecordSize)) with
        {
            Frames = frames,
            SavedFrameOwner = frames[^1].ParentContext,
        };
        state = records.Audio.WriteSaveRecords(state);
        state = records.Memory.WriteSaveRecords(state, dimensions, store.Identity.NumberedSaveKeepsFloats);
        return records.Graphics.WriteSaveRecords(state, gfxRecordSize, records.Text.SourceTextObjects);
    }
}
