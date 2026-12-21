using System.Runtime.InteropServices;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Sys4;

namespace Ome.Engine.Natives;

/// <summary>A whole-screen transition the native started: when it started and how long it runs, and what the
/// timeline records about it. The input and waits native blocks the engine thread until it is drawn.</summary>
public readonly record struct ScreenTransitionStart(long StartMs, long DurationMs, Dictionary<string, object?> Detail);

/// <summary>How a backbuffer publication lands: over the current pixels or on a clean frame, and whether a retained
/// renderer adds the items to its previous layers (a partial range, or an empty full redraw).</summary>
public readonly record struct BackbufferPublicationPolicy(bool PreserveExistingPixels, bool AppendGpuLayers);

/// <summary>The pending whole-screen transition at one instant: the source and target objects, the progress (0..1) and
/// the overlay colour the target is flattened over. A running pattern reveal carries its <see cref="Pattern"/> and a
/// running mosaic transition sets <see cref="Mosaic"/>, each with the timer <see cref="Periods"/> that have passed; a
/// running tile transition carries its <see cref="Tiles"/> and how many of them show (<see cref="TilesShown"/>). At
/// its end, and when it is forced there, each is the target alone (progress 1).</summary>
public readonly record struct LegacyScreenTransitionSnapshot(
    IReadOnlyList<RenderObject> Source, IReadOnlyList<RenderObject> Target, double Progress, long OverlayRgb,
    SurfacePatternTransitionRequest? Pattern = null, long Periods = 0, bool Mosaic = false,
    LegacyTileReveal? Tiles = null, int TilesShown = 0, long? SourceOverlayRgb = null);

// Publication and the whole-screen transition: what op 0x222 and op 0x20c publish (a render target's captured objects
// and pixels, or the backbuffer's range and whether it keeps its pixels), and the 0x21/0x22/0x24/0x25 family's
// screen transition with its timing. The input and waits native's waits block on them.
public sealed partial class Graphics
{
    // surface slot -> the objects op 0x222/0x20c last published into it; the screen transitions draw from them.
    private readonly Dictionary<int, IReadOnlyList<RenderObject>> _renderTargetSnapshots = new();

    // Scene-lifetime state: op 0x9's reset rebuilds it (engine layering spec §5.1, rule 5).
    private sealed class Scene
    {
        public ScreenTransition? ScreenTransition;
        public RgbaImage? DirectDrawTransitionSource;
        public GfxHandleRange BackbufferRange = GfxHandleRange.All;
        public bool BackbufferPublicationPreservesExistingPixels;
        public bool BackbufferClearPending;
        public int DirectDrawLastWrittenSlot;
        public readonly Dictionary<int, (int X, int Y, int W, int H)> SurfaceClipRects = new();
    }

    private Scene _scene = new();

    // Op 0x252's flags (AGE 4.38D). Native's graphics manager sets the field to 0 when it is built and only the
    // opcode writes it, so the scene reset leaves it.
    private int _presentClear;
    private const int ClearBeforeFrameRender = 1, ClearBeforeRangePresent = 2;

    private readonly List<RenderObject> _terminalSample = new();   // engine thread only: CommitTerminalSample

    // ---- publication (ops 0x222 and 0x20c) ----

    /// <summary>Op 0x222. A selected render target draws the range into its surface at once; the backbuffer records
    /// the range, drawn over the current pixels, and returns true: native ends its scene and presents before the op
    /// returns, so the caller presents.</summary>
    public bool PresentObjectRange(long firstHandle, long count)
    {
        if ((_presentClear & ClearBeforeRangePresent) != 0) ClearRenderTarget();
        if (State.CurrentRenderTargetSlot >= 0)
        {
            PublishObjectRangeToSurface(firstHandle, count);
            return false;
        }
        _scene.BackbufferRange = new GfxHandleRange(firstHandle, count);
        _scene.BackbufferPublicationPreservesExistingPixels = true;
        _timeline?.Event("present-object-range", new() { ["first"] = firstHandle, ["count"] = count });
        return true;
    }

    /// <summary>Op 0x20c. A selected render target draws every visible object into its surface and keeps them as its
    /// captured objects. The backbuffer draws every visible object over the current pixels (gfx_render_frame does not
    /// clear; op 0x20e does), after the queued foreground effects start and complete, and returns true: the caller
    /// presents.</summary>
    public bool PresentFrame()
    {
        if ((_presentClear & ClearBeforeFrameRender) != 0) ClearRenderTarget();
        if (State.CurrentRenderTargetSlot >= 0)
        {
            int slot = State.CurrentRenderTargetSlot;
            var snapshot = State.SnapshotVisibleObjects(_clock.NowMs);
            PublishObjectRangeToSurface(0, long.MaxValue, snapshot);
            _renderTargetSnapshots[slot] = snapshot;
            _timeline?.Event("render-target-snapshot", new()
            {
                ["surface"] = slot, ["objects"] = snapshot.Count,
            });
            return false;
        }
        _scene.BackbufferRange = GfxHandleRange.All;
        _scene.BackbufferPublicationPreservesExistingPixels = true;
        long nowMs = _clock.NowMs;
        int started = State.StartForegroundTransitions(nowMs);
        State.SeedOneShotChannels(nowMs);   // gfx_render_frame samples, so seeds, every visible channel
        int completed = State.CompleteForegroundTransitions(nowMs);
        if (started > 0 || completed > 0)
            _timeline?.State("transition-skip-complete", new()
            {
                ["started"] = started, ["completed"] = completed,
            });
        return true;
    }

    /// <summary>Op 0x252 (AGE 4.38D): whether a present clears its render target to black before it draws, as op
    /// 0x20e does. Bit 0 is the frame render's (gfx_render_frame: op 0x20c, and every frame the engine draws by
    /// itself); bit 1 is a range present's (gfx_present_object_range: op 0x222).</summary>
    public void SetPresentClear(int flags) => _presentClear = flags;

    /// <summary>Re-arms a pending backbuffer clear (e.g. when a GPU resident-miss retry must re-lower a clean frame).</summary>
    public void RestoreBackbufferClearPending() => _scene.BackbufferClearPending = true;

    /// <summary>Native renders the terminal sample in the tick that ends an effect wait, and a render commits every
    /// channel it samples past its end: sample once on the engine thread, so the next burst starts from the committed
    /// endpoints.</summary>
    public void CommitTerminalSample()
    {
        State.SnapshotVisibleObjects(_clock.NowMs, _terminalSample);
        _terminalSample.Clear();
        RequestPresentation();
    }

    /// <summary>The visible objects the backbuffer publishes now, in <paramref name="snapshot"/>, and how they land:
    /// over the current pixels or a clean frame. Taking it consumes a pending op 0x20e clear.</summary>
    public BackbufferPublicationPolicy SnapshotBackbufferObjects(long nowMs, List<RenderObject> snapshot)
    {
        State.SnapshotVisibleObjects(nowMs, snapshot);
        GfxHandleRange range;
        bool preserveExistingPixels;
        range = _scene.BackbufferRange;
        preserveExistingPixels =
            _scene.BackbufferPublicationPreservesExistingPixels && !_scene.BackbufferClearPending
            && (_presentClear & ClearBeforeFrameRender) == 0;
        _scene.BackbufferClearPending = false;
        if (range != GfxHandleRange.All || (snapshot.Count > 0 && snapshot[0].Handle < 0))
        {
            Span<RenderObject> span = CollectionsMarshal.AsSpan(snapshot);
            int write = 0;
            for (int read = 0; read < span.Length; read++)
            {
                if (range.Contains(span[read].Handle))
                {
                    if (write != read) span[write] = span[read];
                    write++;
                }
            }
            if (write < snapshot.Count) snapshot.RemoveRange(write, snapshot.Count - write);
        }
        return ResolveBackbufferPublicationPolicy(preserveExistingPixels, range, snapshot.Count);
    }

    /// <summary>Native preservation is a pixel rule, not a history of layers a retained renderer keeps: a partial
    /// range overlays, a nonempty full redraw replaces the layers, and an empty full redraw leaves them.</summary>
    public static BackbufferPublicationPolicy ResolveBackbufferPublicationPolicy(
        bool preserveExistingPixels, GfxHandleRange range, int visibleObjectCount)
    {
        bool appendGpuLayers = preserveExistingPixels
                               && (range != GfxHandleRange.All || visibleObjectCount == 0);
        return new BackbufferPublicationPolicy(preserveExistingPixels, appendGpuLayers);
    }

    /// <summary>Draw the visible objects of a handle range into a fresh image of surface
    /// <paramref name="targetSlot"/>'s size (the screen's when it has none): a movie mask transition's capture.</summary>
    public RgbaImage CaptureObjectRange(int targetSlot, long firstHandle, int count)
    {
        var dimensions = _slotDims.GetValueOrDefault(targetSlot, (W: _screenWidth, H: _screenHeight));
        int width = System.Math.Max(0, dimensions.W);
        int height = System.Math.Max(0, dimensions.H);
        var captured = new RgbaImage(width, height, AllocatePixelBytes(checked(width * height * 4)));
        DrawObjectRange(captured, State.SnapshotVisibleObjects(_clock.NowMs), firstHandle, System.Math.Max(0, count));
        return captured;
    }

    private void PublishObjectRangeToSurface(long firstHandle, long count, IReadOnlyList<RenderObject>? sampled = null)
    {
        int targetSlot = State.CurrentRenderTargetSlot;
        if (targetSlot < 0 || !_slotDims.TryGetValue(targetSlot, out var dimensions)
            || dimensions.W <= 0 || dimensions.H <= 0)
            return;

        IReadOnlyList<RenderObject> visible = sampled ?? State.SnapshotVisibleObjects(_clock.NowMs);
        // Lower the range first: any object reading from targetSlot calls ResolveSurfaceTexture(targetSlot), which
        // marks targetSlot shared so the acquisition below clones instead of aliasing a source texture in-place.
        List<FrameItem> items = _surfaceCoW.PublishItems;
        items.Clear();
        int rendered;
        RgbaImage destination;
        bool inPlace;
        try
        {
            rendered = LowerPublishedRange(visible, firstHandle, count, dimensions.W, dimensions.H, items,
                                           sceneEffects: true, copyTarget: _alphaRenderTargets.Contains(targetSlot));
            if (_surfaceImages.TryGetValue(targetSlot, out var current))
            {
                if (_surfaceCoW.PrivateSlots.Contains(targetSlot))
                {
                    destination = current;
                    inPlace = true;
                }
                else
                {
                    destination = new RgbaImage(current.Width, current.Height,
                        AcquireCoWBuffer(targetSlot, current, copyPixels: true));
                    inPlace = false;
                }
            }
            else
            {
                destination = new RgbaImage(dimensions.W, dimensions.H,
                    AllocatePixelBytes(checked(dimensions.W * dimensions.H * 4)));
                inPlace = false;
            }
            ReferenceRenderer.DrawItems(destination, items, ResolveColorKeyedImage);
        }
        finally
        {
            items.Clear();
        }
        // Native's frame render and range present draw the 3D effects into the render target too, then step them
        // (display_scene_effects_step_60hz@0x44f6f0), as a frame on the screen does.
        StepSceneEffects(_clock.NowMs);

        CommitWriteTarget(targetSlot, destination, inPlace);
        ReadOnlySpan<RenderObject> visibleSpan = AsRenderObjectSpan(visible);
        int retainedCount = 0;
        for (int i = 0; i < visibleSpan.Length; i++)
        {
            long h = visibleSpan[i].Handle;
            if (h >= firstHandle && h - firstHandle < count) retainedCount++;
        }
        RenderObject[] retained = retainedCount == 0
            ? System.Array.Empty<RenderObject>()
            : new RenderObject[retainedCount];
        if (retainedCount > 0)
        {
            int w = 0;
            for (int i = 0; i < visibleSpan.Length; i++)
            {
                ref readonly RenderObject item = ref visibleSpan[i];
                if (item.Handle >= firstHandle && item.Handle - firstHandle < count)
                    retained[w++] = item;
            }
        }
        _renderTargetSnapshots[targetSlot] = retained;
        _timeline?.Event("render-target-publish", new()
        {
            ["surface"] = targetSlot,
            ["first"] = firstHandle,
            ["count"] = count,
            ["objects"] = retained.Length,
            ["rendered"] = rendered,
        });
    }

    private IReadOnlyList<RenderObject>? RenderTargetSnapshot(int slot)
    {
        if (_renderTargetSnapshots.TryGetValue(slot, out var captured)) return captured;
        if (DrawMode == 0 && slot >= 0)
        {
            if (slot == 0 && SurfacePixels(0) is { Width: > 0, Height: > 0 } primarySnapshot)
            {
                _scene.DirectDrawTransitionSource = primarySnapshot;
                return [BuildDirectDrawRenderObject(DirectDrawTransitionSnapshotSlot,
                                                    primarySnapshot.Width, primarySnapshot.Height)];
            }
            if (TryGetSurfaceSize(slot, out var dim) && dim.W > 0 && dim.H > 0)
                return [BuildDirectDrawRenderObject(slot, dim.W, dim.H)];
        }
        return null;
    }

    // Synthetic handle encoding for DrawMode=0 whole-surface screen transitions (never collides with normal handles).
    private const long DirectDrawSyntheticHandleBase = -10_000_000L;
    // Reserved synthetic slot resolved by ResolveSurfaceTexture to _scene.DirectDrawTransitionSource so
    // SyncDirectDrawPrimaryAfterTransition can update slot 0 via CoW without corrupting an already-captured source.
    private const int DirectDrawTransitionSnapshotSlot = GfxState.SurfaceRecordCount + 1;

    private RenderObject BuildDirectDrawRenderObject(int slot, int width, int height)
        => new(
            Handle: DirectDrawSyntheticHandleBase - slot,
            SurfaceResId: _surfaceResources.GetValueOrDefault(slot, 0),
            ColorKey: -1,
            SrcX: 0, SrcY: 0, W: width, H: height, DstX: 0, DstY: 0,
            Transform: new TransformState(1, 1, 1, 0, 0, 0, 0, 0, 0),
            Rotation: default,
            Alpha: 255, Tint: 0xffffff, TintStrength: 0,
            Blend: BlendKind.Opaque, MultiplyTint: false,
            SourceSlot: slot);

    private void SyncDirectDrawPrimaryAfterTransition(int targetSurface, long fillRgbIfNegative)
    {
        if (DrawMode != 0) return;
        if (targetSurface >= 0 && GetRawDirectDrawSurfacePixels(targetSurface, out _) is { } src)
        {
            if (targetSurface != 0)
                DirectBlitSurfaceRect(targetSurface, 0, 0, 0, src.Width, src.Height, 0, 0, useKey: false);
            _scene.DirectDrawLastWrittenSlot = 0;
        }
        else if (targetSurface < 0 && _screenWidth > 0 && _screenHeight > 0)
        {
            EnsureDirectDrawDestination(0);
            FillSurfaceRect(new SurfaceRectFill(0, 0, 0, _screenWidth, _screenHeight, 255, fillRgbIfNegative));
            _scene.DirectDrawLastWrittenSlot = 0;
        }
    }

    // ---- the whole-screen transition (ops 0x21, 0x22, 0x23, 0x24, 0x25) ----

    /// <summary>Ops 0x21/0x22: fade surface <paramref name="surface"/>'s captured objects from or to black.</summary>
    public ScreenTransitionStart StartSurfaceBlackFade(
        int surface, long intervalArgument, SurfaceBlackFadeDirection direction, bool forceEndpoint)
    {
        long start = _clock.NowMs;
        IReadOnlyList<RenderObject> captured = RenderTargetSnapshot(surface) ?? System.Array.Empty<RenderObject>();
        IReadOnlyList<RenderObject> black = System.Array.Empty<RenderObject>();
        IReadOnlyList<RenderObject> source = direction == SurfaceBlackFadeDirection.FromBlack ? black : captured;
        IReadOnlyList<RenderObject> target = direction == SurfaceBlackFadeDirection.FromBlack ? captured : black;
        SyncDirectDrawPrimaryAfterTransition(direction == SurfaceBlackFadeDirection.FromBlack ? surface : -1, 0);
        return StartScreenTransition(source, target, start, intervalArgument, forceEndpoint, new()
        {
            ["kind"] = "surface-black-fade",
            ["surface"] = surface,
            ["direction"] = direction == SurfaceBlackFadeDirection.FromBlack ? "from-black" : "to-black",
        });
    }

    /// <summary>Op 0x25: crossfade one surface's captured objects into another's (the live objects when the target
    /// has none). A negative target, which the op passes only when it finishes at once, is black: native's
    /// <c>screen_transition_finalize</c> fills scratch surface 0x20 with black for it.</summary>
    public ScreenTransitionStart StartSurfaceCrossfade(
        int sourceSurface, int targetSurface, long intervalArgument, bool forceEndpoint)
    {
        long start = _clock.NowMs;
        IReadOnlyList<RenderObject> source = RenderTargetSnapshot(sourceSurface) ?? System.Array.Empty<RenderObject>();
        IReadOnlyList<RenderObject> target = targetSurface < 0 ? System.Array.Empty<RenderObject>()
            : RenderTargetSnapshot(targetSurface) ?? State.SnapshotVisibleObjects(start);
        SyncDirectDrawPrimaryAfterTransition(targetSurface, 0);
        return StartScreenTransition(source, target, start, intervalArgument, forceEndpoint, new()
        {
            ["kind"] = "surface-crossfade",
            ["source"] = sourceSurface,
            ["target"] = targetSurface,
        });
    }

    /// <summary>Op 0x23: fade surface <paramref name="surface"/>'s captured objects in from white.</summary>
    public ScreenTransitionStart StartSurfaceFadeInFromWhite(int surface, long intervalArgument, bool forceEndpoint)
    {
        long start = _clock.NowMs;
        IReadOnlyList<RenderObject> captured = RenderTargetSnapshot(surface) ?? System.Array.Empty<RenderObject>();
        SyncDirectDrawPrimaryAfterTransition(surface, 0xffffff);
        return StartScreenTransition(
            System.Array.Empty<RenderObject>(), captured, start, intervalArgument, forceEndpoint,
            new()
            {
                ["kind"] = "surface-white-fade",
                ["surface"] = surface,
                ["direction"] = "from-white",
            }, overlayRgb: 0, sourceOverlayRgb: 0xffffff);
    }

    /// <summary>The white fade: surface <paramref name="surface"/>'s captured objects fade to white.</summary>
    public ScreenTransitionStart StartSurfaceWhiteFade(int surface, long intervalArgument, bool forceEndpoint)
    {
        long start = _clock.NowMs;
        IReadOnlyList<RenderObject> captured = RenderTargetSnapshot(surface) ?? System.Array.Empty<RenderObject>();
        SyncDirectDrawPrimaryAfterTransition(-1, 0xffffff);
        return StartScreenTransition(
            captured, System.Array.Empty<RenderObject>(), start, intervalArgument, forceEndpoint,
            new()
            {
                ["kind"] = "surface-white-fade",
                ["surface"] = surface,
                ["direction"] = "to-white",
            }, overlayRgb: 0xffffff);
    }

    /// <summary>Ops 0x26, 0x27 and 0x28: reveal a surface's captured objects over the live ones in the pattern's
    /// rectangles (<see cref="LegacyPatternReveal"/>). A negative surface, which the ops pass only when they finish at
    /// once, is black: native's <c>screen_transition_finalize</c> fills scratch surface 0x20 with black for it.</summary>
    public ScreenTransitionStart StartSurfacePatternReveal(SurfacePatternTransitionRequest request, bool forceEndpoint)
    {
        long start = _clock.NowMs;
        IReadOnlyList<RenderObject> source = DrawMode == 0
            ? RenderTargetSnapshot(0) ?? State.SnapshotVisibleObjects(start)
            : State.SnapshotVisibleObjects(start);
        IReadOnlyList<RenderObject> target = request.Surface < 0 ? System.Array.Empty<RenderObject>()
            : RenderTargetSnapshot(request.Surface) ?? State.SnapshotVisibleObjects(start);
        SyncDirectDrawPrimaryAfterTransition(request.Surface, 0);
        long duration = LegacyScreenTransitionTiming.PatternDurationMilliseconds(
            _screenWidth, _screenHeight, request.IntervalMilliseconds, request.Divisions, request.Mode);
        return StartScreenTransition(source, target, start, request.IntervalMilliseconds,
            forceEndpoint || duration == 0, new()
            {
                ["kind"] = "surface-pattern-reveal",
                ["surface"] = request.Surface,
                ["divisions"] = request.Divisions,
                ["mode"] = (int)request.Mode,
            }, durationOverride: duration, pattern: request,
            periodMs: LegacyScreenTransitionTiming.PatternPeriodMilliseconds(request.IntervalMilliseconds));
    }

    /// <summary>
    /// Op 0x2b: show a surface's captured objects (the live ones when it has none) over the live ones a tile at a time,
    /// <see cref="SurfaceTileTransitionRequest.Step"/> tiles a period in the order the game's generator gives
    /// (<see cref="LegacyTileReveal"/>), which is drawn here unless the op finishes at once. A negative surface, which
    /// the op passes only when it finishes at once, is black. The surfaces the transition leaves are left so here, as
    /// it starts (<see cref="LeaveTileTransitionSurfaces"/>).
    /// </summary>
    public ScreenTransitionStart StartSurfaceTileReveal(SurfaceTileTransitionRequest request, bool forceEndpoint)
    {
        long start = _clock.NowMs;
        IReadOnlyList<RenderObject> source = DrawMode == 0
            ? RenderTargetSnapshot(0) ?? State.SnapshotVisibleObjects(start)
            : State.SnapshotVisibleObjects(start);
        IReadOnlyList<RenderObject> target = request.Surface < 0 ? System.Array.Empty<RenderObject>()
            : RenderTargetSnapshot(request.Surface) ?? State.SnapshotVisibleObjects(start);
        LegacyTileReveal? tiles = null;
        long period = LegacyScreenTransitionTiming.PatternPeriodMilliseconds(request.IntervalMilliseconds);
        long duration = 0;
        if (!forceEndpoint)
        {
            tiles = LegacyTileReveal.Plan(_screenWidth, _screenHeight, request.Tile, request.Step, request.Style,
                                          GameRandom);
            duration = System.Math.Clamp(tiles.FinishPeriods(0) * period, 1, 60_000);
            LeaveTileTransitionSurfaces(request.Surface);
        }
        SyncDirectDrawPrimaryAfterTransition(request.Surface, 0);
        return StartScreenTransition(source, target, start, request.IntervalMilliseconds, forceEndpoint, new()
        {
            ["kind"] = "surface-tile-reveal",
            ["surface"] = request.Surface,
            ["tile"] = request.Tile,
            ["step"] = request.Step,
            ["style"] = request.Style,
            ["tiles"] = tiles?.Tiles.Count ?? 0,
        }, durationOverride: duration, periodMs: period, tiles: tiles);
    }

    /// <summary>Op 0x36: the source surface's captured objects break up into growing blocks, then the target's (the
    /// live objects when it has none) come back out of shrinking ones (<see
    /// cref="LegacyScreenTransitionTiming.MosaicAt"/>). A negative target, which the op passes only when it finishes
    /// at once, is black.</summary>
    public ScreenTransitionStart StartSurfaceMosaic(
        int sourceSurface, int targetSurface, long intervalMilliseconds, bool forceEndpoint)
    {
        long start = _clock.NowMs;
        IReadOnlyList<RenderObject> source = RenderTargetSnapshot(sourceSurface) ?? System.Array.Empty<RenderObject>();
        IReadOnlyList<RenderObject> target = targetSurface < 0 ? System.Array.Empty<RenderObject>()
            : RenderTargetSnapshot(targetSurface) ?? State.SnapshotVisibleObjects(start);
        SyncDirectDrawPrimaryAfterTransition(targetSurface, 0);
        return StartScreenTransition(source, target, start, intervalMilliseconds, forceEndpoint, new()
        {
            ["kind"] = "surface-mosaic",
            ["source"] = sourceSurface,
            ["target"] = targetSurface,
        }, durationOverride: LegacyScreenTransitionTiming.MosaicDurationMilliseconds(intervalMilliseconds),
            periodMs: LegacyScreenTransitionTiming.PatternPeriodMilliseconds(intervalMilliseconds), mosaic: true);
    }

    // The native 0x21/0x22/0x25 family advances an 8-bit alpha accumulator. Values <=64 use the operand as the timer
    // interval and step alpha by sixteen; larger values divide the interval by sixteen and step alpha by one. This
    // reproduces its blocking wall-clock duration.
    private ScreenTransitionStart StartScreenTransition(
        IReadOnlyList<RenderObject> source, IReadOnlyList<RenderObject> target,
        long start, long intervalArgument, bool forceEndpoint,
        Dictionary<string, object?> detail, long overlayRgb = 0, long? durationOverride = null,
        SurfacePatternTransitionRequest? pattern = null, long periodMs = 1, bool mosaic = false,
        LegacyTileReveal? tiles = null, long? sourceOverlayRgb = null)
    {
        long duration = durationOverride ?? LegacyScreenTransitionTiming.DurationMilliseconds(intervalArgument);
        _scene.ScreenTransition = new ScreenTransition(source, target, start, duration, overlayRgb, sourceOverlayRgb)
        {
            Forced = forceEndpoint,
            Pattern = pattern,
            PeriodMs = System.Math.Max(1, periodMs),
            Mosaic = mosaic,
            Tiles = tiles,
        };
        RequestPresentation();
        detail["interval_argument"] = intervalArgument;
        detail["duration_ms"] = duration;
        detail["source_objects"] = source.Count;
        detail["target_objects"] = target.Count;
        detail["forced"] = forceEndpoint;
        return new ScreenTransitionStart(start, duration, detail);
    }

    /// <summary>A screen transition is pending: running, or forced and not yet drawn.</summary>
    public bool ScreenTransitionPending
    {
        get { return _scene.ScreenTransition != null; }
    }

    /// <summary>The screen transition has nothing left to run at <paramref name="nowMs"/> (none, forced, or past its
    /// end).</summary>
    public bool ScreenTransitionDue(long nowMs)
    {
        return _scene.ScreenTransition == null || _scene.ScreenTransition.Forced
            || nowMs - _scene.ScreenTransition.StartMs >= _scene.ScreenTransition.DurationMs;
    }

    /// <summary>When the screen transition has nothing left to run, on the engine clock; null when there is
    /// none.</summary>
    public long? ScreenTransitionDueAtMs
        => _scene.ScreenTransition is { } transition ? transition.StartMs + transition.DurationMs : null;

    /// <summary>Force the pending screen transition to its endpoint; false when there is none.</summary>
    public bool ForceScreenTransition()
    {
        if (_scene.ScreenTransition == null) return false;
        _scene.ScreenTransition.Forced = true;
        return true;
    }

    /// <summary>
    /// An effect skip (action 4 while the transition polls input): native's service runs its tick with
    /// <see cref="LegacyTileReveal.SkipPeriods"/>, which takes every transition but the tile transition to its
    /// endpoint. The tile transition's tick copies <see cref="LegacyTileReveal.SkipTiles"/> more tiles and finishes
    /// only when they reach past the last one. False when there is no transition or the skip copies nothing.
    /// </summary>
    public bool SkipScreenTransition()
    {
        if (_scene.ScreenTransition is not { Tiles: { } tiles } transition || transition.Forced)
            return ForceScreenTransition();
        int count = tiles.SkipTiles;
        if (count <= 0) return false;
        long periods = System.Math.Max(0, _clock.NowMs - transition.StartMs) / transition.PeriodMs;
        int shown = tiles.Shown(periods, transition.SkippedTiles);
        if (count > tiles.Tiles.Count - shown) return ForceScreenTransition();
        transition.SkippedTiles += count;
        transition.DurationMs = System.Math.Clamp(
            tiles.FinishPeriods(transition.SkippedTiles) * transition.PeriodMs, 1, 60_000);
        RequestPresentation();
        return true;
    }

    /// <summary>The pending screen transition at <paramref name="nowMs"/>. A forced (completed) one is handed out
    /// once: its terminal frame is drawn by this caller, so only the path that draws calls this.</summary>
    public bool TrySnapshotScreenTransition(long nowMs, out LegacyScreenTransitionSnapshot snapshot)
    {
        if (_scene.ScreenTransition == null)
        {
            _scene.DirectDrawTransitionSource = null;
            snapshot = default;
            return false;
        }
        ScreenTransition transition = _scene.ScreenTransition;
        long elapsed = System.Math.Max(0, nowMs - transition.StartMs);
        double progress = transition.Forced ? 1.0
            : System.Math.Clamp(elapsed / (double)transition.DurationMs, 0.0, 1.0);
        // A pattern, a mosaic or the tiles count the timer's periods while they run. At the end, natural or forced,
        // native's last tick and screen_transition_finalize show the target alone.
        bool counting = !transition.Forced && elapsed < transition.DurationMs;
        long periods = counting ? elapsed / transition.PeriodMs : 0;
        snapshot = new LegacyScreenTransitionSnapshot(
            transition.Source, transition.Target, progress, transition.OverlayRgb,
            counting ? transition.Pattern : null, periods, counting && transition.Mosaic,
            counting ? transition.Tiles : null,
            counting && transition.Tiles is { } tiles ? tiles.Shown(periods, transition.SkippedTiles) : 0,
            transition.SourceOverlayRgb);
        if (transition.Forced) _scene.ScreenTransition = null;
        return true;
    }

    /// <summary>scene_context_init_reset: the backbuffer publishes everything again over a clean frame, and a pending
    /// screen transition goes. A render target's captured objects stay with its surface.</summary>
    public void ResetScene()
    {
        _scene = new();
        InvalidateLoweredPrefixCache();
        if (_drawMode == 0) EnsureDirectDrawSystemSurfaces();
        RequestPresentation();
    }

    private sealed class ScreenTransition
    {
        public IReadOnlyList<RenderObject> Source { get; }
        public IReadOnlyList<RenderObject> Target { get; }
        public long StartMs { get; }
        public long DurationMs { get; set; }                             // a tile skip brings the end nearer
        public long OverlayRgb { get; }
        public long? SourceOverlayRgb { get; }
        public bool Forced { get; set; }
        public SurfacePatternTransitionRequest? Pattern { get; init; }   // ops 0x26 to 0x28
        public bool Mosaic { get; init; }                                // op 0x36
        public LegacyTileReveal? Tiles { get; init; }                    // op 0x2b
        public long SkippedTiles { get; set; }                           // the tiles effect skips added
        public long PeriodMs { get; init; } = 1;                         // the interval timer's period for those three

        public ScreenTransition(IReadOnlyList<RenderObject> source, IReadOnlyList<RenderObject> target,
                                long startMs, long durationMs, long overlayRgb, long? sourceOverlayRgb = null)
        {
            Source = source;
            Target = target;
            StartMs = startMs;
            DurationMs = durationMs;
            OverlayRgb = overlayRgb;
            SourceOverlayRgb = sourceOverlayRgb;
        }
    }
}
