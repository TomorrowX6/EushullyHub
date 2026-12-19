using System.Numerics;
using Ome.Engine.Devices;
using Ome.Engine.Moc;

namespace Ome.Engine.Model;

// AGE 4.60B's Live2D models (ops 0x341 to 0x352; docs/engine-re.md, "4.60B's Live2D"): ten slots of loaded models, and
// a fourth map beside the retained objects', the polygons' and 4.43B's models', keyed by the same handles (manager
// +0x448, head +0x44c), whose records are 4.43B's model records with a Live2D slot in place of a mesh slot. A snapshot
// plays each drawn record's motions, evaluates its model and lowers its meshes into polygon items
// (docs/superpowers/specs/2026-11-29-live2d-design.md).
public sealed partial class GfxState
{
    /// <summary>The graphics manager's Live2D slots (<c>+0xda04</c>, ten).</summary>
    public const int Live2DSlotCount = 10;

    /// <summary>The textures a Live2D model holds (the wrapper's <c>+0x24</c>, ten).</summary>
    public const int Live2DTextureCount = 10;

    /// <summary>A Live2D slot: AGE's wrapper of 0x4c bytes (age_live2d_model_ctor@0x478270) around the model it
    /// loaded. The port keeps the files' resource ids, the model it read and the model's pose.</summary>
    public sealed class Live2DSlot
    {
        /// <summary>Op 0x341's <c>.MOC</c>.</summary>
        public long ModelFile;
        /// <summary>The model the file holds, shared by every slot that loads the file; null where the port read no
        /// file (a run with no catalog).</summary>
        public MocModel? Model;
        /// <summary>The model's parameters and evaluation, with <see cref="Model"/>.</summary>
        public MocPose? Pose;
        /// <summary>The motion queue (<c>+0xc</c>).</summary>
        public readonly MocMotionQueue Queue = new();
        /// <summary>The motions op 0x34e last loaded as A and B, with the fades and loop flag the load gave them; null
        /// where the port read no file.</summary>
        public MocMotion? LoadedMotionA, LoadedMotionB;
        /// <summary>Op 0x345's <c>.PNG</c> for each texture number, or -1 (the wrapper's <c>+0x24</c>).</summary>
        public readonly long[] Textures = Enumerable.Repeat(-1L, Live2DTextureCount).ToArray();
        /// <summary>Each texture number's colour, red, green and blue from 0 to 1 (<c>Live2DModelD3D</c>'s texture
        /// colour, which op 0x34f sets for each loaded texture); white until set. The draw modulates the texture by it.
        /// </summary>
        public readonly Vector3[] TextureColors = Enumerable.Repeat(Vector3.One, Live2DTextureCount).ToArray();
        /// <summary>Op 0x34e's motion A, the looping one (<c>+0x4</c>), and motion B, the one-shot (<c>+0x8</c>); -1
        /// for none.</summary>
        public long MotionA = -1, MotionB = -1;
        /// <summary>Motion A's loop flag (<c>+0x14</c>).</summary>
        public bool Loop;
        /// <summary>Whether motion A and motion B play (<c>+0x15</c>, <c>+0x16</c>).</summary>
        public bool MotionAPlaying, MotionBPlaying;
        /// <summary>Op 0x352's fade-in and fade-out for the next motion op 0x34e loads (<c>+0x18</c> and <c>+0x1c</c>,
        /// <c>+0x19</c> and <c>+0x20</c>), in milliseconds; null when none is pending.</summary>
        public int? PendingFadeIn, PendingFadeOut;
        /// <summary>The fade-in and fade-out each motion took from a pending override when it loaded, else null: the
        /// motion's own (its file's <c>$fadein</c> and <c>$fadeout</c>).</summary>
        public int? MotionAFadeIn, MotionAFadeOut, MotionBFadeIn, MotionBFadeOut;
        /// <summary>The clock at which the slot's motions last stepped: a snapshot at that moment or before it does not
        /// step them again (<see cref="UpdateLive2DMotions"/>).</summary>
        public long LastStepMs = long.MinValue;
        // Cached lowered geometry keyed by (PoseGeneration, world transform, screen size, textures, texture colors)
        // so unchanged frames reuse immutable mesh batches with zero heap allocations.
        internal Live2DMeshRenderState[]? CachedLoweredMeshes;
        internal bool CachedMeshesArePooled;
        internal long CachedPoseGeneration = -1;
        internal Matrix4x4 CachedWorld;
        internal (int Width, int Height) CachedScreen;
        internal readonly long[] CachedTextures = new long[Live2DTextureCount];
        internal readonly Vector3[] CachedTextureColors = new Vector3[Live2DTextureCount];
        // Two-frame ping-pong vertex pools used exclusively during display LowerFrame (matching _frames[2] lifetime)
        // so animated Live2D meshes avoid per-frame LOH vertex array allocations without ever aliasing in-flight frames.
        internal readonly List<FramePolygonVertex[]>[] PingPongBatchVerts = [new(), new()];
        internal int PingPongIndex;
        internal long LastPingPongFrameId = -1;
    }

    private bool _allowLive2DPingPong;
    private long _live2DDisplayFrameId;

    internal void BeginDisplayFrameLive2DPool()
    {
        _live2DDisplayFrameId++;
        _allowLive2DPingPong = true;
    }

    internal void EndDisplayFrameLive2DPool()
    {
        _allowLive2DPingPong = false;
    }

    private readonly Live2DSlot?[] _live2DSlots = new Live2DSlot?[Live2DSlotCount];

    /// <summary>The screen a model is drawn on (the device's back buffer, which gfx_model_draw_live2d@0x4b0360 reads for
    /// its projection and canvas offset); the graphics native sets it. 0 by 0 draws no model.</summary>
    public (int Width, int Height) Live2DScreen { get; internal set; }

    /// <summary>A Live2D slot's model, or null when the slot holds none. Slots outlive op 0x9's reset; a numbered load
    /// and ops 0x342 and 0x343 release them.</summary>
    public Live2DSlot? TryGetLive2DSlot(int slot) => (uint)slot < Live2DSlotCount ? _live2DSlots[slot] : null;

    /// <summary>Op 0x341 (gfx_live2d_slot_load_model@0x4a1860): the slot releases what it held and holds a new model
    /// read from <paramref name="file"/>.</summary>
    public void LoadLive2DModel(int slot, long file, MocModel? model = null)
    {
        _live2DSlots[slot] = new Live2DSlot { ModelFile = file, Model = model, Pose = model != null ? new MocPose(model) : null };
        MarkRetainedMutation();
    }

    /// <summary>Op 0x342 (gfx_live2d_slot_release@0x4a1a60): the slot's model goes, if it has one.</summary>
    public void ReleaseLive2DSlot(int slot)
    {
        if (_live2DSlots[slot] is null) return;
        _live2DSlots[slot] = null;
        MarkRetainedMutation();
    }

    /// <summary>Every slot's model goes: op 0x343, and a numbered load (save_data_deserialize_and_begin_restore@0x410160,
    /// under set:CreateObject bit 1).</summary>
    public void ReleaseLive2DSlots()
    {
        for (int slot = 0; slot < Live2DSlotCount; slot++) ReleaseLive2DSlot(slot);
    }

    /// <summary>Op 0x345 (gfx_live2d_slot_load_texture@0x4a1970, age_live2d_model_load_texture@0x478370): the model's
    /// texture <paramref name="number"/>. False when the slot holds no model, which native reports as a failed load.
    /// </summary>
    public bool LoadLive2DTexture(int slot, int number, long file)
    {
        if (_live2DSlots[slot] is not { } model) return false;
        model.Textures[number] = file;
        MarkRetainedMutation();
        return true;
    }

    /// <summary>Op 0x34e (gfx_live2d_slot_load_motion@0x4a19f0, age_live2d_model_load_motion@0x478640): motion A
    /// (<paramref name="which"/> 0, which takes <paramref name="loop"/>) or B (any other) from <paramref name="file"/>,
    /// read as <paramref name="data"/>. Each pending fade override replaces the file's fade and is cleared, and the
    /// motion joins the slot's queue at <paramref name="nowMs"/>, every motion queued before it fading out. False when
    /// the slot holds no model, which native reports as a failed load.</summary>
    public bool LoadLive2DMotion(int slot, long file, long which, bool loop, MtnMotion? data = null, long nowMs = 0)
    {
        if (_live2DSlots[slot] is not { } model) return false;
        int? fadeIn = model.PendingFadeIn, fadeOut = model.PendingFadeOut;
        model.PendingFadeIn = model.PendingFadeOut = null;
        if (data != null)
        {
            var motion = new MocMotion(data);
            if (fadeIn is { } inMs) motion.FadeInMs = inMs;
            if (fadeOut is { } outMs) motion.FadeOutMs = outMs;
            if (which == 0) model.LoadedMotionA = motion;
            else model.LoadedMotionB = motion;
            model.Queue.Start(motion, nowMs);
            if (which == 0) motion.Loop = loop;         // age_live2d_model_set_loop@0x4784d0; B keeps no loop
        }
        if (which == 0)
        {
            model.MotionA = file;
            model.MotionAFadeIn = fadeIn;
            model.MotionAFadeOut = fadeOut;
            model.Loop = loop;
            model.MotionAPlaying = true;
        }
        else
        {
            model.MotionB = file;
            model.MotionBFadeIn = fadeIn;
            model.MotionBFadeOut = fadeOut;
            model.MotionBPlaying = true;
        }
        MarkRetainedMutation();
        return true;
    }

    /// <summary>Op 0x352 (gfx_live2d_slot_set_fade_override@0x4a1ac0): the fade-in (<paramref name="which"/> 0) or
    /// fade-out (any other) of the next motion op 0x34e loads into the slot. False when the slot holds no model, where
    /// native writes through a null wrapper.</summary>
    public bool SetLive2DFadeOverride(int slot, long which, int milliseconds)
    {
        if (_live2DSlots[slot] is not { } model) return false;
        if (which == 0) model.PendingFadeIn = milliseconds;
        else model.PendingFadeOut = milliseconds;
        return true;
    }

    /// <summary>Op 0x34f (gfx_live2d_slot_set_color@0x4a0790, age_live2d_model_set_texture_color@0x478590): each texture
    /// number with a texture loaded takes the colour; a texture loaded later keeps the colour it had. False when the
    /// slot holds no model, where native calls through a null wrapper.</summary>
    public bool SetLive2DTextureColor(int slot, float red, float green, float blue)
    {
        if (_live2DSlots[slot] is not { } model) return false;
        for (int number = 0; number < Live2DTextureCount; number++)
            if (model.Textures[number] != -1) model.TextureColors[number] = new Vector3(red, green, blue);
        MarkRetainedMutation();
        return true;
    }

    /// <summary>Op 0x350 (gfx_live2d_slot_stop_motions@0x4a1aa0, age_live2d_model_stop_motions@0x478500): the queue
    /// stops every motion at once, with no fade (stopAllMotions), and motion A's and B's playing flags and the loop flag
    /// clear; the parameters keep the values the motions last wrote. False when the slot holds no model, where native
    /// calls through a null wrapper.</summary>
    public bool StopLive2DMotions(int slot)
    {
        if (_live2DSlots[slot] is not { } model) return false;
        model.Queue.StopAll();
        model.MotionAPlaying = model.MotionBPlaying = false;
        model.Loop = false;
        MarkRetainedMutation();
        return true;
    }

    /// <summary>Op 0x351 (gfx_live2d_slot_set_part_opacity@0x4a07c0, age_live2d_model_set_part_opacity@0x478520): the
    /// opacity of the model's part of that id (ALive2DModel::setPartsOpacity; an unknown id does nothing). False when
    /// the slot holds no model, where native calls through a null wrapper.</summary>
    public bool SetLive2DPartOpacity(int slot, string partId, float opacity)
    {
        if (_live2DSlots[slot] is not { } model) return false;
        model.Pose?.SetPartOpacity(partId, opacity);
        MarkRetainedMutation();
        return true;
    }

    /// <summary>The colour op 0x34f takes for a negative one (gfx_object_get_color@0x4add60): the retained object's
    /// ARGB, or -1 for a handle with no object, which the read does not create.</summary>
    public long ObjectColorOrMinusOne(long handle)
        => _scene.Objects.TryGetValue(handle, out GfxObject? o) ? unchecked((int)o.Color) : -1;

    /// <summary>The Live2D record of a handle, or null.</summary>
    public GfxModel? TryGetLive2DModel(long handle) => _scene.Live2DModels.GetValueOrDefault(handle);

    /// <summary>How many Live2D records the scene holds.</summary>
    public int Live2DModelCount => _scene.Live2DModels.Count;

    // gfx_live2d_model_get_or_create@0x4aaca0: every Live2D record op makes the handle's record when it has none.
    private GfxModel GetOrCreateLive2DModel(long handle)
    {
        if (_scene.Live2DModels.TryGetValue(handle, out GfxModel? model)) return model;
        model = new GfxModel();
        _scene.Live2DModels[handle] = model;
        return model;
    }

    /// <summary>Op 0x344 (gfx_model_set_live2d_slot@0x4afbf0): the handle's record draws the model in
    /// <paramref name="slot"/>, which native does not check; the draw skips a slot holding no model.</summary>
    public void SetLive2DModelSlot(long handle, int slot)
    {
        GfxModel model = GetOrCreateLive2DModel(handle);
        model.Made = true;
        model.MeshSlot = slot;
        MarkRetainedMutation();
    }

    /// <summary>Op 0x349 (gfx_model_set_translation@0x4aff80, on the Live2D map): D3DXMatrixTranslation.</summary>
    public void SetLive2DModelTranslation(long handle, float x, float y, float z)
    {
        GfxModel model = GetOrCreateLive2DModel(handle);
        model.TransformSet = true;
        model.Translation = Matrix4x4.CreateTranslation(x, y, z);
        MarkRetainedMutation();
    }

    /// <summary>Op 0x34d (gfx_model_start_translation_tween@0x4b0280): the record is made if it is missing, and only
    /// one with a slot (flags bit 0) starts a timed translation: flags bit 1, its start back to 0, the delay, the
    /// duration and the target translation.</summary>
    public void StartLive2DModelTranslationTween(long handle, long delayMs, long durationMs, float x, float y, float z)
    {
        GfxModel model = GetOrCreateLive2DModel(handle);
        if (!model.Made) return;
        model.Tweening = true;
        model.TweenStartMs = 0;
        model.TranslationDelayMs = delayMs;
        model.TranslationDurationMs = durationMs;
        model.TransformSet = true;
        model.TranslationTarget = Matrix4x4.CreateTranslation(x, y, z);
        MarkRetainedMutation();
    }

    /// <summary>Op 0x346 (gfx_model_reset_live2d_transforms@0x4afc40): the scaling, the rotation, the translation and
    /// the axis rotations back to the identity, and the transform flag (+0x4c) cleared. The rotation's axis and angle
    /// and the timed transforms' targets stay.</summary>
    public void ResetLive2DModelTransform(long handle)
    {
        GfxModel model = GetOrCreateLive2DModel(handle);
        model.TransformSet = false;
        model.Scale = model.Rotation = model.Translation = model.AxisRotation = Matrix4x4.Identity;
        MarkRetainedMutation();
    }

    /// <summary>Op 0x347 (gfx_model_set_scale_percent@0x4afe20): D3DXMatrixScaling of the three factors, which the
    /// handler has divided by 100.</summary>
    public void SetLive2DModelScale(long handle, float x, float y, float z)
    {
        GfxModel model = GetOrCreateLive2DModel(handle);
        model.TransformSet = true;
        model.Scale = Matrix4x4.CreateScale(x, y, z);
        MarkRetainedMutation();
    }

    /// <summary>Op 0x348 (gfx_model_set_axis_rotation_degrees@0x4afe90): the axis and the angle in degrees are kept, and
    /// the rotation (+0xd0) is D3DXMatrixRotationAxis of them. It replaces the rotation, where 4.43B's op 0x33e
    /// multiplies the axis rotations.</summary>
    public void SetLive2DModelRotation(long handle, float axisX, float axisY, float axisZ, float degrees)
    {
        GfxModel model = GetOrCreateLive2DModel(handle);
        model.TransformSet = true;
        model.Axis = new Vector3(axisX, axisY, axisZ);
        model.Angle = degrees;
        model.Rotation = GfxModel.RotationAxis(model.Axis, GfxModel.Radians(degrees));
        MarkRetainedMutation();
    }

    /// <summary>Op 0x34a (gfx_model_set_pivot@0x4afff0): the pivot the world matrix scales and turns the model about;
    /// it does not set the transform flag.</summary>
    public void SetLive2DModelPivot(long handle, float x, float y, float z)
    {
        GetOrCreateLive2DModel(handle).Pivot = new Vector3(x, y, z);
        MarkRetainedMutation();
    }

    /// <summary>Op 0x34b (gfx_model_start_scale_tween@0x4b0030): as op 0x34d, a timed scaling to D3DXMatrixScaling of the
    /// three factors (+0x90), which the handler has divided by 100, with its delay (+0x20) and duration (+0x34).
    /// </summary>
    public void StartLive2DModelScaleTween(long handle, long delayMs, long durationMs, float x, float y, float z)
    {
        GfxModel model = GetOrCreateLive2DModel(handle);
        if (!model.Made) return;
        model.Tweening = true;
        model.TweenStartMs = 0;
        model.ScaleDelayMs = delayMs;
        model.ScaleDurationMs = durationMs;
        model.TransformSet = true;
        model.ScaleTarget = Matrix4x4.CreateScale(x, y, z);
        MarkRetainedMutation();
    }

    /// <summary>Op 0x34c (0x4b0110): as op 0x34d, a timed rotation, with its delay (+0x24) and duration (+0x38), to the
    /// axis (+0x1dc) and the angle in degrees (+0x1ec), and to D3DXMatrixRotationAxis of them (+0x110).</summary>
    public void StartLive2DModelRotationTween(long handle, long delayMs, long durationMs, float axisX, float axisY,
                                              float axisZ, float degrees)
    {
        GfxModel model = GetOrCreateLive2DModel(handle);
        if (!model.Made) return;
        model.Tweening = true;
        model.TweenStartMs = 0;
        model.RotationDelayMs = delayMs;
        model.RotationDurationMs = durationMs;
        model.TransformSet = true;
        model.AxisTarget = new Vector3(axisX, axisY, axisZ);
        model.AngleTarget = degrees;
        model.RotationTarget = GfxModel.RotationAxis(model.AxisTarget, GfxModel.Radians(degrees));
        MarkRetainedMutation();
    }

    // gfx_model_draw_live2d@0x4b0360 composes, and so steps, only a made record whose slot holds a model. Op 0x242
    // (gfx_object_set_animation_control_and_model@0x4ad9a0) writes the +0x1f8 of 4.43B's map (+0x438), never this
    // one's, so no Live2D record is held from the force-complete request.
    private bool Live2DRecordDrawn(GfxModel record) => record.Made && TryGetLive2DSlot(record.MeshSlot) is not null;

    private bool Live2DTimedTransformRunning(long nowMs)
    {
        foreach (GfxModel record in _scene.Live2DModels.Values)
            if (Live2DRecordDrawn(record) && record.TimedTransformRunning(nowMs)) return true;
        return false;
    }

    // The force-complete request (+0xb5b0 in 4.60B), which the next compose of each drawn record takes: its timed
    // transforms end at their targets.
    private int ForceCompleteLive2DTimedTransforms()
    {
        int completed = 0;
        foreach (GfxModel record in _scene.Live2DModels.Values)
            if (Live2DRecordDrawn(record) && record.CompleteTimedTransforms()) completed++;
        return completed;
    }

    private readonly List<long> _live2DOrder = new();

    // The Live2D map's handles in ascending order, for a snapshot's walk; the list is reused.
    private List<long> OrderedLive2DHandles()
    {
        _live2DOrder.Clear();
        if (_scene.Live2DModels.Count == 0) return _live2DOrder;
        _live2DOrder.AddRange(_scene.Live2DModels.Keys);
        _live2DOrder.Sort();
        return _live2DOrder;
    }

    // The Live2D record of a handle in a snapshot, in its turn of the walk (gfx_model_draw_live2d@0x4b0360): a made
    // record whose slot holds a model composes its world matrix, which steps its timed translation, and its model is
    // drawn (live2d design §3.4).
    private void SnapshotLive2D(long handle, long nowMs, List<RenderObject> list, bool poolExtras)
    {
        GfxModel record = _scene.Live2DModels[handle];
        if (!Live2DRecordDrawn(record)) return;
        bool tweening = record.Tweening;
        Matrix4x4 recordMatrix = record.ComposeWorldMatrix(nowMs);
        Live2DSlot slot = _live2DSlots[record.MeshSlot]!;
        if (slot.Pose is not { } pose) return;
        bool moving = slot.MotionAPlaying || slot.MotionBPlaying;
        UpdateLive2DMotions(slot, pose, nowMs);
        pose.Update();
        // The world: the canvas centred on the screen, its bottom on the screen's, then the record's matrix only once
        // a transform op has set it.
        Matrix4x4 world = Matrix4x4.CreateTranslation(-pose.Model.CanvasWidth * 0.5f,
                                                      Live2DScreen.Height * 0.5f - pose.Model.CanvasHeight, 0f);
        if (record.TransformSet) world *= recordMatrix;
        var state = new Live2DRenderState(LowerLive2DMeshes(slot, pose, world));
        RenderObjectExtras extras = poolExtras
            ? _extrasPool.Rent(live2D: state)
            : new RenderObjectExtras(Live2D: state);
        // To code that knows no Live2D models this is an object that draws nothing, as a polygon is.
        list.Add(new RenderObject(handle, 0, -1, 0, 0, 0, 0, 0, 0, default, 255, 0xffffff, 0,
                                  BlendKind.Opaque, false, timeVarying: moving || tweening,
                                  copiesIntoAlphaTarget: false, sourceSlot: null, extras: extras));
    }

    /// <summary>True while a drawn Live2D record's model moves or its timed transform runs: each frame then differs.
    /// </summary>
    private bool Live2DAnimating()
    {
        foreach (GfxModel record in _scene.Live2DModels.Values)
            if (Live2DRecordDrawn(record) &&
                (record.Tweening || _live2DSlots[record.MeshSlot] is { Pose: not null } slot &&
                 (slot.MotionAPlaying || slot.MotionBPlaying)))
                return true;
        return false;
    }

    // Each mesh to draw, in draw order (live2d_DrawParam_D3D_drawTexture_buffered@0x4c1ea0): its triangles in screen
    // pixels, a point at p × world + (width, height) / 2, plus half a pixel so the renderers' pixel-centre rule lands
    // it where Direct3D 9's does; counter-clockwise triangles dropped when the mesh culls; each vertex coloured with
    // the TEXTUREFACTOR native modulates the texture by (the opacity in alpha, truncated and clamped; the texture
    // number's colour in RGB, each channel times 255 truncated); the normal blend as Alpha, additive as Additive,
    // multiply (no amayui mesh) as Alpha.
    // The triangles are gathered in one list kept for every mesh, and each mesh gets an array of its own: a frame's
    // geometry is never changed once made, since a held snapshot (a transition's) draws it again.
    // Reusable scratch buffers for Live2D lowering (zero per-triangle List.Add dispatch or per-mesh ArrayPool churn).
    private FramePolygonVertex[] _live2DVertBuf = [];
    private FramePolygonVertex[] _live2DTransformed = [];
    private readonly List<Live2DMeshRenderState> _live2DMeshBatch = new();

    private Live2DMeshRenderState[] LowerLive2DMeshes(Live2DSlot slot, MocPose pose, Matrix4x4 world)
    {
        bool usePingPong = _allowLive2DPingPong && slot.LastPingPongFrameId != _live2DDisplayFrameId;
        if (slot.CachedLoweredMeshes is { } cached
            && (!slot.CachedMeshesArePooled || _allowLive2DPingPong)
            && slot.CachedPoseGeneration == pose.PoseGeneration
            && slot.CachedWorld == world
            && slot.CachedScreen == Live2DScreen
            && slot.Textures.AsSpan().SequenceEqual(slot.CachedTextures)
            && slot.TextureColors.AsSpan().SequenceEqual(slot.CachedTextureColors))
        {
            return cached;
        }

        IReadOnlyList<MocMeshDraw> draws = pose.Draws;
        float offsetX = Live2DScreen.Width * 0.5f + 0.5f, offsetY = Live2DScreen.Height * 0.5f + 0.5f;
        float m11 = world.M11, m21 = world.M21, m41 = world.M41;
        float m12 = world.M12, m22 = world.M22, m42 = world.M42;
        Span<FramePolygonVertex> stackVertices = stackalloc FramePolygonVertex[256];
        List<Live2DMeshRenderState> batches = _live2DMeshBatch;
        batches.Clear();
        List<FramePolygonVertex[]>? pingPongPool = null;
        if (usePingPong)
        {
            slot.PingPongIndex ^= 1;
            slot.LastPingPongFrameId = _live2DDisplayFrameId;
            pingPongPool = slot.PingPongBatchVerts[slot.PingPongIndex];
        }
        int vertCount = 0;
        bool hasBatch = false;
        long batchTexture = -1;
        FramePolygonBlend batchBlend = FramePolygonBlend.Alpha;

        for (int m = 0; m < draws.Count; m++)
        {
            MocMeshDraw draw = draws[m];
            uint alpha = (uint)System.Math.Clamp((int)(draw.Opacity * 255f), 0, 255);
            if (alpha == 0) continue;

            MocMesh mesh = draw.Mesh;
            IReadOnlyList<int> indices = mesh.Indices;
            int indexCount = indices.Count;
            if (indexCount < 3) continue;

            FramePolygonBlend blend = mesh.Blend == MocBlend.Additive ? FramePolygonBlend.Additive : FramePolygonBlend.Alpha;
            long texture = (uint)draw.Texture < Live2DTextureCount ? slot.Textures[draw.Texture] : -1;

            // Strictly preserve Z-order: only coalesce consecutive draws sharing (TextureResourceId, Blend).
            if (hasBatch && (texture != batchTexture || blend != batchBlend))
            {
                if (vertCount > 0)
                {
                    FlushBatch(batches, pingPongPool, _live2DVertBuf, vertCount, batchBlend, batchTexture);
                    vertCount = 0;
                }
                hasBatch = false;
            }

            Vector3 color = (uint)draw.Texture < Live2DTextureCount ? slot.TextureColors[draw.Texture] : Vector3.One;
            uint argb = alpha << 24 | Channel(color.X) << 16 | Channel(color.Y) << 8 | Channel(color.Z);
            IReadOnlyList<float> uvs = mesh.Uvs;
            float[] points = draw.Points;
            int pointCount = System.Math.Min(points.Length, uvs.Count) >> 1;
            if (pointCount <= 0) continue;

            if (pointCount > stackVertices.Length && _live2DTransformed.Length < pointCount)
                _live2DTransformed = new FramePolygonVertex[System.Math.Max(pointCount, _live2DTransformed.Length * 2)];
            Span<FramePolygonVertex> transformed = pointCount <= stackVertices.Length
                ? stackVertices[..pointCount]
                : _live2DTransformed.AsSpan(0, pointCount);

            if (uvs is float[] uvArray)
            {
                if (Ome.Engine.Hosting.NativeAcceleration.IsAvailable)
                {
                    for (int v = 0; v < pointCount; v++)
                    {
                        int pair = v << 1;
                        float x = points[pair], y = points[pair + 1];
                        transformed[v] = new FramePolygonVertex(
                            (x * m11 + y * m21 + m41) + offsetX,
                            (x * m12 + y * m22 + m42) + offsetY,
                            argb, uvArray[pair], uvArray[pair + 1]);
                    }
                }
                else
                {
                    for (int v = 0; v < pointCount; v++)
                    {
                        int pair = v << 1;
                        Vector3 p = Vector3.Transform(new Vector3(points[pair], points[pair + 1], 0f), world);
                        transformed[v] = new FramePolygonVertex(
                            p.X + offsetX, p.Y + offsetY, argb, uvArray[pair], uvArray[pair + 1]);
                    }
                }
            }
            else
            {
                if (Ome.Engine.Hosting.NativeAcceleration.IsAvailable)
                {
                    for (int v = 0; v < pointCount; v++)
                    {
                        int pair = v << 1;
                        float x = points[pair], y = points[pair + 1];
                        transformed[v] = new FramePolygonVertex(
                            (x * m11 + y * m21 + m41) + offsetX,
                            (x * m12 + y * m22 + m42) + offsetY,
                            argb, uvs[pair], uvs[pair + 1]);
                    }
                }
                else
                {
                    for (int v = 0; v < pointCount; v++)
                    {
                        int pair = v << 1;
                        Vector3 p = Vector3.Transform(new Vector3(points[pair], points[pair + 1], 0f), world);
                        transformed[v] = new FramePolygonVertex(
                            p.X + offsetX, p.Y + offsetY, argb, uvs[pair], uvs[pair + 1]);
                    }
                }
            }

            int maxAdded = (indexCount / 3) * 3;
            int needed = vertCount + maxAdded;
            if (_live2DVertBuf.Length < needed)
            {
                int newCap = _live2DVertBuf.Length == 0 ? System.Math.Max(256, needed) : System.Math.Max(needed, _live2DVertBuf.Length * 2);
                System.Array.Resize(ref _live2DVertBuf, newCap);
            }
            FramePolygonVertex[] vertBuf = _live2DVertBuf;
            int beforeVerts = vertCount;
            bool culling = draw.Culling;
            if (indices is int[] indexArray)
            {
                for (int i = 0; i + 2 < indexCount; i += 3)
                {
                    int ia = indexArray[i], ib = indexArray[i + 1], ic = indexArray[i + 2];
                    if ((uint)ia >= (uint)pointCount || (uint)ib >= (uint)pointCount || (uint)ic >= (uint)pointCount)
                        continue;
                    ref readonly FramePolygonVertex a = ref transformed[ia];
                    ref readonly FramePolygonVertex b = ref transformed[ib];
                    ref readonly FramePolygonVertex c = ref transformed[ic];
                    // D3DCULL_CCW on a y-down screen: a negative signed area is counter-clockwise.
                    if (culling && (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X) < 0) continue;
                    vertBuf[vertCount++] = a;
                    vertBuf[vertCount++] = b;
                    vertBuf[vertCount++] = c;
                }
            }
            else
            {
                for (int i = 0; i + 2 < indexCount; i += 3)
                {
                    int ia = indices[i], ib = indices[i + 1], ic = indices[i + 2];
                    if ((uint)ia >= (uint)pointCount || (uint)ib >= (uint)pointCount || (uint)ic >= (uint)pointCount)
                        continue;
                    ref readonly FramePolygonVertex a = ref transformed[ia];
                    ref readonly FramePolygonVertex b = ref transformed[ib];
                    ref readonly FramePolygonVertex c = ref transformed[ic];
                    // D3DCULL_CCW on a y-down screen: a negative signed area is counter-clockwise.
                    if (culling && (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X) < 0) continue;
                    vertBuf[vertCount++] = a;
                    vertBuf[vertCount++] = b;
                    vertBuf[vertCount++] = c;
                }
            }

            if (vertCount > beforeVerts && !hasBatch)
            {
                hasBatch = true;
                batchTexture = texture;
                batchBlend = blend;
            }
        }

        if (hasBatch && vertCount > 0)
            FlushBatch(batches, pingPongPool, _live2DVertBuf, vertCount, batchBlend, batchTexture);

        Live2DMeshRenderState[] meshes = batches.Count == 0 ? [] : batches.ToArray();
        batches.Clear();

        slot.CachedLoweredMeshes = meshes;
        slot.CachedMeshesArePooled = usePingPong;
        slot.CachedPoseGeneration = pose.PoseGeneration;
        slot.CachedWorld = world;
        slot.CachedScreen = Live2DScreen;
        System.Array.Copy(slot.Textures, slot.CachedTextures, Live2DTextureCount);
        System.Array.Copy(slot.TextureColors, slot.CachedTextureColors, Live2DTextureCount);
        return meshes;

        static void FlushBatch(List<Live2DMeshRenderState> batches, List<FramePolygonVertex[]>? pingPongPool,
                               FramePolygonVertex[] src, int count, FramePolygonBlend blend, long texture)
        {
            FramePolygonVertex[] dst;
            if (pingPongPool != null)
            {
                int batchIndex = batches.Count;
                if (batchIndex < pingPongPool.Count && pingPongPool[batchIndex].Length == count)
                {
                    dst = pingPongPool[batchIndex];
                }
                else
                {
                    dst = new FramePolygonVertex[count];
                    if (batchIndex < pingPongPool.Count) pingPongPool[batchIndex] = dst;
                    else pingPongPool.Add(dst);
                }
            }
            else
            {
                dst = new FramePolygonVertex[count];
            }
            System.Array.Copy(src, 0, dst, 0, count);
            batches.Add(new Live2DMeshRenderState(new FramePolygonGeometry(dst, blend), texture));
        }

        static uint Channel(float value)
            => float.IsNaN(value) ? 0u : (uint)System.Math.Clamp((int)(System.Math.Clamp(value, 0f, 1f) * 255f), 0, 255);
    }

    // age_live2d_model_update_and_draw@0x4783d0's motions, at each draw of a record on the slot: when the queue has
    // emptied, motion B ends, or else a looping motion A starts again, or else A ends; then the queue writes the
    // parameters. Native restarts A even after B faded it out and freed it; the port restarts the same motion.
    // Native steps a slot's motions at each draw of a record on it, blending over the values the last step left (live2d
    // design §2.4). A port snapshot is not always a draw (the driver's queries, a transition's samples, some at the
    // transition's start), and a step repeated at one moment blends a fading motion twice, so a slot steps at most once
    // per clock value, and never back in time. Where native draws a slot twice at one moment (two records on it, or a
    // capture and the frame in one tick) it steps twice; the port once (§4).
    private static void UpdateLive2DMotions(Live2DSlot slot, MocPose pose, long nowMs)
    {
        if (!slot.MotionAPlaying && !slot.MotionBPlaying) return;
        if (nowMs <= slot.LastStepMs) return;
        slot.LastStepMs = nowMs;
        if (slot.Queue.IsFinished)
        {
            if (slot.MotionBPlaying) slot.MotionBPlaying = false;
            else if (slot.Loop)
            {
                if (slot.LoadedMotionA is { } motion) slot.Queue.Start(motion, nowMs);
            }
            else slot.MotionAPlaying = false;
        }
        slot.Queue.Update(pose, nowMs);
    }

    /// <summary>gfx_model_map_clear@0x4a9d10 on the Live2D map: a numbered load (under set:CreateObject bit 1) and
    /// retained_gfx_objects_clear@0x4ab7a0 call it.</summary>
    public void ClearLive2DModels()
    {
        if (_scene.Live2DModels.Count == 0) return;
        _scene.Live2DModels.Clear();
        MarkRetainedMutation();
    }
}
