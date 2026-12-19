namespace Ome.Engine.Model;

/// <summary>The sampled native one-shot channels carried to the compositor: op 0x21e scale, op 0x21f
/// axis-angle rotation, and op 0x220 translation. Z is retained through full 4x4 composition.</summary>
public readonly record struct TransformState(double ScaleX, double ScaleY, double ScaleZ,
                                             double TranslateX, double TranslateY, double TranslateZ,
                                             double AnchorX, double AnchorY, double AnchorZ,
                                             double RotationAxisX = 0, double RotationAxisY = 0,
                                             double RotationAxisZ = 0, double RotationAngleDegrees = 0);

public readonly record struct RotationCycleState(bool Enabled, long PeriodMs,
                                                 double AxisX, double AxisY, double AxisZ,
                                                 double AngleDegrees = 0);

public readonly record struct ScaleCycleState(bool Enabled, long PeriodMs,
                                              double ScaleX, double ScaleY, double ScaleZ);

public readonly record struct TranslationCycleState(bool Enabled, long PeriodMs,
                                                    double TranslateX, double TranslateY,
                                                    double TranslateZ);

[System.Flags]
public enum GfxPresentationReason
{
    None = 0,
    RetainedMutation = 1,
    ContinuousChannel = 2,
    DiscreteSourceCell = 4,
}

/// <summary>Sampled op-0x223 type-0 surface transition. Range A is already present in normal z-order;
/// the compositor draws range B over it with <paramref name="Progress"/> to form the native crossfade.</summary>
public readonly record struct SurfaceTransitionState(long CommandKey, int TargetSlot,
    long RangeAStart, int RangeACount, long RangeBStart, int RangeBCount,
    long DelayMs, long DurationMs, long StartMs, double Progress, bool Forced);

/// <summary>Sampled op-0x24f type-2 transition. Native captures range A and B, then replaces A with B
/// inside the command object's rectangle using one of twelve quantized wipe/strip masks.</summary>
public readonly record struct PatternedSurfaceTransitionState(long CommandKey, int TargetSlot,
    long RangeAStart, int RangeACount, long RangeBStart, int RangeBCount,
    SurfacePatternTransitionMode Mode, int PatternThickness,
    long DelayMs, long DurationMs, long StartMs, double Progress, bool Forced);

/// <summary>Sampled SYS4433 op-0x251 radial-blur command. The selected retained-object range is
/// rendered through a center/length post-effect at the command handle's z position.</summary>
public readonly record struct RadialBlurRangeTransitionState(
    long CommandKey, int TargetSlot, long RangeStart, int RangeCount,
    double CenterX, double CenterY, double Length,
    long DelayMs, long DurationMs, long StartMs, double Progress, bool Forced)
{
    public bool Contains(long handle)
        => RangeCount > 0 && handle >= RangeStart &&
           (ulong)(handle - RangeStart) < (ulong)RangeCount;
}

/// <summary>Sampled SYS4433 op-0x250 directional-blur command. Angle is expressed in the
/// script/native shader's degree convention; length is the sample span in target-surface pixels.</summary>
public readonly record struct DirectionalBlurRangeTransitionState(
    long CommandKey, int TargetSlot, long RangeStart, int RangeCount,
    double Length, double AngleDegrees,
    long DelayMs, long DurationMs, long StartMs, double Progress, bool Forced)
{
    public bool Contains(long handle)
        => RangeCount > 0 && handle >= RangeStart &&
           (ulong)(handle - RangeStart) < (ulong)RangeCount;
}

public readonly record struct MovieMaskTransitionState(
    MovieMaskTransitionRequest Request, bool Completed);

/// <summary>One synchronized sample of op 0x202's native one-shot packed-color channel.</summary>
public readonly record struct ColorTransitionState(long Current, long Target,
    long DelayMs, long DurationMs, long StartMs, double Progress, bool Active);

/// <summary>One EngineCtx numeric-glyph style registered by opcode 0x13a or SYS4433 opcode 0x2da.</summary>
public readonly record struct NumericGlyphStyle(int SurfaceSlot, int AtlasX, int AtlasY,
                                                int DigitWidth, int DigitHeight,
                                                int SourceCellSpacing, int DestinationCellSpacing)
{
    public bool Registered => SurfaceSlot != 0;
}

public sealed record BlockingGfxObjectDiagnostic(
    long Handle, int SourceSlot, long StartMs, long ControlFlags,
    bool ColorEnabled, long ColorDelayMs, long ColorDurationMs,
    bool ScaleEnabled, long ScaleDelayMs, long ScaleDurationMs,
    bool RotationEnabled, long RotationDelayMs, long RotationDurationMs,
    bool TranslationEnabled, long TranslationDelayMs, long TranslationDurationMs);

public sealed record GfxDiagnosticSnapshot(
    long NowMs, bool HasActiveTimedPresentation, int ObjectCount, int VisibleObjectCount,
    int ActiveSurfaceTransitionCount, long AnimationServiceFlags,
    long AnimClockDurationTicks, long AnimClockGeneration,
    uint PreviousFrameTimeMilliseconds, uint CurrentFrameTimeMilliseconds,
    long RangeTransformFirst, long RangeTransformCount,
    BlockingGfxObjectDiagnostic? BlockingRangeTransform,
    IReadOnlyList<BlockingGfxObjectDiagnostic> BlockingObjects);

public readonly record struct GfxSurfacePersistenceState(
    int Slot, long ResourceId, long ColorKey, bool Created, bool ReloadOnRestore);

public sealed record GfxPersistenceSnapshot(
    IReadOnlyList<GfxSurfacePersistenceState> Surfaces,
    IReadOnlyList<(long Handle, GfxState.GfxObject Object)> Objects,
    long RangeFirst,
    long RangeCount,
    GfxState.GfxObject RangeTransform);

/// <summary>A polygon's texture stage in a snapshot: the surface slot, with its resource id and colour key resolved as
/// an object's source slot is. A negative slot is no texture.</summary>
public readonly record struct PolygonTextureState(int Slot, long ResourceId, long ColorKey)
{
    public static PolygonTextureState None => new(-1, 0, -1);
}

/// <summary>A polygon object in a snapshot (AGE 4.38D): its triangles, with the polygon's colour already in each
/// vertex, and its two texture stages.</summary>
public readonly record struct PolygonRenderState(
    Ome.Engine.Devices.FramePolygonGeometry Geometry, PolygonTextureState Texture0, PolygonTextureState Texture1);

/// <summary>One mesh of a Live2D model in a snapshot (AGE 4.60B): its triangles in screen pixels, each vertex carrying
/// the mesh's opacity in alpha and the model's texture colour in RGB, and the picture op 0x345 loaded for the mesh's
/// texture number (its packed resource id; -1 for none).</summary>
public readonly record struct Live2DMeshRenderState(Ome.Engine.Devices.FramePolygonGeometry Geometry,
                                                    long TextureResourceId);

/// <summary>A Live2D model in a snapshot (AGE 4.60B; docs/superpowers/specs/2026-11-29-live2d-design.md §3.4): its
/// drawn meshes in draw order.</summary>
public sealed class Live2DRenderState(Live2DMeshRenderState[] meshes)
{
    public IReadOnlyList<Live2DMeshRenderState> Meshes { get; } = meshes;
}

/// <summary>Rarely-set optional fields of a <see cref="RenderObject"/> stored out-of-line so the common
/// per-object struct stays compact (~200 B instead of ~912 B) during frame snapshots and lowering.
/// Pooled across display-frame <see cref="GfxState.SnapshotVisibleObjects(long, System.Collections.Generic.List{RenderObject})"/>
/// calls via <see cref="Reset"/> so animated objects allocate zero instances per frame.</summary>
public sealed class RenderObjectExtras : System.IEquatable<RenderObjectExtras>
{
    public SurfaceTransitionState? SurfaceTransition { get; private set; }
    public ColorTransitionState? ColorTransition { get; private set; }
    public Affine2D? RangeTransform { get; private set; }
    public RadialBlurRangeTransitionState? RadialBlurTransition { get; private set; }
    public DirectionalBlurRangeTransitionState? DirectionalBlurTransition { get; private set; }
    public PatternedSurfaceTransitionState? PatternedSurfaceTransition { get; private set; }
    public PolygonRenderState? Polygon { get; private set; }
    public Live2DRenderState? Live2D { get; private set; }
    public RotationCycleState Rotation { get; private set; }
    public ScaleCycleState ScaleCycle { get; private set; }
    public TranslationCycleState TranslationCycle { get; private set; }

    public RenderObjectExtras(
        SurfaceTransitionState? SurfaceTransition = null,
        ColorTransitionState? ColorTransition = null,
        Affine2D? RangeTransform = null,
        RadialBlurRangeTransitionState? RadialBlurTransition = null,
        DirectionalBlurRangeTransitionState? DirectionalBlurTransition = null,
        PatternedSurfaceTransitionState? PatternedSurfaceTransition = null,
        PolygonRenderState? Polygon = null,
        Live2DRenderState? Live2D = null,
        RotationCycleState Rotation = default,
        ScaleCycleState ScaleCycle = default,
        TranslationCycleState TranslationCycle = default)
    {
        Reset(SurfaceTransition, ColorTransition, RangeTransform,
              RadialBlurTransition, DirectionalBlurTransition,
              PatternedSurfaceTransition, Polygon, Live2D,
              Rotation, ScaleCycle, TranslationCycle);
    }

    internal void Reset(
        SurfaceTransitionState? surfaceTransition = null,
        ColorTransitionState? colorTransition = null,
        Affine2D? rangeTransform = null,
        RadialBlurRangeTransitionState? radialBlurTransition = null,
        DirectionalBlurRangeTransitionState? directionalBlurTransition = null,
        PatternedSurfaceTransitionState? patternedSurfaceTransition = null,
        PolygonRenderState? polygon = null,
        Live2DRenderState? live2D = null,
        RotationCycleState rotation = default,
        ScaleCycleState scaleCycle = default,
        TranslationCycleState translationCycle = default)
    {
        SurfaceTransition = surfaceTransition;
        ColorTransition = colorTransition;
        RangeTransform = rangeTransform;
        RadialBlurTransition = radialBlurTransition;
        DirectionalBlurTransition = directionalBlurTransition;
        PatternedSurfaceTransition = patternedSurfaceTransition;
        Polygon = polygon;
        Live2D = live2D;
        Rotation = rotation;
        ScaleCycle = scaleCycle;
        TranslationCycle = translationCycle;
    }

    internal void ClearReferences()
    {
        Polygon = null;
        Live2D = null;
    }

    public bool Equals(RenderObjectExtras? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;
        return System.Collections.Generic.EqualityComparer<SurfaceTransitionState?>.Default.Equals(SurfaceTransition, other.SurfaceTransition)
            && System.Collections.Generic.EqualityComparer<ColorTransitionState?>.Default.Equals(ColorTransition, other.ColorTransition)
            && System.Collections.Generic.EqualityComparer<Affine2D?>.Default.Equals(RangeTransform, other.RangeTransform)
            && System.Collections.Generic.EqualityComparer<RadialBlurRangeTransitionState?>.Default.Equals(RadialBlurTransition, other.RadialBlurTransition)
            && System.Collections.Generic.EqualityComparer<DirectionalBlurRangeTransitionState?>.Default.Equals(DirectionalBlurTransition, other.DirectionalBlurTransition)
            && System.Collections.Generic.EqualityComparer<PatternedSurfaceTransitionState?>.Default.Equals(PatternedSurfaceTransition, other.PatternedSurfaceTransition)
            && System.Collections.Generic.EqualityComparer<PolygonRenderState?>.Default.Equals(Polygon, other.Polygon)
            && ReferenceEquals(Live2D, other.Live2D)
            && Rotation.Equals(other.Rotation)
            && ScaleCycle.Equals(other.ScaleCycle)
            && TranslationCycle.Equals(other.TranslationCycle);
    }

    public override bool Equals(object? obj) => obj is RenderObjectExtras other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new System.HashCode();
        hash.Add(SurfaceTransition);
        hash.Add(ColorTransition);
        hash.Add(RangeTransform);
        hash.Add(RadialBlurTransition);
        hash.Add(DirectionalBlurTransition);
        hash.Add(PatternedSurfaceTransition);
        hash.Add(Polygon);
        hash.Add(Live2D);
        hash.Add(Rotation);
        hash.Add(ScaleCycle);
        hash.Add(TranslationCycle);
        return hash.ToHashCode();
    }
}

/// <summary>A renderable view of one visible gfx object — the host composites these in ascending-handle order
/// (= the engine's z-order) each frame. Built by <see cref="GfxState.SnapshotVisibleObjects"/>; the surface
/// resId/colorkey are resolved from the object's live source slot at snapshot time (see docs/engine-re.md,
/// "The full gfx render model").</summary>
/// <summary>The packed-color channel is mode-dependent. Textured mode 0 ignores packed alpha and
/// multiplicatively modulates by <paramref name="Tint"/>; surfaceless mode 0 uses <paramref name="TintStrength"/>.
/// A mode-0 color which has passed through op 0x202, and mode 1, use <paramref name="Alpha"/> as opacity.
/// <paramref name="MultiplyTint"/> selects the latter compositor path.</summary>
/// <remarks>An entry with <paramref name="Polygon"/> set is a polygon object in its place of the walk, not a quad: only
/// its handle, its time-varying flag and the polygon mean anything, and the rest reads as an object that draws
/// nothing. So is one with <paramref name="Live2D"/> set, a Live2D record and its model. <paramref name="CopiesIntoAlphaTarget"/> marks an object in colour mode 2, which native draws ONE/ZERO
/// while a kind-1 surface is the render target and with its blend elsewhere.</remarks>
public readonly struct RenderObject : System.IEquatable<RenderObject>
{
    public long Handle { get; }
    public long SurfaceResId { get; }
    public long ColorKey { get; }
    public int SrcX { get; }
    public int SrcY { get; }
    public int W { get; }
    public int H { get; }
    public double DstX { get; }
    public double DstY { get; }
    public TransformState Transform { get; }
    public int Alpha { get; }
    public long Tint { get; }
    public int TintStrength { get; }
    public BlendKind Blend { get; }
    public bool MultiplyTint { get; }
    public bool TimeVarying { get; }
    public bool CopiesIntoAlphaTarget { get; }
    public int? SourceSlot { get; }
    private readonly RenderObjectExtras? _extras;

    public RenderObjectExtras? Extras => _extras;
    public RotationCycleState Rotation => _extras?.Rotation ?? default;
    public ScaleCycleState ScaleCycle => _extras?.ScaleCycle ?? default;
    public TranslationCycleState TranslationCycle => _extras?.TranslationCycle ?? default;
    public SurfaceTransitionState? SurfaceTransition => _extras?.SurfaceTransition;
    public ColorTransitionState? ColorTransition => _extras?.ColorTransition;
    public Affine2D? RangeTransform => _extras?.RangeTransform;
    public RadialBlurRangeTransitionState? RadialBlurTransition => _extras?.RadialBlurTransition;
    public DirectionalBlurRangeTransitionState? DirectionalBlurTransition => _extras?.DirectionalBlurTransition;
    public PatternedSurfaceTransitionState? PatternedSurfaceTransition => _extras?.PatternedSurfaceTransition;
    public PolygonRenderState? Polygon => _extras?.Polygon;
    public Live2DRenderState? Live2D => _extras?.Live2D;

    internal RenderObject(
        long handle, long surfaceResId, long colorKey,
        int srcX, int srcY, int w, int h, double dstX, double dstY,
        TransformState transform, int alpha, long tint, int tintStrength,
        BlendKind blend, bool multiplyTint, bool timeVarying,
        bool copiesIntoAlphaTarget, int? sourceSlot, RenderObjectExtras? extras)
    {
        Handle = handle;
        SurfaceResId = surfaceResId;
        ColorKey = colorKey;
        SrcX = srcX;
        SrcY = srcY;
        W = w;
        H = h;
        DstX = dstX;
        DstY = dstY;
        Transform = transform;
        Alpha = alpha;
        Tint = tint;
        TintStrength = tintStrength;
        Blend = blend;
        MultiplyTint = multiplyTint;
        TimeVarying = timeVarying;
        CopiesIntoAlphaTarget = copiesIntoAlphaTarget;
        SourceSlot = sourceSlot;
        _extras = extras;
    }

    public RenderObject(
        long Handle, long SurfaceResId, long ColorKey,
        int SrcX, int SrcY, int W, int H, double DstX, double DstY,
        TransformState Transform, RotationCycleState Rotation,
        int Alpha, long Tint, int TintStrength, BlendKind Blend,
        bool MultiplyTint,
        SurfaceTransitionState? SurfaceTransition = null,
        ColorTransitionState? ColorTransition = null,
        Affine2D? RangeTransform = null,
        bool TimeVarying = false,
        ScaleCycleState ScaleCycle = default,
        RadialBlurRangeTransitionState? RadialBlurTransition = null,
        DirectionalBlurRangeTransitionState? DirectionalBlurTransition = null,
        TranslationCycleState TranslationCycle = default,
        PatternedSurfaceTransitionState? PatternedSurfaceTransition = null,
        PolygonRenderState? Polygon = null,
        bool CopiesIntoAlphaTarget = false,
        Live2DRenderState? Live2D = null,
        int? SourceSlot = null)
    {
        this.Handle = Handle;
        this.SurfaceResId = SurfaceResId;
        this.ColorKey = ColorKey;
        this.SrcX = SrcX;
        this.SrcY = SrcY;
        this.W = W;
        this.H = H;
        this.DstX = DstX;
        this.DstY = DstY;
        this.Transform = Transform;
        this.Alpha = Alpha;
        this.Tint = Tint;
        this.TintStrength = TintStrength;
        this.Blend = Blend;
        this.MultiplyTint = MultiplyTint;
        this.TimeVarying = TimeVarying;
        this.CopiesIntoAlphaTarget = CopiesIntoAlphaTarget;
        this.SourceSlot = SourceSlot;

        if (SurfaceTransition != null || ColorTransition != null || RangeTransform != null
            || RadialBlurTransition != null || DirectionalBlurTransition != null
            || PatternedSurfaceTransition != null || Polygon != null || Live2D != null
            || Rotation != default || ScaleCycle != default || TranslationCycle != default)
        {
            _extras = new RenderObjectExtras(
                SurfaceTransition, ColorTransition, RangeTransform,
                RadialBlurTransition, DirectionalBlurTransition,
                PatternedSurfaceTransition, Polygon, Live2D,
                Rotation, ScaleCycle, TranslationCycle);
        }
        else
        {
            _extras = null;
        }
    }

    public bool Equals(RenderObject other)
        => Handle == other.Handle
           && SurfaceResId == other.SurfaceResId
           && ColorKey == other.ColorKey
           && SrcX == other.SrcX
           && SrcY == other.SrcY
           && W == other.W
           && H == other.H
           && DstX.Equals(other.DstX)
           && DstY.Equals(other.DstY)
           && Transform.Equals(other.Transform)
           && Alpha == other.Alpha
           && Tint == other.Tint
           && TintStrength == other.TintStrength
           && Blend == other.Blend
           && MultiplyTint == other.MultiplyTint
           && TimeVarying == other.TimeVarying
           && CopiesIntoAlphaTarget == other.CopiesIntoAlphaTarget
           && SourceSlot == other.SourceSlot
           && Equals(_extras, other._extras);

    public override bool Equals(object? obj) => obj is RenderObject other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new System.HashCode();
        hash.Add(Handle);
        hash.Add(SurfaceResId);
        hash.Add(ColorKey);
        hash.Add(SrcX);
        hash.Add(SrcY);
        hash.Add(W);
        hash.Add(H);
        hash.Add(DstX);
        hash.Add(DstY);
        hash.Add(Transform);
        hash.Add(Alpha);
        hash.Add(Tint);
        hash.Add(TintStrength);
        hash.Add(Blend);
        hash.Add(MultiplyTint);
        hash.Add(TimeVarying);
        hash.Add(CopiesIntoAlphaTarget);
        hash.Add(SourceSlot);
        hash.Add(_extras);
        return hash.ToHashCode();
    }

    public static bool operator ==(RenderObject left, RenderObject right) => left.Equals(right);
    public static bool operator !=(RenderObject left, RenderObject right) => !left.Equals(right);
}

/// <summary>The retained handle interval selected by an op-0x222 backbuffer publication.</summary>
public readonly record struct GfxHandleRange(long First, long Count)
{
    public static GfxHandleRange All => new(0, long.MaxValue);

    public bool Contains(long handle)
        => Count > 0 && handle >= First && (ulong)(handle - First) < (ulong)Count;
}
