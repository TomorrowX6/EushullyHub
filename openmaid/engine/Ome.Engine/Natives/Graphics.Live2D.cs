using System.Globalization;
using System.Text.Json;
using Ome.Engine.Model;
using Ome.Engine.Moc;
using Ome.Engine.Sys4;

namespace Ome.Engine.Natives;

// AGE 4.60B's Live2D loads (ops 0x341, 0x345 and 0x34e; docs/engine-re.md, "4.60B's Live2D";
// docs/superpowers/specs/2026-11-29-live2d-design.md §3.2). Each finds its catalog record and keeps its resource id in
// the slot (GfxState.Live2D.cs). A model is read once a run and shared by the slots that load it; a texture is decoded
// when first drawn, into the picture cache. A load fails for a record that is missing or of another kind, or a model
// that does not read, where native's read or parse fails.
public sealed partial class Graphics
{
    private const int Live2DModelCacheCapacity = 32;
    private const int Live2DMotionCacheCapacity = 128;

    private readonly ByteBudgetCache<int, MocModel> _live2DModels = new(Live2DModelCacheCapacity);
    private readonly ByteBudgetCache<int, MtnMotion> _live2DMotions = new(Live2DMotionCacheCapacity);

    /// <summary>Op 0x341 (gfx_live2d_slot_load_model@0x4a1860): the slot releases what it held, then loads the
    /// <c>.MOC</c> or <c>.MOC3</c>. False, the slot left empty, when a Cubism 2 <c>.MOC</c> does not load;
    /// <paramref name="name"/> names it for native's error. A Cubism 3/4 <c>.MOC3</c> that fails format parsing
    /// logs a warning and degrades gracefully to a placeholder slot (<c>model: null</c>) so subsequent Live2D slot ops
    /// (<c>0x345</c>/<c>0x352</c>/<c>0x34e</c>) never halt battle.</summary>
    public bool LoadLive2DModel(int slot, long resourceId, out string name)
    {
        State.ReleaseLive2DSlot(slot);
        if (!FindLive2DModelFile(resourceId, out name, out AssetEntry? entry)) return false;
        bool isCubism3 = entry != null && entry.Name.EndsWith(".MOC3", StringComparison.OrdinalIgnoreCase);
        MocModel? model = null;
        if (entry != null && !_live2DModels.TryGet(entry.PackedId, out model))
        {
            try { model = _res!.DecodeLive2DModel(entry); }
            catch (OutOfMemoryException)
            {
                RecoverMemoryPressure();
                try { model = _res!.DecodeLive2DModel(entry); }
                catch (Exception exception) when (exception is MocFormatException or IOException
                                                      or InvalidDataException or UnauthorizedAccessException
                                                      or OutOfMemoryException)
                {
                    _print($"Live2D model read failed {entry.Name}: {exception.Message}");
                    if (isCubism3 && exception is MocFormatException or InvalidDataException)
                        model = null;
                    else
                        return false;
                }
            }
            catch (Exception exception) when (exception is MocFormatException or IOException
                                                  or InvalidDataException or UnauthorizedAccessException)
            {
                _print($"Live2D model read failed {entry.Name}: {exception.Message}");
                if (isCubism3 && exception is MocFormatException or InvalidDataException)
                    model = null;
                else
                    return false;
            }
            if (model != null)
            {
                _live2DModels.Set(entry.PackedId, model, 1);
                _live2DModels.Trim();
            }
        }
        State.LoadLive2DModel(slot, resourceId, model);
        _timeline?.Event("live2d-model-load", new() { ["slot"] = slot, ["resource"] = resourceId, ["name"] = name });
        return true;
    }

    /// <summary>Op 0x345 (gfx_live2d_slot_load_texture@0x4a1970): the model's texture <paramref name="number"/>. False
    /// when the record does not load or the slot holds no model.</summary>
    public bool LoadLive2DTexture(int slot, int number, long resourceId, out string name)
        => FindLive2DFile(resourceId, ".PNG", out name, out _) && State.LoadLive2DTexture(slot, number, resourceId);

    /// <summary>Op 0x34e (gfx_live2d_slot_load_motion@0x4a19f0): motion A (<paramref name="which"/> 0) or B, starting
    /// now. False when the record does not load or the slot holds no model. A motion file always reads
    /// (live2d_Live2DMotion_loadMotion@0x4be490 skips what it does not understand; malformed <c>.MOTION3.JSON</c>
    /// degrades to an empty motion); it is read once a run.</summary>
    public bool LoadLive2DMotion(int slot, long resourceId, long which, bool loop, out string name)
    {
        if (!FindLive2DMotionFile(resourceId, out name, out AssetEntry? entry)) return false;
        MtnMotion? motion = null;
        if (entry != null && !_live2DMotions.TryGet(entry.PackedId, out motion))
        {
            try { motion = _res!.DecodeLive2DMotion(entry); }
            catch (OutOfMemoryException)
            {
                RecoverMemoryPressure();
                try { motion = _res!.DecodeLive2DMotion(entry); }
                catch (Exception exception) when (exception is JsonException or InvalidDataException)
                {
                    _print($"Live2D motion JSON parse failed {entry.Name}: {exception.Message}");
                    motion = Motion3JsonReader.Empty;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                                      or OutOfMemoryException)
                {
                    _print($"Live2D motion read failed {entry.Name}: {exception.Message}");
                    return false;
                }
            }
            catch (Exception exception) when (exception is JsonException or InvalidDataException)
            {
                _print($"Live2D motion JSON parse failed {entry.Name}: {exception.Message}");
                motion = Motion3JsonReader.Empty;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _print($"Live2D motion read failed {entry.Name}: {exception.Message}");
                return false;
            }
            _live2DMotions.Set(entry.PackedId, motion, 1);
            _live2DMotions.Trim();
        }
        return State.LoadLive2DMotion(slot, resourceId, which, loop, motion, _clock.NowMs);
    }

    /// <summary>A Live2D texture (op 0x345's <c>.PNG</c>) as a mesh draws it: decoded once into the picture cache, as
    /// a surface's picture is, and identified by its packed id; null for no record or one that does not decode.
    /// </summary>
    private SurfaceTexture? ResolveLive2DTexture(long resourceId)
    {
        AssetEntry? asset = _res?.ResolveLive2DFile(resourceId, ".PNG");
        RgbaImage? image = asset != null ? DecodeLive2DTexture(asset) : null;
        return asset != null && image != null ? new SurfaceTexture(image, asset.Name, asset.PackedId, false) : null;
    }

    private ResolvedFrameTexture? ResolveDisplayLive2DTexture(long resourceId)
    {
        AssetEntry? asset = _res?.ResolveLive2DFile(resourceId, ".PNG");
        if (asset == null) return null;
        if (_gpuStaticTextures is { } gpu
            && gpu.TryGetResidentStaticTexture(asset.PackedId, -1, out int gw, out int gh))
            return new ResolvedFrameTexture(null, asset.Name, asset.PackedId, IsDynamic: false, gw, gh);
        RgbaImage? image = DecodeLive2DTexture(asset);
        return image != null
            ? new ResolvedFrameTexture(image, asset.Name, asset.PackedId, IsDynamic: false, image.Width, image.Height)
            : null;
    }

    // A texture through the decoded-image cache, as a picture is; one that does not decode is reported once and drawn
    // as no texture.
    private RgbaImage? DecodeLive2DTexture(AssetEntry asset)
    {
        if (_images.TryGet(asset.PackedId, out var cached)) return cached;
        if (IsOomDecodeBackedOff(asset.PackedId)) return null;
        RgbaImage? image;
        bool oomFailed = false;
        try { image = _res!.DecodeLive2DTexture(asset); }
        catch (OutOfMemoryException)
        {
            RecoverMemoryPressure();
            try { image = _res!.DecodeLive2DTexture(asset); }
            catch (OutOfMemoryException exception)
            {
                _print($"Live2D texture decode OOM {asset.Name}: {exception.Message}");
                image = null;
                oomFailed = true;
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException
                                                  or OverflowException or UnauthorizedAccessException)
            {
                _print($"Live2D texture decode failed {asset.Name}: {exception.Message}");
                image = null;
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException
                                              or OverflowException or UnauthorizedAccessException)
        {
            _print($"Live2D texture decode failed {asset.Name}: {exception.Message}");
            image = null;
        }
        if (!oomFailed)
        {
            ClearOomDecodeBackoff(asset.PackedId);
            _images.Set(asset.PackedId, image, image?.Pixels.LongLength ?? 0);
            _images.Trim();
        }
        else
        {
            NoteOomDecodeFailure(asset.PackedId);
        }
        return image;
    }

    private bool FindLive2DFile(long resourceId, string extension, out string name, out AssetEntry? entry)
    {
        name = resourceId.ToString(CultureInfo.InvariantCulture);
        entry = null;
        if (_res == null) return true;
        name = _res.RecordName(resourceId) ?? name;
        entry = _res.ResolveLive2DFile(resourceId, extension);
        if (entry == null) return false;
        name = entry.Name;
        return true;
    }

    private bool FindLive2DModelFile(long resourceId, out string name, out AssetEntry? entry)
    {
        name = resourceId.ToString(CultureInfo.InvariantCulture);
        entry = null;
        if (_res == null) return true;
        name = _res.RecordName(resourceId) ?? name;
        entry = _res.ResolveLive2DModelFile(resourceId);
        if (entry == null) return false;
        name = entry.Name;
        return true;
    }

    private bool FindLive2DMotionFile(long resourceId, out string name, out AssetEntry? entry)
    {
        name = resourceId.ToString(CultureInfo.InvariantCulture);
        entry = null;
        if (_res == null) return true;
        name = _res.RecordName(resourceId) ?? name;
        entry = _res.ResolveLive2DMotionFile(resourceId);
        if (entry == null) return false;
        name = entry.Name;
        return true;
    }
}
