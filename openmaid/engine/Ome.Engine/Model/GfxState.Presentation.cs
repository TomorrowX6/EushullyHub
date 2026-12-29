using System.Linq;
using System.Runtime.InteropServices;

namespace Ome.Engine.Model;

public sealed partial class GfxState
{
    private sealed class SurfaceTransition
    {
        public long CommandKey, RangeAStart, RangeBStart, DelayMs, DurationMs;
        public int TargetSlot, RangeACount, RangeBCount;
        public long StartMs = -1;
        public bool Forced;
    }
    private sealed class PatternedSurfaceTransition
    {
        public long CommandKey, RangeAStart, RangeBStart, DelayMs, DurationMs;
        public int TargetSlot, RangeACount, RangeBCount, PatternThickness;
        public SurfacePatternTransitionMode Mode;
        public long StartMs = -1;
        public bool Forced;
    }
    private sealed class MovieMaskTransition
    {
        public required MovieMaskTransitionRequest Request;
        public bool Completed;
    }
    private sealed class RadialBlurRangeTransition
    {
        public long CommandKey, RangeStart, DelayMs, DurationMs;
        public int TargetSlot, RangeCount;
        public double StartCenterX, StartCenterY, StartLength;
        public double EndCenterX, EndCenterY, EndLength;
        public long StartMs = -1;
        public bool Forced;
    }
    private sealed class DirectionalBlurRangeTransition
    {
        public long CommandKey, RangeStart, DelayMs, DurationMs;
        public int TargetSlot, RangeCount;
        public double StartLength, StartAngleDegrees;
        public double EndLength, EndAngleDegrees;
        public long StartMs = -1;
        public bool Forced;
    }


    /// <summary>Op 0x223: queue a type-0 timed alpha transition into a target surface slot.</summary>
    public void QueueSurfaceAlphaTransition(long commandKey, int targetSlot,
        long rangeAStart, int rangeACount, long rangeBStart, int rangeBCount,
        long delayMs, long durationMs)
    {
        _scene.SurfaceTransitions[targetSlot] = new SurfaceTransition
        {
            CommandKey = commandKey, TargetSlot = targetSlot,
            RangeAStart = rangeAStart, RangeACount = System.Math.Max(0, rangeACount),
            RangeBStart = rangeBStart, RangeBCount = System.Math.Max(0, rangeBCount),
            DelayMs = System.Math.Max(0, delayMs), DurationMs = System.Math.Max(0, durationMs),
        };
        MarkRetainedMutation();
    }

    /// <summary>Op 0x24f: queue the type-2 patterned replacement of one retained range by another.
    /// Native uses the command object's rectangle as its clipping bounds and quantizes the wipe by
    /// <paramref name="patternThickness"/>.</summary>
    public void QueuePatternedSurfaceTransition(long commandKey, int targetSlot,
        long rangeAStart, int rangeACount, long rangeBStart, int rangeBCount,
        int mode, int patternThickness, long delayMs, long durationMs)
    {
        if (patternThickness > 0 && (mode < 0 || mode > 11)) return;
        if (patternThickness < 1)
        {
            patternThickness = 1;
            mode = -1;
            delayMs = 0;
            durationMs = 0;
        }
        _scene.PatternedSurfaceTransitions[commandKey] = new PatternedSurfaceTransition
        {
            CommandKey = commandKey,
            TargetSlot = targetSlot,
            RangeAStart = rangeAStart,
            RangeACount = System.Math.Max(0, rangeACount),
            RangeBStart = rangeBStart,
            RangeBCount = System.Math.Max(0, rangeBCount),
            Mode = (SurfacePatternTransitionMode)mode,
            PatternThickness = patternThickness,
            DelayMs = System.Math.Max(0, delayMs),
            DurationMs = System.Math.Max(0, durationMs),
        };
        MarkRetainedMutation();
    }

    /// <summary>
    /// Op 0x225: erase queued transition commands by their command handle. Native keeps the surface alpha, patterned
    /// surface and blur range transitions in one map keyed by that handle (the graphics manager's +0x418, the map op
    /// 0x224 clears): a count above 1 erases the keys from <paramref name="first"/> up to, not including,
    /// <paramref name="first"/> + count, and any other count erases the one key <paramref name="first"/>.
    /// </summary>
    public void EraseTransitionCommands(long first, long count)
    {
        long end = count > 1 ? unchecked(first + count) : first + 1;
        bool Erased(long key) => key >= first && key < end;
        int removed = 0;
        foreach (int slot in _scene.SurfaceTransitions.Where(pair => Erased(pair.Value.CommandKey))
                     .Select(pair => pair.Key).ToArray())
            removed += _scene.SurfaceTransitions.Remove(slot) ? 1 : 0;
        foreach (long key in _scene.PatternedSurfaceTransitions.Keys.Where(Erased).ToArray())
            removed += _scene.PatternedSurfaceTransitions.Remove(key) ? 1 : 0;
        foreach (long key in _scene.RadialBlurTransitions.Keys.Where(Erased).ToArray())
            removed += _scene.RadialBlurTransitions.Remove(key) ? 1 : 0;
        foreach (long key in _scene.DirectionalBlurTransitions.Keys.Where(Erased).ToArray())
            removed += _scene.DirectionalBlurTransitions.Remove(key) ? 1 : 0;
        if (removed > 0) MarkRetainedMutation();
    }

    /// <summary>Op 0x224: clear all queued transition commands (surface alpha, patterned surface, radial/directional blur).</summary>
    public void ClearTransitionCommands()
    {
        bool hadAny = _scene.SurfaceTransitions.Count > 0
                      || _scene.PatternedSurfaceTransitions.Count > 0
                      || _scene.RadialBlurTransitions.Count > 0
                      || _scene.DirectionalBlurTransitions.Count > 0;
        if (!hadAny) return;
        _scene.SurfaceTransitions.Clear();
        _scene.PatternedSurfaceTransitions.Clear();
        _scene.RadialBlurTransitions.Clear();
        _scene.DirectionalBlurTransitions.Clear();
        MarkRetainedMutation();
    }

    public void QueueMovieMaskTransition(MovieMaskTransitionRequest request)
    {
        _scene.MovieMaskTransitions[request.SurfaceSlot] = new MovieMaskTransition
        {
            Request = request with
            {
                SourceRangeCount = System.Math.Max(0, request.SourceRangeCount),
                Width = System.Math.Max(0, request.Width),
                Height = System.Math.Max(0, request.Height),
                StartDelayMs = System.Math.Max(0, request.StartDelayMs),
                DurationMs = System.Math.Max(0, request.DurationMs),
            },
        };
        MarkRetainedMutation();
    }

    /// <summary>SYS4433 op 0x251: replace the command handle with a delayed radial-blur post-effect
    /// over a contiguous retained-object range.</summary>
    public void QueueRadialBlurRangeTransition(
        long commandKey, int targetSlot, long rangeStart, int rangeCount,
        double startLength, double startCenterX, double startCenterY,
        double endLength, double endCenterX, double endCenterY,
        long delayMs, long durationMs)
    {
        // Native replaces any ordinary map entry at this key with the special command record. Keep a
        // visible placeholder in the projected model so the compositor encounters the effect at the
        // same handle-ordered z position even when the script did not bind a draw object first.
        GfxObject command = GetOrCreate(commandKey);
        command.SourceSlot = targetSlot;
        command.Visible = true;
        _scene.DirectionalBlurTransitions.Remove(commandKey);
        _scene.RadialBlurTransitions[commandKey] = new RadialBlurRangeTransition
        {
            CommandKey = commandKey,
            TargetSlot = targetSlot,
            RangeStart = rangeStart,
            RangeCount = System.Math.Max(0, rangeCount),
            StartLength = startLength,
            StartCenterX = startCenterX,
            StartCenterY = startCenterY,
            EndLength = endLength,
            EndCenterX = endCenterX,
            EndCenterY = endCenterY,
            DelayMs = System.Math.Max(0, delayMs),
            DurationMs = System.Math.Max(0, durationMs),
        };
        MarkRetainedMutation();
    }

    /// <summary>SYS4433 op 0x250: replace the command handle with a delayed directional-blur
    /// post-effect over a contiguous retained-object range.</summary>
    public void QueueDirectionalBlurRangeTransition(
        long commandKey, int targetSlot, long rangeStart, int rangeCount,
        double startLength, double startAngleDegrees,
        double endLength, double endAngleDegrees,
        long delayMs, long durationMs)
    {
        GfxObject command = GetOrCreate(commandKey);
        command.SourceSlot = targetSlot;
        command.Visible = true;
        _scene.RadialBlurTransitions.Remove(commandKey);
        _scene.DirectionalBlurTransitions[commandKey] = new DirectionalBlurRangeTransition
        {
            CommandKey = commandKey,
            TargetSlot = targetSlot,
            RangeStart = rangeStart,
            RangeCount = System.Math.Max(0, rangeCount),
            StartLength = startLength,
            StartAngleDegrees = startAngleDegrees,
            EndLength = endLength,
            EndAngleDegrees = endAngleDegrees,
            DelayMs = System.Math.Max(0, delayMs),
            DurationMs = System.Math.Max(0, durationMs),
        };
        MarkRetainedMutation();
    }

    public bool CompleteMovieMaskTransition(int surfaceSlot)
    {
        if (!_scene.MovieMaskTransitions.TryGetValue(surfaceSlot, out var transition)
            || transition.Completed)
            return false;
        transition.Completed = true;
        MarkRetainedMutation();
        return true;
    }

    public IReadOnlyList<MovieMaskTransitionState> SnapshotMovieMaskTransitions()
    {
        return _scene.MovieMaskTransitions.Values
            .Select(t => new MovieMaskTransitionState(t.Request, t.Completed)).ToList();
    }

    /// <summary>Start every pending foreground transition at the native present boundary.</summary>
    public int StartForegroundTransitions(long nowMs)
    {
        int started = 0;
        foreach (var t in _scene.SurfaceTransitions.Values)
            if (t.StartMs < 0) { t.StartMs = nowMs; started++; }
        foreach (var t in _scene.PatternedSurfaceTransitions.Values)
            if (t.StartMs < 0) { t.StartMs = nowMs; started++; }
        foreach (var t in _scene.RadialBlurTransitions.Values)
            if (t.StartMs < 0) { t.StartMs = nowMs; started++; }
        foreach (var t in _scene.DirectionalBlurTransitions.Values)
            if (t.StartMs < 0) { t.StartMs = nowMs; started++; }
        if (started > 0) _scene.SnapshotCacheGen = -1;
        return started;
    }

    /// <summary>Stamp the one-shot channels that no frame has sampled yet. Native seeds a channel's start from the
    /// frame time of its first sample (gfx_object_anim_interpolate@0x473ed0). Op 0x21c's service renders on its first
    /// tick and op 0x20c renders at once, so a channel starts with them. The compositor samples only at its next
    /// frame, so the host stamps them when the op runs. Visible objects only: gfx_render_frame samples only
    /// those.</summary>
    private void EnsureObjectAnimationSummary()
    {
        if (_scene.AnimSummaryGeneration == _scene.AnimMutationGen) return;
        _scene.AnimSummaryGeneration = _scene.AnimMutationGen;
        _scene.ActiveContinuousObjects.Clear();
        _scene.ActiveOneShotObjects.Clear();
        _scene.ActiveSrcAnimObjects.Clear();
        if (_scene.Objects.Count == 0) return;
        foreach (GfxObject o in _scene.Objects.Values)
        {
            if (!o.Visible) continue;
            bool hasOneShot = o.OneShotColorEnabled || o.ScaleEnabled || o.RotationChannelEnabled
                              || o.TranslationEnabled || o.SrcOneShotEnabled;
            if (hasOneShot)
                _scene.ActiveOneShotObjects.Add(o);
            if (hasOneShot
                || (o.ColorAnim && o.ColorPeriod > 0)
                || (o.ScaleCycleEnabled && o.ScaleCyclePeriodMs > 0)
                || (o.RotationEnabled && o.RotationPeriodMs > 0)
                || (o.TranslationCycleEnabled && o.TranslationCyclePeriodMs > 0))
            {
                _scene.ActiveContinuousObjects.Add(o);
            }
            if (o.SrcAnim && o.SrcPeriod > 0 && o.SrcFrameCount >= 1)
            {
                _scene.ActiveSrcAnimObjects.Add(o);
            }
        }
    }

    public int SeedOneShotChannels(long nowMs)
    {
        int seeded = 0;
        // Native gfx_range_transform_sample_frame always ticks armed range-transform channels even when
        // RangeTransformCount == 0 (e.g. bg0 SC0230.BIN G0237 / SC0190.BIN G0196 screen-shake beats without op 0x229).
        {
            var r = _scene.RangeTransform;
            if ((r.ScaleEnabled || r.RotationChannelEnabled || r.TranslationEnabled) && r.OneShotStartMs < 0)
            {
                r.OneShotStartMs = nowMs;
                seeded++;
            }
        }
        EnsureObjectAnimationSummary();
        List<GfxObject> oneShots = _scene.ActiveOneShotObjects;
        for (int i = 0; i < oneShots.Count; i++)
        {
            GfxObject o = oneShots[i];
            if (!o.Visible || o.OneShotStartMs >= 0) continue;
            if (!(o.OneShotColorEnabled || o.ScaleEnabled || o.RotationChannelEnabled || o.TranslationEnabled
                  || o.SrcOneShotEnabled)) continue;
            o.OneShotStartMs = nowMs;
            seeded++;
        }
        foreach (GfxPolygon polygon in _scene.Polygons.Values)
        {
            // A polygon's fade starts at the frame time of its first draw too (gfx_render_polygon).
            if (!polygon.Made || !polygon.FadeEnabled || polygon.FadeStartMs >= 0) continue;
            polygon.FadeStartMs = nowMs;
            seeded++;
        }
        if (seeded > 0) _scene.SnapshotCacheGen = -1;
        return seeded;
    }

    private bool HasActiveSurfaceTransition(long nowMs)
    {
        if (_scene.SurfaceTransitions.Count == 0) return false;
        foreach (SurfaceTransition t in _scene.SurfaceTransitions.Values)
            if (TransitionProgress(t, nowMs) < 1.0) return true;
        return false;
    }

    private bool HasActivePatternedTransition(long nowMs)
    {
        if (_scene.PatternedSurfaceTransitions.Count == 0) return false;
        foreach (PatternedSurfaceTransition t in _scene.PatternedSurfaceTransitions.Values)
            if (TransitionProgress(t, nowMs) < 1.0) return true;
        return false;
    }

    private bool HasActiveRadialBlurTransition(long nowMs)
    {
        if (_scene.RadialBlurTransitions.Count == 0) return false;
        foreach (RadialBlurRangeTransition t in _scene.RadialBlurTransitions.Values)
            if (TransitionProgress(t, nowMs) < 1.0) return true;
        return false;
    }

    private bool HasActiveDirectionalBlurTransition(long nowMs)
    {
        if (_scene.DirectionalBlurTransitions.Count == 0) return false;
        foreach (DirectionalBlurRangeTransition t in _scene.DirectionalBlurTransitions.Values)
            if (TransitionProgress(t, nowMs) < 1.0) return true;
        return false;
    }

    private bool HasIncompleteMovieMaskTransition()
    {
        if (_scene.MovieMaskTransitions.Count == 0) return false;
        foreach (MovieMaskTransition t in _scene.MovieMaskTransitions.Values)
            if (!t.Completed) return true;
        return false;
    }

    public bool HasActiveForegroundTransitions(long nowMs)
    {
        return HasActiveSurfaceTransition(nowMs)
               || HasActivePatternedTransition(nowMs)
               || HasActiveRadialBlurTransition(nowMs)
               || HasActiveDirectionalBlurTransition(nowMs)
               || HasIncompleteMovieMaskTransition();
    }

    /// <summary>Native op 0x21c keeps presenting until both queued surface commands and finite one-shot
    /// object channels have completed. Ambient cyclic/spritesheet/color pulses are deliberately excluded.
    /// <para>A channel's enable bit clears when a render samples it past its end. Native's run-state-0x400
    /// service renders every tick, so its wait ends on the tick its last channel does. The port renders once a
    /// frame, so a seeded channel counts as finished once <paramref name="nowMs"/> passes its end, and the next
    /// render commits it (docs/engine-re.md, "Service waits end on the engine clock").</para></summary>
    public bool HasActiveTimedPresentation(long nowMs)
    {
        if (HasActiveForegroundTransitions(nowMs) || HasRunningChannels(_scene.RangeTransform, nowMs))
            return true;
        EnsureObjectAnimationSummary();
        List<GfxObject> oneShots = _scene.ActiveOneShotObjects;
        for (int i = 0; i < oneShots.Count; i++)
        {
            GfxObject o = oneShots[i];
            if (o.Visible && (o.OneShotAnimationControlFlags & 1) == 0 && HasRunningChannels(o, nowMs))
                return true;
        }
        // A running polygon fade sets the flag the service polls (manager +0xb594), as a channel does.
        if (_scene.Polygons.Count > 0)
        {
            foreach (GfxPolygon polygon in _scene.Polygons.Values)
                if (PolygonFadeRunning(polygon, nowMs)) return true;
        }
        // So does a drawn Live2D record's timed translation (4.60B's +0xb5b4).
        return Live2DTimedTransformRunning(nowMs);
    }

    /// <summary>Whether anything finite still animates at <paramref name="nowMs"/>: what
    /// <see cref="HasActiveTimedPresentation"/> waits for, or a visible object's one-shot channels that op 0x242 detached
    /// from it. Those are finite too (native clears the bit once none remains), and the screen changes until they end.
    /// The game driver's settle waits for this, as it waits on native AGE for the screen to stop changing.</summary>
    public bool HasRunningFiniteAnimation(long nowMs)
    {
        if (HasActiveTimedPresentation(nowMs)) return true;
        EnsureObjectAnimationSummary();
        List<GfxObject> oneShots = _scene.ActiveOneShotObjects;
        for (int i = 0; i < oneShots.Count; i++)
        {
            GfxObject o = oneShots[i];
            if (o.Visible && HasRunningChannels(o, nowMs)) return true;
        }
        return false;
    }

    /// <summary>Whether a finite one-shot channel is still running at <paramref name="nowMs"/>: enabled and either
    /// not yet seeded by a render or short of its end, as the samplers judge it.</summary>
    private static bool HasRunningChannels(GfxObject o, long nowMs)
    {
        long start = o.OneShotStartMs;
        return Running(o.OneShotColorEnabled, o.ColorDelayMs, o.ColorDurationMs)
               || Running(o.ScaleEnabled, o.ScaleDelayMs, o.ScaleDurationMs)
               || Running(o.RotationChannelEnabled, o.RotationDelayMs, o.RotationDurationMs)
               || Running(o.TranslationEnabled, o.TranslationDelayMs, o.TranslationDurationMs)
               || Running(o.SrcOneShotEnabled, o.SrcDelayMs, o.SrcDurationMs);

        bool Running(bool enabled, long delayMs, long durationMs)
            => enabled && (start < 0 || (durationMs > 0 && nowMs - start - delayMs < durationMs));
    }

    /// <summary>Observe-only state for a runtime stall capture. It identifies the exact finite channels
    /// which can keep the host's op-0x21c presentation wait active.</summary>
    public GfxDiagnosticSnapshot CaptureDiagnosticSnapshot(long nowMs)
    {
        BlockingGfxObjectDiagnostic? range = HasBlockingChannels(_scene.RangeTransform)
            ? DescribeBlockingObject(-1, _scene.RangeTransform)
            : null;
        var objects = _scene.Objects
            .Where(pair => pair.Value.Visible
                && (pair.Value.OneShotAnimationControlFlags & 1) == 0
                && HasBlockingChannels(pair.Value))
            .OrderBy(pair => pair.Key)
            .Select(pair => DescribeBlockingObject(pair.Key, pair.Value))
            .ToArray();
        return new GfxDiagnosticSnapshot(
            nowMs,
            _scene.SurfaceTransitions.Values.Any(t => TransitionProgress(t, nowMs) < 1.0)
                || _scene.PatternedSurfaceTransitions.Values.Any(t => TransitionProgress(t, nowMs) < 1.0)
                || _scene.RadialBlurTransitions.Values.Any(t => TransitionProgress(t, nowMs) < 1.0)
                || _scene.DirectionalBlurTransitions.Values.Any(t => TransitionProgress(t, nowMs) < 1.0)
                || _scene.MovieMaskTransitions.Values.Any(t => !t.Completed)
                || range != null || objects.Length != 0,
            _scene.Objects.Count,
            _scene.Objects.Values.Count(o => o.Visible),
            _scene.SurfaceTransitions.Values.Count(t => TransitionProgress(t, nowMs) < 1.0)
                + _scene.PatternedSurfaceTransitions.Values.Count(t => TransitionProgress(t, nowMs) < 1.0)
                + _scene.RadialBlurTransitions.Values.Count(t => TransitionProgress(t, nowMs) < 1.0)
                + _scene.DirectionalBlurTransitions.Values.Count(t => TransitionProgress(t, nowMs) < 1.0)
                + _scene.MovieMaskTransitions.Values.Count(t => !t.Completed),
            AnimationServiceFlags,
            AnimClockDurationTicks,
            AnimClockGeneration,
            PreviousFrameTimeMilliseconds,
            CurrentFrameTimeMilliseconds,
            _scene.RangeTransformFirst,
            _scene.RangeTransformCount,
            range,
            objects);
    }

    private static bool HasBlockingChannels(GfxObject o)
        => o.OneShotColorEnabled || o.ScaleEnabled || o.RotationChannelEnabled || o.TranslationEnabled ||
           o.SrcOneShotEnabled;

    private static BlockingGfxObjectDiagnostic DescribeBlockingObject(long handle, GfxObject o)
        => new(handle, o.SourceSlot, o.OneShotStartMs, o.OneShotAnimationControlFlags,
            o.OneShotColorEnabled, o.ColorDelayMs, o.ColorDurationMs,
            o.ScaleEnabled, o.ScaleDelayMs, o.ScaleDurationMs,
            o.RotationChannelEnabled, o.RotationDelayMs, o.RotationDurationMs,
            o.TranslationEnabled, o.TranslationDelayMs, o.TranslationDurationMs);


    /// <summary>Whether sampling the retained scene at a later frame can change its pixels without another
    /// VM mutation. Includes finite presentation work plus the ambient channels that may remain active while
    /// the interpreter is parked at an input wait. Static waits themselves are deliberately not animation.</summary>
    public bool HasActiveVisualPresentation(long nowMs)
    {
        if (HasActiveForegroundTransitions(nowMs) ||
            _scene.RangeTransform.ScaleEnabled || _scene.RangeTransform.RotationChannelEnabled ||
            _scene.RangeTransform.TranslationEnabled)
            return true;
        EnsureObjectAnimationSummary();
        List<GfxObject> continuousObjects = _scene.ActiveContinuousObjects;
        for (int i = 0; i < continuousObjects.Count; i++)
        {
            GfxObject o = continuousObjects[i];
            if (o.Visible &&
                (o.OneShotColorEnabled || o.ScaleEnabled || o.RotationChannelEnabled ||
                 o.TranslationEnabled || o.SrcOneShotEnabled ||
                 (o.ColorAnim && o.ColorPeriod > 0) ||
                 (o.ScaleCycleEnabled && o.ScaleCyclePeriodMs > 0) ||
                 (o.RotationEnabled && o.RotationPeriodMs > 0) ||
                 (o.TranslationCycleEnabled && o.TranslationCyclePeriodMs > 0)))
                return true;
        }
        List<GfxObject> srcAnims = _scene.ActiveSrcAnimObjects;
        for (int i = 0; i < srcAnims.Count; i++)
        {
            GfxObject o = srcAnims[i];
            if (o.Visible && o.SrcAnim && o.SrcPeriod > 0)
                return true;
        }
        if (_scene.Polygons.Count > 0)
        {
            foreach (GfxPolygon polygon in _scene.Polygons.Values)
                if (polygon.Made && polygon.FadeEnabled) return true;
        }
        return false;
    }

    /// <summary>Consume the native run-state-0x400 EffectSkipOnClick action and, when permitted, force its
    /// finite retained presentation to the endpoint. Bit 0 of op 0x24e rejects the action entirely. Bit 1
    /// still allows the service wait to end but suppresses the shared force-complete request. Movie masks,
    /// ambient cycles, and op-0x242-detached channels continue asynchronously after the service resumes.</summary>
    public bool TryCompleteClickSkippableTimedPresentation(long nowMs, out int completed)
    {
        completed = 0;
        if ((AnimationServiceFlags & 1) != 0) return false;
        if ((AnimationServiceFlags & 2) == 0) completed = ForceCompleteTimedPresentation(nowMs);
        return true;
    }

    /// <summary>ADV fast-forward's force at an op-0x21c wait. While run-state 0x08000000 is set, native's main tick
    /// calls gfx_request_force_complete_and_reset_anim_clock after every op it dispatches (SYS4422 @0x4076c0 from
    /// engine_main_tick_with_exception_policy@0x411840; SYS4433 @0x407a30 from its main tick @0x411a40), so the
    /// wait 0x21c enters starts forced and ends on the next tick. Only service-flags bit 1 makes that worker a
    /// no-op; bit 0 rejects only the EffectSkipOnClick click (<see cref="TryCompleteClickSkippableTimedPresentation"/>).
    /// Movie masks and op-0x242-detached channels are not forced. Returns the number of endpoints completed.</summary>
    public int ForceCompleteTimedPresentationForFastForward(long nowMs)
    {
        return (AnimationServiceFlags & 2) == 0 ? ForceCompleteTimedPresentation(nowMs) : 0;
    }

    /// <summary>The forced render the shared worker requests (force-complete +0xb55c): every running surface
    /// command and every unprotected finite one-shot channel takes its endpoint, and the anim-clock window ends.
    /// </summary>
    private int ForceCompleteTimedPresentation(long nowMs)
    {
        int completed = 0;
        foreach (var t in _scene.SurfaceTransitions.Values)
        {
            if (t.Forced || TransitionProgress(t, nowMs) >= 1.0) continue;
            t.Forced = true;
            completed++;
        }
        foreach (var t in _scene.PatternedSurfaceTransitions.Values)
        {
            if (t.Forced || TransitionProgress(t, nowMs) >= 1.0) continue;
            t.Forced = true;
            completed++;
        }
        foreach (var t in _scene.RadialBlurTransitions.Values)
        {
            if (t.Forced || TransitionProgress(t, nowMs) >= 1.0) continue;
            t.Forced = true;
            completed++;
        }
        foreach (var t in _scene.DirectionalBlurTransitions.Values)
        {
            if (t.Forced || TransitionProgress(t, nowMs) >= 1.0) continue;
            t.Forced = true;
            completed++;
        }

        completed += CountOneShotChannels(_scene.RangeTransform);
        foreach (var o in _scene.Objects.Values)
        {
            if ((o.OneShotAnimationControlFlags & 1) != 0) continue;
            completed += CountOneShotChannels(o);
        }
        if (_scene.Polygons.Count > 0)
        {
            foreach (GfxPolygon polygon in _scene.Polygons.Values)
                if (polygon.Made && polygon.FadeEnabled) completed++;
        }
        completed += ForceCompleteLive2DTimedTransforms();
        ForceCompleteOneShotChannels();

        if (AnimClockDurationTicks != 0) completed++;
        AnimClockDurationTicks = 0;
        _animClockStartMs = -1;
        AnimClockGeneration++;

        if (completed > 0) MarkRetainedMutation();
        return completed;
    }

    private static int CountOneShotChannels(GfxObject o)
        => (o.OneShotColorEnabled ? 1 : 0)
           + (o.ScaleEnabled ? 1 : 0)
           + (o.RotationChannelEnabled ? 1 : 0)
           + (o.TranslationEnabled ? 1 : 0)
           + (o.SrcOneShotEnabled ? 1 : 0);

    /// <summary>Force queued finite foreground effect commands. PresentFrame uses this to publish a
    /// command endpoint immediately; interactive run-state-0x400 skipping uses the broader method above.</summary>
    public int CompleteForegroundTransitions(long nowMs)
    {
        int completed = 0;
        foreach (var t in _scene.SurfaceTransitions.Values)
            if (!t.Forced && TransitionProgress(t, nowMs) < 1.0) { t.Forced = true; completed++; }
        foreach (var t in _scene.PatternedSurfaceTransitions.Values)
            if (!t.Forced && TransitionProgress(t, nowMs) < 1.0) { t.Forced = true; completed++; }
        foreach (var t in _scene.RadialBlurTransitions.Values)
            if (!t.Forced && TransitionProgress(t, nowMs) < 1.0) { t.Forced = true; completed++; }
        foreach (var t in _scene.DirectionalBlurTransitions.Values)
            if (!t.Forced && TransitionProgress(t, nowMs) < 1.0) { t.Forced = true; completed++; }
        if (completed > 0) MarkRetainedMutation();
        return completed;
    }

    public IReadOnlyList<SurfaceTransitionState> SnapshotForegroundTransitions(long nowMs)
    {
        return _scene.SurfaceTransitions.Values.Select(t => SampleTransition(t, nowMs)).ToList();
    }

    public IReadOnlyList<PatternedSurfaceTransitionState> SnapshotPatternedSurfaceTransitions(long nowMs)
    {
        return _scene.PatternedSurfaceTransitions.Values.Select(t => SampleTransition(t, nowMs)).ToList();
    }

    public IReadOnlyList<RadialBlurRangeTransitionState> SnapshotRadialBlurRangeTransitions(long nowMs)
    {
        return _scene.RadialBlurTransitions.Values.Select(t => SampleTransition(t, nowMs)).ToList();
    }

    public IReadOnlyList<DirectionalBlurRangeTransitionState> SnapshotDirectionalBlurRangeTransitions(long nowMs)
    {
        return _scene.DirectionalBlurTransitions.Values.Select(t => SampleTransition(t, nowMs)).ToList();
    }

    private static double TransitionProgress(SurfaceTransition t, long nowMs)
    {
        if (t.Forced) return 1.0;
        if (t.StartMs < 0) return 0.0;
        long elapsed = nowMs - t.StartMs - t.DelayMs;
        if (elapsed <= 0) return 0.0;
        if (t.DurationMs <= 0) return 1.0;
        return System.Math.Clamp(elapsed / (double)t.DurationMs, 0.0, 1.0);
    }

    private static SurfaceTransitionState SampleTransition(SurfaceTransition t, long nowMs)
        => new(t.CommandKey, t.TargetSlot, t.RangeAStart, t.RangeACount, t.RangeBStart, t.RangeBCount,
               t.DelayMs, t.DurationMs, t.StartMs, TransitionProgress(t, nowMs), t.Forced);

    private static double TransitionProgress(PatternedSurfaceTransition t, long nowMs)
    {
        if (t.Forced) return 1.0;
        if (t.StartMs < 0) return 0.0;
        long elapsed = nowMs - t.StartMs - t.DelayMs;
        if (elapsed <= 0) return 0.0;
        if (t.DurationMs <= 0) return 1.0;
        return System.Math.Clamp(elapsed / (double)t.DurationMs, 0.0, 1.0);
    }

    private static PatternedSurfaceTransitionState SampleTransition(PatternedSurfaceTransition t, long nowMs)
        => new(t.CommandKey, t.TargetSlot, t.RangeAStart, t.RangeACount, t.RangeBStart, t.RangeBCount,
               t.Mode, t.PatternThickness, t.DelayMs, t.DurationMs, t.StartMs,
               TransitionProgress(t, nowMs), t.Forced);

    private static double TransitionProgress(RadialBlurRangeTransition t, long nowMs)
    {
        if (t.Forced) return 1.0;
        if (t.StartMs < 0) return 0.0;
        long elapsed = nowMs - t.StartMs - t.DelayMs;
        if (elapsed <= 0) return 0.0;
        if (t.DurationMs <= 0) return 1.0;
        return System.Math.Clamp(elapsed / (double)t.DurationMs, 0.0, 1.0);
    }

    private static RadialBlurRangeTransitionState SampleTransition(
        RadialBlurRangeTransition t, long nowMs)
    {
        double progress = TransitionProgress(t, nowMs);
        return new RadialBlurRangeTransitionState(
            t.CommandKey, t.TargetSlot, t.RangeStart, t.RangeCount,
            t.StartCenterX + (t.EndCenterX - t.StartCenterX) * progress,
            t.StartCenterY + (t.EndCenterY - t.StartCenterY) * progress,
            t.StartLength + (t.EndLength - t.StartLength) * progress,
            t.DelayMs, t.DurationMs, t.StartMs, progress, t.Forced);
    }

    private static double TransitionProgress(DirectionalBlurRangeTransition t, long nowMs)
    {
        if (t.Forced) return 1.0;
        if (t.StartMs < 0) return 0.0;
        long elapsed = nowMs - t.StartMs - t.DelayMs;
        if (elapsed <= 0) return 0.0;
        if (t.DurationMs <= 0) return 1.0;
        return System.Math.Clamp(elapsed / (double)t.DurationMs, 0.0, 1.0);
    }

    private static DirectionalBlurRangeTransitionState SampleTransition(
        DirectionalBlurRangeTransition t, long nowMs)
    {
        double progress = TransitionProgress(t, nowMs);
        return new DirectionalBlurRangeTransitionState(
            t.CommandKey, t.TargetSlot, t.RangeStart, t.RangeCount,
            t.StartLength + (t.EndLength - t.StartLength) * progress,
            t.StartAngleDegrees + (t.EndAngleDegrees - t.StartAngleDegrees) * progress,
            t.DelayMs, t.DurationMs, t.StartMs, progress, t.Forced);
    }

    /// <summary>Sample the shared native frame clock and report why the retained scene needs publishing.
    /// Continuous channels remain frame-driven; op-0x231 spritesheets become dirty only when the shared
    /// previous/current samples select different cells. Retained VM writes are published exactly once.</summary>
    public GfxPresentationReason ConsumePresentationReasons(long nowMs)
    {
        _scene.PreviousFrameTimeMs = _scene.CurrentFrameTimeMs;
        _scene.CurrentFrameTimeMs = nowMs;
        PreviousFrameTimeMilliseconds = unchecked((uint)_scene.PreviousFrameTimeMs);
        CurrentFrameTimeMilliseconds = unchecked((uint)_scene.CurrentFrameTimeMs);

        GfxPresentationReason reasons = GfxPresentationReason.None;
        if (_publishedMutationGeneration != _mutationGeneration)
        {
            _publishedMutationGeneration = _mutationGeneration;
            reasons |= GfxPresentationReason.RetainedMutation;
        }

        EnsureObjectAnimationSummary();

        bool continuous = HasActiveSurfaceTransition(nowMs) ||
            HasActivePatternedTransition(nowMs) ||
            HasActiveRadialBlurTransition(nowMs) ||
            HasActiveDirectionalBlurTransition(nowMs) ||
            _scene.RangeTransform.ScaleEnabled || _scene.RangeTransform.RotationChannelEnabled ||
            _scene.RangeTransform.TranslationEnabled;
        if (!continuous)
        {
            List<GfxObject> continuousObjects = _scene.ActiveContinuousObjects;
            for (int i = 0; i < continuousObjects.Count; i++)
            {
                GfxObject o = continuousObjects[i];
                if (o.Visible &&
                    (o.OneShotColorEnabled || o.ScaleEnabled || o.RotationChannelEnabled ||
                     o.TranslationEnabled || o.SrcOneShotEnabled ||
                     (o.ColorAnim && o.ColorPeriod > 0) ||
                     (o.ScaleCycleEnabled && o.ScaleCyclePeriodMs > 0) ||
                     (o.RotationEnabled && o.RotationPeriodMs > 0) ||
                     (o.TranslationCycleEnabled && o.TranslationCyclePeriodMs > 0)))
                {
                    continuous = true;
                    break;
                }
            }
        }
        if (!continuous && _scene.Polygons.Count > 0)
        {
            foreach (GfxPolygon polygon in _scene.Polygons.Values)
            {
                if (polygon.Made && polygon.FadeEnabled)
                {
                    continuous = true;
                    break;
                }
            }
        }
        if (!continuous && _scene.Live2DModels.Count > 0 && Live2DAnimating())
            continuous = true;
        if (continuous)
            reasons |= GfxPresentationReason.ContinuousChannel;

        List<GfxObject> srcAnims = _scene.ActiveSrcAnimObjects;
        for (int i = 0; i < srcAnims.Count; i++)
        {
            GfxObject o = srcAnims[i];
            if (!o.Visible || !o.SrcAnim || o.SrcPeriod <= 0 || o.SrcFrameCount < 1) continue;
            if (o.SrcStart < 0)
            {
                // Prototype clones made before first publication all enter here in the same shared sample,
                // reproducing FIELD's native phase lock.
                o.SrcStart = nowMs;
                continue;
            }
            if (SourceCellAt(o, _scene.PreviousFrameTimeMs) != SourceCellAt(o, _scene.CurrentFrameTimeMs))
            {
                reasons |= GfxPresentationReason.DiscreteSourceCell;
                break;
            }
        }
        return reasons;
    }

    /// <summary>True when any radial or directional blur range transition is registered in the current scene.</summary>
    public bool HasActiveBlurs
        => _scene.RadialBlurTransitions.Count > 0 || _scene.DirectionalBlurTransitions.Count > 0;

    private sealed class RenderObjectExtrasPool
    {
        // Two-slot ping-pong arena with reentrancy guard: the list-taking SnapshotVisibleObjects overload reuses
        // instances across frames with zero allocations while keeping two consecutive snapshots independent and
        // falling back to fresh unpooled instances on any nested snapshot call.
        private readonly List<RenderObjectExtras>[] _slots = [new(), new()];
        private int _activeSlot;
        private int _usedInActiveSlot;
        private int _depth;

        public bool EnterPooled()
        {
            if (_depth++ != 0) return false;
            _activeSlot ^= 1;
            _usedInActiveSlot = 0;
            return true;
        }

        public void ExitPooled() => _depth--;

        public RenderObjectExtras Rent(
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
            List<RenderObjectExtras> pool = _slots[_activeSlot];
            RenderObjectExtras extras;
            if (_usedInActiveSlot < pool.Count)
            {
                extras = pool[_usedInActiveSlot++];
                extras.Reset(surfaceTransition, colorTransition, rangeTransform,
                             radialBlurTransition, directionalBlurTransition,
                             patternedSurfaceTransition, polygon, live2D,
                             rotation, scaleCycle, translationCycle);
            }
            else
            {
                extras = new RenderObjectExtras(
                    surfaceTransition, colorTransition, rangeTransform,
                    radialBlurTransition, directionalBlurTransition,
                    patternedSurfaceTransition, polygon, live2D,
                    rotation, scaleCycle, translationCycle);
                pool.Add(extras);
                _usedInActiveSlot++;
            }
            return extras;
        }

        public void ClearTrailingReferences()
        {
            List<RenderObjectExtras> pool = _slots[_activeSlot];
            for (int i = _usedInActiveSlot; i < pool.Count; i++)
                pool[i].ClearReferences();
        }
    }

    private readonly RenderObjectExtrasPool _extrasPool = new();

    /// <summary>Back-compat: snapshot with no animation clock (nowMs = 0) — deterministic, for headless
    /// callers and existing tests.</summary>
    public IReadOnlyList<RenderObject> SnapshotVisibleObjects() => SnapshotVisibleObjects(0);

    /// <summary>Visible objects in ascending-handle order (= z-order), each with its source surface resolved
    /// and its active channels interpolated at <paramref name="nowMs"/>. Position is the base V24 (a direct
    /// transform (op 0x22f); scale and translation are independent one-shot matrix channels. Ops
    /// 0x229-0x22e contribute a second sampled matrix only to their selected handle range. The
    /// src-rect channel (0x239/0x231) selects the spritesheet cell; the color channel (0x232) ping-pongs the
    /// alpha/tint. Channel Start fields seed to nowMs on first sight.</summary>
    public IReadOnlyList<RenderObject> SnapshotVisibleObjects(long nowMs)
    {
        var list = new List<RenderObject>();
        SnapshotVisibleObjectsCore(nowMs, list, poolExtras: false);
        return list;
    }

    /// <summary>Fill a caller-owned snapshot buffer. The Godot compositor reuses one list so its backing
    /// array survives across frames; callers that need an independently retained snapshot should use the
    /// returning overload.</summary>
    public void SnapshotVisibleObjects(long nowMs, List<RenderObject> list)
    {
        ArgumentNullException.ThrowIfNull(list);
        SnapshotVisibleObjectsCore(nowMs, list, poolExtras: true);
    }

    /// <summary>Leading count of strictly static visible entries in the most recent reusable snapshot
    /// (0 when no reusable snapshot cache is active).</summary>
    internal int SnapshotStaticPrefixCount
        => _scene.SnapshotCacheGen == _mutationGeneration && _scene.SnapshotCacheCanReuse
            ? _scene.SnapshotStaticPrefixCount : 0;

    /// <summary>Monotonic version identifying the current cached static snapshot prefix.</summary>
    internal long SnapshotStaticPrefixVersion => _scene.SnapshotPrefixVersion;

    /// <summary>Total entry count in the current reusable snapshot cache (-1 when inactive).</summary>
    internal int SnapshotTotalCount
        => _scene.SnapshotCacheGen == _mutationGeneration && _scene.SnapshotCacheCanReuse
            ? _scene.CachedSnapshotObjects.Count : -1;

    private bool SampleRangeTransform(long nowMs, out Affine2D? rangeAffine, out bool rangeTimeVarying)
    {
        rangeAffine = null;
        rangeTimeVarying = false;
        var rangeObj = _scene.RangeTransform;
        bool hadRangeOneShot = rangeObj.ScaleEnabled || rangeObj.RotationChannelEnabled || rangeObj.TranslationEnabled;
        if (hadRangeOneShot || _scene.RangeTransformCount > 0)
        {
            if (hadRangeOneShot && rangeObj.OneShotStartMs < 0) rangeObj.OneShotStartMs = nowMs;
            var rangeScale = rangeObj.ScaleEnabled
                ? SampleMatrixChannel(ref rangeObj.ScaleCurrent, ref rangeObj.ScaleTarget, ref rangeObj.ScaleDelayMs,
                    ref rangeObj.ScaleDurationMs, rangeObj.OneShotStartMs, ref rangeObj.ScaleEnabled, nowMs, IdentityScale)
                : rangeObj.ScaleCurrent;
            bool hadRangeRot = rangeObj.RotationChannelEnabled;
            var rangeRotation = hadRangeRot
                ? SampleRotationChannel(ref rangeObj.RotationCurrent, ref rangeObj.RotationTarget,
                    ref rangeObj.RotationDelayMs, ref rangeObj.RotationDurationMs, rangeObj.OneShotStartMs,
                    ref rangeObj.RotationChannelEnabled, nowMs)
                : rangeObj.RotationCurrent;
            if (hadRangeRot || rangeRotation.Angle != 0.0 || rangeObj.EvaluatedRotationCache.HasValue)
                rangeObj.EvaluatedRotationCache = RotationCache(rangeRotation);
            var rangeTranslation = rangeObj.TranslationEnabled
                ? SampleMatrixChannel(ref rangeObj.TranslationCurrent, ref rangeObj.TranslationTarget,
                    ref rangeObj.TranslationDelayMs, ref rangeObj.TranslationDurationMs, rangeObj.OneShotStartMs,
                    ref rangeObj.TranslationEnabled, nowMs, IdentityTranslation)
                : rangeObj.TranslationCurrent;
            if (!rangeObj.ScaleEnabled && !rangeObj.RotationChannelEnabled && !rangeObj.TranslationEnabled)
                rangeObj.OneShotStartMs = -1;
            if (_scene.RangeTransformCount > 0)
            {
                rangeTimeVarying = rangeObj.ScaleEnabled || rangeObj.RotationChannelEnabled || rangeObj.TranslationEnabled;
                rangeAffine = Transform2DMath.Build(new TransformState(
                    rangeScale.X, rangeScale.Y, rangeScale.Z,
                    rangeTranslation.X, rangeTranslation.Y, rangeTranslation.Z,
                    rangeObj.V18.X, rangeObj.V18.Y, rangeObj.V18.Z,
                    rangeRotation.X, rangeRotation.Y, rangeRotation.Z, rangeRotation.Angle));
            }
        }
        return hadRangeOneShot;
    }

    private bool SampleVisibleObject(
        long handle, GfxObject o, long nowMs,
        Affine2D? rangeAffine, bool rangeTimeVarying, bool rangeHadOneShot,
        bool hasSurfTransitions, bool hasPatternedTransitions,
        bool hasRadialBlur, bool hasDirectionalBlur,
        bool allowExtrasPool, bool unpoolStaticEntries,
        out RenderObject rendered, out bool isDynamic, out bool hasSrcOneShot)
    {
        bool hadOneShot = o.OneShotColorEnabled || o.ScaleEnabled ||
                          o.RotationChannelEnabled || o.TranslationEnabled || o.SrcOneShotEnabled;
        hasSrcOneShot = o.SrcOneShotEnabled;
        bool inRangeTransform = rangeAffine != null &&
            handle >= _scene.RangeTransformFirst && handle - _scene.RangeTransformFirst < _scene.RangeTransformCount;
        bool hasSurfTrans = hasSurfTransitions && _scene.SurfaceTransitions.ContainsKey(o.SourceSlot);
        bool hasPatTrans = hasPatternedTransitions && _scene.PatternedSurfaceTransitions.ContainsKey(handle);
        bool hasRadBlur = hasRadialBlur && _scene.RadialBlurTransitions.ContainsKey(handle);
        bool hasDirBlur = hasDirectionalBlur && _scene.DirectionalBlurTransitions.ContainsKey(handle);
        isDynamic = hadOneShot
            || (o.SrcAnim && o.SrcPeriod > 0 && o.SrcFrameCount >= 1)
            || o.ColorAnim
            || (o.ScaleCycleEnabled && o.ScaleCyclePeriodMs > 0)
            || (o.RotationEnabled && o.RotationPeriodMs > 0)
            || (o.TranslationCycleEnabled && o.TranslationCyclePeriodMs > 0)
            || hasSurfTrans || hasPatTrans || hasRadBlur || hasDirBlur
            || (inRangeTransform && rangeHadOneShot);

        // Created/mutable surfaces have no file resource id but remain a distinct surface class.
        // Zero is an active "key black" value, so created and absent slots both default to -1.
        var (resId, ck) = _surfaces.TryGetValue(o.SourceSlot, out var s) ? s : (0L, -1L);
        bool createdSurface = _createdSurfaces.Contains(o.SourceSlot);
        bool externalLoadedSurface = _externalLoadedSurfaces.Contains(o.SourceSlot);

        // ---- packed color: a static mode 0 treats alpha as tint/fill strength. Once op 0x202 has
        // armed the one-shot channel, its current/target ARGB instead supplies opacity and D3D-style
        // multiplicative RGB modulation (including after target commit). Mode 1 uses the same blend.
        // Op 0x232 modifies this temporary packed color before the unchanged mode consumes it. ----
        int alpha = 255; long tint = 0xFFFFFF; int strength = 0; var blend = BlendKind.Opaque;
        bool multiplyTint = false;
        long sampledColor = o.HasColor ? o.Color : 0xffffffff;
        ColorTransitionState? colorTransition = null;
        if (o.OneShotColorEnabled)
        {
            if (o.OneShotStartMs < 0) o.OneShotStartMs = nowMs;
            (sampledColor, colorTransition) = SampleOneShotColor(o, nowMs);
        }
        if (o.ColorAnim)
        {
            if (o.ColorStart < 0) o.ColorStart = nowMs;
            sampledColor = InterpolatePackedColor(sampledColor, o.ColorTarget,
                PingPongWeight(nowMs, o.ColorStart, o.ColorPeriod));
        }
        if (o.HasColor || o.ColorAnim)
        {
            var (a, r, g, b) = BlendMath.UnpackArgb(sampledColor);
            tint = ((long)r << 16) | ((long)g << 8) | (long)b;
            if (o.StaticColorMode == 1)
            {
                // Native mode 1 enables SRCALPHA/ONE additive blending and passes packed ARGB as
                // D3D modulation. Black therefore contributes nothing (TITLE's SO022 flames),
                // while the high byte scales the additive source contribution.
                alpha = a; strength = 0; blend = BlendKind.Additive; multiplyTint = true;
            }
            else if (o.StaticColorMode == 3)
            {
                // Native mode 3 adds the reverse-subtract operation to mode 1's SRCALPHA/ONE: the modulated
                // source, scaled by its alpha, is taken from what is under it (COUPANIME's movies, ATTACK).
                alpha = a; strength = 0; blend = BlendKind.Subtractive; multiplyTint = true;
            }
            else if (o.DefaultColorMode && o.OneShotColorBlend)
            {
                alpha = a; strength = 0; blend = BlendKind.Alpha; multiplyTint = true;
            }
            else if (o.DefaultColorMode && o.PostBindStaticColorBlend)
            {
                // FIELD suppresses a still-bound idle unit while its clone moves; CALLBACK_SETTING
                // rebuilds the erased ADV backing and writes the configured opacity after binding it.
                // Native draws a mode other than 1, 2 and 3 as mode 0: Verita's DRAWMAP hides a map unit
                // with alpha 0 and mode 100.
                // Pre-bind static alpha-zero CG initialization remains the opaque mode-0 path.
                alpha = a; strength = 0; blend = BlendKind.Alpha; multiplyTint = true;
            }
            else if (o.StaticColorMode == 2)
            {
                // Native transition-source mode: 0xffffffff is opaque identity modulation,
                // not a request to replace every texel with white.
                alpha = a; strength = 0; blend = BlendKind.Alpha;
            }
            else if (createdSurface)
            {
                // Native created/render-target surfaces use packed alpha as object opacity.
                // SYSTEM4/BUNKI relies on this for translucent panels; FIELD uses the same surface
                // at alpha 0x40 beneath the minimap so the paper chrome remains visible.
                alpha = a; strength = 0; blend = BlendKind.Alpha; multiplyTint = true;
            }
            else if (resId != 0 || externalLoadedSurface)
            {
                // Native mode 0 is the opaque textured path. RGB modulates the source and the
                // packed alpha byte does not become tint strength; in particular 0xffffffff is
                // identity after the foreground-transition cleanup write. Externally loaded images
                // (op 0x1af thumbnails) follow the same loaded-texture mode-0 semantics so pre-bind
                // 0x203(0, 0, white) renders opaque rather than invisible.
                alpha = 255; strength = 0; blend = BlendKind.Alpha; multiplyTint = true;
            }
            else
            {
                // A surfaceless mode-0 object is a solid fill, whose high byte remains fill strength.
                strength = a; blend = BlendKind.Alpha;
            }
        }
        // ---- src-rect: preserve cell dimensions and offset it row-major through the sheet ----
        // One-shot channels share the start stamp, seeded on first sight.
        if (hadOneShot
            && o.OneShotStartMs < 0)
            o.OneShotStartMs = nowMs;
        int srcX = o.SrcRect.X, srcY = o.SrcRect.Y, w = o.SrcRect.W, h = o.SrcRect.H;
        bool drawsNothing = o.SrcCollapsed;
        if (o.SrcOneShotEnabled)
            (srcX, srcY, w, h) = SampleSrcOneShot(o, nowMs, out drawsNothing);
        else if (o.SrcAnim && o.SrcPeriod > 0 && o.SrcFrameCount >= 1)
        {
            if (o.SrcStart < 0) o.SrcStart = nowMs;
            long cell = SourceCellAt(o, nowMs);   // a start later than now (a loaded save's) wraps
            srcX = o.SrcRect.X + (int)(cell % o.SrcColumns) * o.SrcRect.W;
            srcY = o.SrcRect.Y + (int)(cell / o.SrcColumns) * o.SrcRect.H;
        }

        // One-shot matrix channels: hold current through delay, then linearly sample current -> target.
        var scale = o.ScaleEnabled
            ? SampleMatrixChannel(ref o.ScaleCurrent, ref o.ScaleTarget, ref o.ScaleDelayMs,
                                  ref o.ScaleDurationMs, o.OneShotStartMs, ref o.ScaleEnabled, nowMs,
                                  IdentityScale)
            : o.ScaleCurrent;
        bool hadRotationChannel = o.RotationChannelEnabled;
        var rotation = hadRotationChannel
            ? SampleRotationChannel(ref o.RotationCurrent, ref o.RotationTarget,
                                    ref o.RotationDelayMs, ref o.RotationDurationMs,
                                    o.OneShotStartMs, ref o.RotationChannelEnabled, nowMs)
            : o.RotationCurrent;
        if (hadRotationChannel || rotation.Angle != 0.0 || o.EvaluatedRotationCache.HasValue)
            o.EvaluatedRotationCache = RotationCache(rotation);
        var translation = o.TranslationEnabled
            ? SampleMatrixChannel(ref o.TranslationCurrent, ref o.TranslationTarget,
                                  ref o.TranslationDelayMs, ref o.TranslationDurationMs,
                                  o.OneShotStartMs, ref o.TranslationEnabled, nowMs,
                                  IdentityTranslation)
            : o.TranslationCurrent;
        if (!o.OneShotColorEnabled && !o.ScaleEnabled && !o.RotationChannelEnabled && !o.TranslationEnabled
            && !o.SrcOneShotEnabled)
        {
            if (hadOneShot)
            {
                o.OneShotAnimationControlFlags &= ~1L;
                _scene.AnimSummaryGeneration = -1;
            }
            o.OneShotStartMs = -1;
        }

        double cycleAngle = 0;
        double cycleScaleX = 1, cycleScaleY = 1, cycleScaleZ = 1;
        double cycleTranslationX = 0, cycleTranslationY = 0, cycleTranslationZ = 0;
        if (o.ScaleCycleEnabled && o.ScaleCyclePeriodMs > 0)
        {
            if (o.ScaleCycleStartMs < 0) o.ScaleCycleStartMs = nowMs;
            double weight = ScaleCycleWeight(nowMs, o.ScaleCycleStartMs, o.ScaleCyclePeriodMs);
            cycleScaleX += (o.ScaleCycleTarget.X - 1) * weight;
            cycleScaleY += (o.ScaleCycleTarget.Y - 1) * weight;
            cycleScaleZ += (o.ScaleCycleTarget.Z - 1) * weight;
        }
        if (o.RotationEnabled && o.RotationPeriodMs > 0)
        {
            if (o.RotationStartMs < 0) o.RotationStartMs = nowMs;
            long elapsed = BlendMath.CycleElapsed(nowMs, o.RotationStartMs);
            cycleAngle = ((elapsed % o.RotationPeriodMs) * 360) / o.RotationPeriodMs;
        }
        if (o.TranslationCycleEnabled && o.TranslationCyclePeriodMs > 0)
        {
            if (o.TranslationCycleStartMs < 0) o.TranslationCycleStartMs = nowMs;
            double weight = o.TranslationCycleSawtooth
                ? (double)(BlendMath.CycleElapsed(nowMs, o.TranslationCycleStartMs) % o.TranslationCyclePeriodMs)
                  / o.TranslationCyclePeriodMs
                : ScaleCycleWeight(nowMs, o.TranslationCycleStartMs, o.TranslationCyclePeriodMs);
            cycleTranslationX = o.TranslationCycleTarget.X * weight;
            cycleTranslationY = o.TranslationCycleTarget.Y * weight;
            cycleTranslationZ = o.TranslationCycleTarget.Z * weight;
        }

        SurfaceTransitionState? transition = hasSurfTrans
            ? SampleTransition(_scene.SurfaceTransitions[o.SourceSlot], nowMs) : null;
        PatternedSurfaceTransitionState? patternedTransition = hasPatTrans
            ? SampleTransition(_scene.PatternedSurfaceTransitions[handle], nowMs) : null;
        RadialBlurRangeTransitionState? radialBlur = hasRadBlur
            ? SampleTransition(_scene.RadialBlurTransitions[handle], nowMs) : null;
        DirectionalBlurRangeTransitionState? directionalBlur = hasDirBlur
            ? SampleTransition(_scene.DirectionalBlurTransitions[handle], nowMs) : null;
        Affine2D? objectRangeTransform = inRangeTransform ? rangeAffine : null;
        bool timeVarying =
            o.OneShotColorEnabled || o.ScaleEnabled || o.RotationChannelEnabled ||
            o.TranslationEnabled || o.SrcOneShotEnabled ||
            (o.SrcAnim && o.SrcPeriod > 0) ||
            (o.ColorAnim && o.ColorPeriod > 0) ||
            (o.ScaleCycleEnabled && o.ScaleCyclePeriodMs > 0) ||
            (o.RotationEnabled && o.RotationPeriodMs > 0) ||
            (o.TranslationCycleEnabled && o.TranslationCyclePeriodMs > 0) ||
            transition is { Progress: < 1.0 } ||
            patternedTransition is { Progress: < 1.0 } ||
            radialBlur is { Progress: < 1.0 } ||
            directionalBlur is { Progress: < 1.0 } ||
            (objectRangeTransform != null && rangeTimeVarying);
        if (drawsNothing)
        {
            rendered = default;
            return false;   // an empty native source rect draws no pixels
        }
        RotationCycleState rotCycle = o.RotationEnabled
            ? new RotationCycleState(true, o.RotationPeriodMs,
                                     o.RotationAxis.X, o.RotationAxis.Y,
                                     o.RotationAxis.Z, cycleAngle)
            : default;
        ScaleCycleState scaleCycle = o.ScaleCycleEnabled
            ? new ScaleCycleState(true, o.ScaleCyclePeriodMs,
                                  cycleScaleX, cycleScaleY, cycleScaleZ)
            : default;
        TranslationCycleState transCycle = o.TranslationCycleEnabled
            ? new TranslationCycleState(true, o.TranslationCyclePeriodMs,
                                        cycleTranslationX, cycleTranslationY,
                                        cycleTranslationZ)
            : default;
        RenderObjectExtras? extras = null;
        if (transition != null || colorTransition != null || objectRangeTransform != null
            || radialBlur != null || directionalBlur != null || patternedTransition != null
            || o.RotationEnabled || o.ScaleCycleEnabled || o.TranslationCycleEnabled)
        {
            bool usePool = allowExtrasPool && (!unpoolStaticEntries || isDynamic);
            extras = usePool
                ? _extrasPool.Rent(
                    surfaceTransition: transition,
                    colorTransition: colorTransition,
                    rangeTransform: objectRangeTransform,
                    radialBlurTransition: radialBlur,
                    directionalBlurTransition: directionalBlur,
                    patternedSurfaceTransition: patternedTransition,
                    rotation: rotCycle,
                    scaleCycle: scaleCycle,
                    translationCycle: transCycle)
                : new RenderObjectExtras(
                    SurfaceTransition: transition,
                    ColorTransition: colorTransition,
                    RangeTransform: objectRangeTransform,
                    RadialBlurTransition: radialBlur,
                    DirectionalBlurTransition: directionalBlur,
                    PatternedSurfaceTransition: patternedTransition,
                    Rotation: rotCycle,
                    ScaleCycle: scaleCycle,
                    TranslationCycle: transCycle);
        }
        rendered = new RenderObject(handle, resId, ck, srcX, srcY, w, h,
                                    o.V24.X, o.V24.Y,
                                    new TransformState(scale.X, scale.Y, scale.Z,
                                                       translation.X, translation.Y, translation.Z,
                                                       o.V18.X, o.V18.Y, o.V18.Z,
                                                       rotation.X, rotation.Y, rotation.Z, rotation.Angle),
                                    alpha, tint, strength, blend, multiplyTint, timeVarying,
                                    copiesIntoAlphaTarget: o.StaticColorMode == 2,
                                    sourceSlot: o.SourceSlot,
                                    extras: extras);
        return true;
    }

    private void SnapshotVisibleObjectsCore(long nowMs, List<RenderObject> list, bool poolExtras)
    {
        list.Clear();
        bool enteredPool = false;
        bool usingPool = false;
        if (poolExtras)
        {
            enteredPool = true;
            usingPool = _extrasPool.EnterPooled();
        }
        try
        {
            bool rangeHadOneShot = SampleRangeTransform(nowMs, out Affine2D? rangeAffine, out bool rangeTimeVarying);
            bool hasSurfTransitions = _scene.SurfaceTransitions.Count > 0;
            bool hasPatternedTransitions = _scene.PatternedSurfaceTransitions.Count > 0;
            bool hasRadialBlur = _scene.RadialBlurTransitions.Count > 0;
            bool hasDirectionalBlur = _scene.DirectionalBlurTransitions.Count > 0;

            // Fast path 1: when no retained object/slot mutation has occurred since the last snapshot build
            // and no SrcOneShot can change visibility, re-sample only the dynamic slots in-place.
            bool noRetainedChanges = _scene.SnapshotCacheGen == _mutationGeneration
                || (!_scene.SnapshotPrefixInvalidated && _scene.SnapshotDirtyMinHandle == long.MaxValue);
            if (noRetainedChanges && _scene.SnapshotCacheCanReuse && !_scene.SnapshotHasSrcOneShot)
            {
                List<RenderObject> cachedObjects = _scene.CachedSnapshotObjects;
                List<DynamicSnapshotSlot> dynSlots = _scene.CachedDynamicSlots;
                Span<RenderObject> cachedSpan = CollectionsMarshal.AsSpan(cachedObjects);
                for (int i = 0; i < dynSlots.Count; i++)
                {
                    DynamicSnapshotSlot slot = dynSlots[i];
                    if (slot.Obj != null)
                    {
                        SampleVisibleObject(
                            slot.Handle, slot.Obj, nowMs,
                            rangeAffine, rangeTimeVarying, rangeHadOneShot,
                            hasSurfTransitions, hasPatternedTransitions,
                            hasRadialBlur, hasDirectionalBlur,
                            allowExtrasPool: usingPool, unpoolStaticEntries: false,
                            out cachedSpan[slot.ListIndex], out _, out _);
                    }
                    else if (slot.Polygon != null)
                    {
                        cachedSpan[slot.ListIndex] = BuildPolygonRenderObject(
                            slot.Handle, slot.Polygon, nowMs, poolExtras: usingPool);
                    }
                }
                _scene.SnapshotCacheGen = _mutationGeneration;
                int count = cachedObjects.Count;
                CollectionsMarshal.SetCount(list, count);
                cachedSpan.CopyTo(CollectionsMarshal.AsSpan(list));
                return;
            }

            // Fast path 2: when all mutations since the last snapshot only touched handles strictly above
            // SnapshotPrefixMaxHandle (and surface slots unused by the prefix), or a high-handle SrcOneShot
            // requires tail re-evaluation, preserve CachedSnapshotObjects[0..SnapshotStaticPrefixCount) and
            // SnapshotPrefixVersion intact and re-walk only the trailing handles.
            if (!_scene.SnapshotPrefixInvalidated
                && _scene.SnapshotCacheCanReuse
                && _scene.SnapshotStaticPrefixCount > 0
                && _scene.Live2DModels.Count == 0)
            {
                int prefixCount = _scene.SnapshotStaticPrefixCount;
                long prefixMaxHandle = _scene.SnapshotPrefixMaxHandle;
                List<RenderObject> cachedObjects = _scene.CachedSnapshotObjects;
                List<DynamicSnapshotSlot> dynSlots = _scene.CachedDynamicSlots;
                if (cachedObjects.Count > prefixCount)
                    cachedObjects.RemoveRange(prefixCount, cachedObjects.Count - prefixCount);
                dynSlots.Clear();

                List<long> tailPolygons = _scene.OrderedPolygonHandles;
                int nextTailPolygon = FirstHandleIndexGreaterThan(tailPolygons, prefixMaxHandle);
                List<long> tailHandles = _scene.OrderedObjectHandles;
                int tailHi = FirstHandleIndexGreaterThan(tailHandles, prefixMaxHandle);
                long tailFirstDynamicHandle = long.MaxValue;
                bool tailHasSrcOneShot = false;

                for (; tailHi < tailHandles.Count; tailHi++)
                {
                    long handle = tailHandles[tailHi];
                    SnapshotTailPolygonsUpTo(handle);
                    var o = _scene.Objects[handle];
                    if (!o.Visible) continue;
                    bool emitted = SampleVisibleObject(
                        handle, o, nowMs,
                        rangeAffine, rangeTimeVarying, rangeHadOneShot,
                        hasSurfTransitions, hasPatternedTransitions,
                        hasRadialBlur, hasDirectionalBlur,
                        allowExtrasPool: usingPool, unpoolStaticEntries: true,
                        out RenderObject rendered, out bool isDynamic, out bool hasSrcOneShot);
                    if (hasSrcOneShot)
                        tailHasSrcOneShot = true;
                    if ((isDynamic || hasSrcOneShot) && handle < tailFirstDynamicHandle)
                        tailFirstDynamicHandle = handle;
                    if (!emitted) continue;
                    if (isDynamic)
                        dynSlots.Add(new DynamicSnapshotSlot(cachedObjects.Count, handle, o, null));
                    cachedObjects.Add(rendered);
                }
                SnapshotTailPolygonsUpTo(long.MaxValue);

                // If >= 16 new static items were added immediately above SnapshotPrefixMaxHandle (e.g. Arterial
                // revealing new map segments), extend the static prefix so LowerDisplayObjects and
                // ReferenceRenderer's growing-prefix reuse extend the cached prefix incrementally.
                int newPrefixCount = dynSlots.Count > 0 ? dynSlots[0].ListIndex : cachedObjects.Count;
                ReadOnlySpan<RenderObject> cachedSpan2 = CollectionsMarshal.AsSpan(cachedObjects);
                while (newPrefixCount > prefixCount && cachedSpan2[newPrefixCount - 1].Handle >= tailFirstDynamicHandle)
                    newPrefixCount--;
                if (newPrefixCount >= prefixCount + 16)
                {
                    for (int i = prefixCount; i < newPrefixCount; i++)
                    {
                        ref readonly RenderObject ro = ref cachedSpan2[i];
                        if (ro.Extras?.Polygon is { } polyState)
                        {
                            RecordPrefixSlot(polyState.Texture0.Slot);
                            RecordPrefixSlot(polyState.Texture1.Slot);
                        }
                        else if (ro.SourceSlot is { } slot)
                        {
                            RecordPrefixSlot(slot);
                        }
                    }
                    _scene.SnapshotStaticPrefixCount = newPrefixCount;
                    _scene.SnapshotPrefixMaxHandle = cachedSpan2[newPrefixCount - 1].Handle;
                    _scene.SnapshotPrefixVersion = System.Threading.Interlocked.Increment(ref s_snapshotPrefixVersionCounter);
                }

                _scene.SnapshotHasSrcOneShot = tailHasSrcOneShot;
                _scene.SnapshotCacheGen = _mutationGeneration;
                _scene.SnapshotDirtyMinHandle = long.MaxValue;
                int count = cachedObjects.Count;
                CollectionsMarshal.SetCount(list, count);
                cachedSpan2.CopyTo(CollectionsMarshal.AsSpan(list));
                return;

                void SnapshotTailPolygonsUpTo(long handle)
                {
                    while (nextTailPolygon < tailPolygons.Count && tailPolygons[nextTailPolygon] <= handle)
                    {
                        long polyHandle = tailPolygons[nextTailPolygon++];
                        GfxPolygon poly = _scene.Polygons[polyHandle];
                        if (!poly.Made) continue;
                        bool polyDynamic = poly.FadeEnabled;
                        if (polyDynamic)
                        {
                            if (polyHandle < tailFirstDynamicHandle)
                                tailFirstDynamicHandle = polyHandle;
                            dynSlots.Add(new DynamicSnapshotSlot(cachedObjects.Count, polyHandle, null, poly));
                        }
                        cachedObjects.Add(BuildPolygonRenderObject(polyHandle, poly, nowMs, poolExtras: polyDynamic && usingPool));
                    }
                }
            }

            // Full walk (cache miss or Live2D scene).
            bool canReuseCache = _scene.Live2DModels.Count == 0;
            List<RenderObject> target = canReuseCache ? _scene.CachedSnapshotObjects : list;
            List<DynamicSnapshotSlot> dynamicSlots = _scene.CachedDynamicSlots;
            target.Clear();
            dynamicSlots.Clear();

            // gfx_render_frame walks the objects' map and the polygons' together: the object comes first while its handle
            // is below the polygon's, so a polygon whose handle an object shares is drawn before that object. AGE 4.60B's
            // walks (0x4b06d0) merge the Live2D map too, and a Live2D record comes before a polygon of its handle.
            List<long> polygons = _scene.OrderedPolygonHandles;
            int nextPolygon = 0;
            List<long> live2D = OrderedLive2DHandles();
            int nextLive2D = 0;
            long firstDynamicHandle = long.MaxValue;
            bool anySrcOneShot = false;

            List<long> orderedHandles = _scene.OrderedObjectHandles;
            for (int hi = 0; hi < orderedHandles.Count; hi++)
            {
                long handle = orderedHandles[hi];
                SnapshotUpTo(handle);
                var o = _scene.Objects[handle];
                if (!o.Visible) continue;
                // Static entries stored in CachedSnapshotObjects keep unpooled immutable extras so
                // future frames never alias them through _extrasPool; dynamic entries pool normally.
                bool emitted = SampleVisibleObject(
                    handle, o, nowMs,
                    rangeAffine, rangeTimeVarying, rangeHadOneShot,
                    hasSurfTransitions, hasPatternedTransitions,
                    hasRadialBlur, hasDirectionalBlur,
                    allowExtrasPool: usingPool, unpoolStaticEntries: canReuseCache,
                    out RenderObject rendered, out bool isDynamic, out bool hasSrcOneShot);
                if (hasSrcOneShot)
                    anySrcOneShot = true;
                if ((isDynamic || hasSrcOneShot) && handle < firstDynamicHandle)
                    firstDynamicHandle = handle;
                if (!emitted) continue;
                if (canReuseCache && isDynamic)
                    dynamicSlots.Add(new DynamicSnapshotSlot(target.Count, handle, o, null));
                target.Add(rendered);
            }
            SnapshotUpTo(long.MaxValue);

            if (canReuseCache)
            {
                int prefixCount = dynamicSlots.Count > 0 ? dynamicSlots[0].ListIndex : target.Count;
                ReadOnlySpan<RenderObject> targetSpan = CollectionsMarshal.AsSpan(target);
                while (prefixCount > 0 && targetSpan[prefixCount - 1].Handle >= firstDynamicHandle)
                    prefixCount--;
                System.Array.Clear(_scene.SnapshotPrefixSlotMask);
                _scene.SnapshotPrefixUsesOutOfRangeSlot = false;
                for (int i = 0; i < prefixCount; i++)
                {
                    ref readonly RenderObject ro = ref targetSpan[i];
                    if (ro.Extras?.Polygon is { } polyState)
                    {
                        RecordPrefixSlot(polyState.Texture0.Slot);
                        RecordPrefixSlot(polyState.Texture1.Slot);
                    }
                    else if (ro.SourceSlot is { } slot)
                    {
                        RecordPrefixSlot(slot);
                    }
                }
                _scene.SnapshotStaticPrefixCount = prefixCount;
                _scene.SnapshotPrefixMaxHandle = prefixCount > 0 ? targetSpan[prefixCount - 1].Handle : long.MinValue;
                _scene.SnapshotPrefixInvalidated = prefixCount == 0;
                _scene.SnapshotDirtyMinHandle = long.MaxValue;
                _scene.SnapshotHasSrcOneShot = anySrcOneShot;
                _scene.SnapshotPrefixVersion = System.Threading.Interlocked.Increment(ref s_snapshotPrefixVersionCounter);
                _scene.SnapshotCacheGen = _mutationGeneration;
                _scene.SnapshotCacheCanReuse = true;
                int count = target.Count;
                CollectionsMarshal.SetCount(list, count);
                targetSpan.CopyTo(CollectionsMarshal.AsSpan(list));
            }
            else
            {
                if (!ReferenceEquals(target, list))
                {
                    int count = target.Count;
                    CollectionsMarshal.SetCount(list, count);
                    CollectionsMarshal.AsSpan(target).CopyTo(CollectionsMarshal.AsSpan(list));
                    target.Clear();
                }
                dynamicSlots.Clear();
                _scene.SnapshotCacheGen = -1;
                _scene.SnapshotCacheCanReuse = false;
                _scene.SnapshotStaticPrefixCount = 0;
                _scene.SnapshotPrefixMaxHandle = long.MinValue;
                _scene.SnapshotPrefixInvalidated = true;
                _scene.SnapshotDirtyMinHandle = long.MaxValue;
                _scene.SnapshotHasSrcOneShot = false;
            }

            // The polygons and Live2D records whose handles are at most handle, in the walk's order.
            void SnapshotUpTo(long handle)
            {
                while (true)
                {
                    bool model = nextLive2D < live2D.Count && live2D[nextLive2D] <= handle;
                    bool polygon = nextPolygon < polygons.Count && polygons[nextPolygon] <= handle;
                    if (model && (!polygon || live2D[nextLive2D] <= polygons[nextPolygon]))
                        SnapshotLive2D(live2D[nextLive2D++], nowMs, target, usingPool);
                    else if (polygon)
                    {
                        long polyHandle = polygons[nextPolygon++];
                        GfxPolygon poly = _scene.Polygons[polyHandle];
                        if (!poly.Made) continue;
                        bool polyDynamic = poly.FadeEnabled;
                        if (polyDynamic && polyHandle < firstDynamicHandle)
                            firstDynamicHandle = polyHandle;
                        bool polyPool = polyDynamic ? usingPool : (!canReuseCache && usingPool);
                        if (canReuseCache && polyDynamic)
                            dynamicSlots.Add(new DynamicSnapshotSlot(target.Count, polyHandle, null, poly));
                        target.Add(BuildPolygonRenderObject(polyHandle, poly, nowMs, poolExtras: polyPool));
                    }
                    else return;
                }
            }
        }
        finally
        {
            if (usingPool) _extrasPool.ClearTrailingReferences();
            if (enteredPool) _extrasPool.ExitPooled();
        }
    }

    private void RecordPrefixSlot(int slot)
    {
        if (slot < 0) return;
        if ((uint)slot < 1024u)
            _scene.SnapshotPrefixSlotMask[slot >> 6] |= 1UL << (slot & 63);
        else
            _scene.SnapshotPrefixUsesOutOfRangeSlot = true;
    }

    private static int FirstHandleIndexGreaterThan(List<long> sorted, long handle)
    {
        if (sorted.Count == 0 || handle == long.MaxValue) return sorted.Count;
        int idx = sorted.BinarySearch(handle);
        return idx >= 0 ? idx + 1 : ~idx;
    }
}
