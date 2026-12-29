using System.Runtime.CompilerServices;

namespace Ome.Engine.Model;

public sealed partial class GfxState
{
    public sealed class GfxObject
    {
        // The native numbered-save record contains several full transform matrices and reserved fields
        // beyond the port's semantic model. Preserve the decoded bytes so a native load/save round trip
        // does not erase state that the port has not modeled yet; known fields are patched by the codec.
        public byte[]? NativePersistenceRecord;
        // Native float32 fields (obj+0x18, +0x24, the translation of +0x16c); SYS4422 sets them from integers.
        public (double X, double Y, double Z) V18, V24, V16c;
        public long Color = 0xffffffff; // native gfx_object_init_default obj+0x60: identity packed ARGB
        public bool HasColor;   // true once op 0x202/0x203 set a color/alpha modulation on this object
        public long StaticColorMode; // op 0x203 operand 2 -> obj+0x30; mode 2 is transition alpha/identity

        /// <summary>Whether the object's colour mode is native's default path, mode 0's. The blit branches on
        /// modes 1, 2 and 3 alone and draws every other value as mode 0 (4.24J's gfx_object_blit_d3d9@0x4774c0,
        /// 4.24N's @0x478790, 4.38D's gfx_draw_surface_through_sprite@0x48c6d0). Verita's DRAWMAP hides a map unit
        /// with a post-bind alpha 0 whose mode is another table's value, 15 to 300 (DRAWMAP@0x8c1).</summary>
        public bool DefaultColorMode => IsDefaultColorMode(StaticColorMode);

        /// <summary>Whether colour mode <paramref name="mode"/> (obj+0x30) draws as mode 0.</summary>
        public static bool IsDefaultColorMode(long mode) => mode is not (1 or 2 or 3);
        // Op 0x202 one-shot packed-color channel: current +0x60, target +0x64, delay +0x38,
        // duration +0x4c. It shares obj+0x34's start timestamp with the one-shot matrix channels.
        public long OneShotColorTarget = -1, ColorDelayMs, ColorDurationMs;
        public bool OneShotColorEnabled;
        // Once op 0x202 arms this object's color channel, its sampled/current ARGB is consumed as D3D
        // opacity + multiplicative modulation even after the target commits. This distinguishes ADV chrome
        // fades from a static mode-0 0x203 such as a CG initialized with 0x00ffffff (opaque identity).
        public bool OneShotColorBlend;
        // A mode-0 static color written after draw-texture binds an object consumes packed alpha as
        // opacity. FIELD uses this to suppress a bound idle unit, and CALLBACK_SETTING uses it when
        // rebuilding the ADV backing after CONFIG. A later draw-texture rebind clears the latch.
        public bool PostBindStaticColorBlend;

        // ---- src-rect / spritesheet-cell channels (op 0x239 one-shot, op 0x231 looping animation).
        // Native obj+0x238 is the TOTAL FRAME COUNT and +0x23c is the COLUMN COUNT, shared by both. Each
        // frame keeps draw-texture's original source-rect size; those operands are not a grid to divide
        // it by. The looping channel's period is obj+0x230 and its start +0x21c. The one-shot channel is
        // the fifth finite channel: delay +0x48, duration +0x5c, the shared start +0x34, and its flags
        // +0x234 (bit 0 commits the last cell at the end, else the source rect collapses to empty; bit 1
        // draws the base cell during the delay, else nothing is drawn). ----
        public long SrcFrameCount = 1, SrcColumns = 1, SrcOneShotFlags, SrcPeriod, SrcStart = -1;
        public bool SrcAnim;
        public long SrcDelayMs, SrcDurationMs;
        public bool SrcOneShotEnabled;
        // The one-shot channel ended without flag bit 0: native collapses obj+0x8..+0x14 to an empty rect, so
        // the object draws nothing until draw-texture binds it again. Kept apart from SrcRect because the
        // port reads a zero width or height as "the whole surface".
        public bool SrcCollapsed;
        // ---- animated color/glow channel (op 0x232). Interpolator COLOR channel: period obj+0x220,
        // start obj+0x20c, target obj+0x240 — PING-PONG (distinct from static 0x202/0x203). ----
        public long ColorPeriod, ColorStart = -1, ColorTarget;
        public bool ColorAnim;
        // draw-texture bind (gfx_object_bind_draw): the surface to draw + its source rect + the visible flag.
        // Native gfx_object_init_default zeroes obj+4. On SYS4422, querying an object created by a geometry/animation
        // setter therefore returns slot 0 even before draw-texture binds it; only an absent object returns -1.
        // SYS4433's query also returns -1 until draw-texture sets Visible (QuerySlot).
        public int SourceSlot;
        public (int X, int Y, int W, int H) SrcRect;
        public bool Visible;

        // ---- independent one-shot matrix channels (gfx_object_apply_transform_channels@0x472f00). ----
        // obj+0x68: native's six transform setters (current and channel, scale/rotation/translation) write 1 and
        // object init writes 0. No gfx path reads it; it reaches the save record.
        public bool TransformMarked;
        // Scale: current obj+0x6c, target obj+0xac, delay obj+0x3c, duration obj+0x50.
        public (double X, double Y, double Z) ScaleCurrent = (1, 1, 1), ScaleTarget = (1, 1, 1);
        public long ScaleDelayMs, ScaleDurationMs;
        public bool ScaleEnabled;
        // Translation: current obj+0x16c, target obj+0x1ac, delay obj+0x44, duration obj+0x58.
        public (double X, double Y, double Z) TranslationCurrent, TranslationTarget;
        public long TranslationDelayMs, TranslationDurationMs;
        public bool TranslationEnabled;
        public (double X, double Y, double Z, double Angle) RotationCurrent;
        public (double X, double Y, double Z, double Angle) RotationTarget;
        // SYS4433 appends the last evaluated axis and radian angle to its native save record.
        // Null means no evaluated/imported cache exists yet; persistence derives it from current.
        public (double X, double Y, double Z, double Radians)? EvaluatedRotationCache;
        public long RotationDelayMs, RotationDurationMs;
        public bool RotationChannelEnabled;
        // Op 0x242 writes obj+0x2d0. Bit 0 detaches the finite one-shot group from the blocking-dirty
        // service and protects it from op 0x243's global force-completion request until natural completion.
        public long OneShotAnimationControlFlags;
        // Shared matrix-channel start timestamp obj+0x34, seeded from retained-gfx owner+0xb550
        // (EngineCtx+0x51b64).
        public long OneShotStartMs = -1;

        // Op 0x234 is a separate cyclic rotation channel (period obj+0x228, axis obj+0x244..0x24c).
        public long RotationPeriodMs;
        public (double X, double Y, double Z) RotationAxis;
        public bool RotationEnabled;
        public long RotationStartMs = -1;

        // Op 0x233 is a separate cyclic scale channel (period obj+0x224, target matrix obj+0x250).
        public long ScaleCyclePeriodMs;
        public (double X, double Y, double Z) ScaleCycleTarget = (1, 1, 1);
        public bool ScaleCycleEnabled;
        public long ScaleCycleStartMs = -1;

        // Op 0x235 is a separate cyclic translation channel (period obj+0x22c, target matrix obj+0x290).
        // Op 0x264 drives the same channel with a one-way sawtooth phase [0, 1) instead of triangular ping-pong.
        public long TranslationCyclePeriodMs;
        public (double X, double Y, double Z) TranslationCycleTarget;
        public bool TranslationCycleEnabled;
        public bool TranslationCycleSawtooth;
        public long TranslationCycleStartMs = -1;
    }

    public long CurrentObject { get => _scene.CurrentObject; private set => _scene.CurrentObject = value; }

    /// <summary>Live geometry objects and the surface slot they draw from — for the CLI gfx oracle.</summary>
    public IEnumerable<(long Handle, int Slot)> Objects
    {
        get { foreach (var kv in _scene.Objects) yield return (kv.Key, kv.Value.SourceSlot); }
    }

    public GfxObject GetOrCreate(long handle) => GetOrCreate(handle, animFlagsMayChange: true);

    private GfxObject GetOrCreate(long handle, bool animFlagsMayChange)
    {
        bool created = false;
        if (!_scene.Objects.TryGetValue(handle, out var o))
        {
            o = new GfxObject();
            _scene.Objects[handle] = o;
            InsertOrderedHandle(handle);
            created = true;
        }
        CurrentObject = handle;
        MarkHandleMutation(handle, animFlagsMayChange || created);
        return o;
    }


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Vec3BitsEqual((double X, double Y, double Z) a, (double X, double Y, double Z) b)
        => BitConverter.DoubleToInt64Bits(a.X) == BitConverter.DoubleToInt64Bits(b.X)
           && BitConverter.DoubleToInt64Bits(a.Y) == BitConverter.DoubleToInt64Bits(b.Y)
           && BitConverter.DoubleToInt64Bits(a.Z) == BitConverter.DoubleToInt64Bits(b.Z);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Vec4BitsEqual((double X, double Y, double Z, double W) a, (double X, double Y, double Z, double W) b)
        => BitConverter.DoubleToInt64Bits(a.X) == BitConverter.DoubleToInt64Bits(b.X)
           && BitConverter.DoubleToInt64Bits(a.Y) == BitConverter.DoubleToInt64Bits(b.Y)
           && BitConverter.DoubleToInt64Bits(a.Z) == BitConverter.DoubleToInt64Bits(b.Z)
           && BitConverter.DoubleToInt64Bits(a.W) == BitConverter.DoubleToInt64Bits(b.W);

    public void SetObjectAnchor(long handle, (double X, double Y, double Z) anchor)
    {
        if (_scene.Objects.TryGetValue(handle, out GfxObject? existing)
            && Vec3BitsEqual(existing.V18, anchor))
        {
            CurrentObject = handle;
            return;
        }
        GetOrCreate(handle, animFlagsMayChange: false).V18 = anchor;
    }

    /// <summary>Op 0x257 (gfx_object_range_set_anchor@0x49de80 in AGE 4.48I, the same code since 4.38D): the anchor
    /// of every object that exists in [<paramref name="first"/>, <paramref name="first"/> + <paramref name="count"/>),
    /// as op 0x217 sets one; it makes none.</summary>
    public void SetObjectAnchorRange(long first, long count, (double X, double Y, double Z) anchor)
    {
        if (TryGetOrderedHandleRange(first, count, out int startIdx, out int endIdx))
        {
            List<long> ordered = _scene.OrderedObjectHandles;
            long minMutatedHandle = 0;
            bool mutated = false;
            for (int i = startIdx; i < endIdx; i++)
            {
                long handle = ordered[i];
                if (_scene.Objects.TryGetValue(handle, out GfxObject? o) && !Vec3BitsEqual(o.V18, anchor))
                {
                    o.V18 = anchor;
                    if (!mutated)
                    {
                        minMutatedHandle = handle;
                        mutated = true;
                    }
                }
            }
            if (mutated) MarkHandleMutation(minMutatedHandle, animFlagsMayChange: false);
            return;
        }
    }

    public void SetObjectPosition(long handle, (double X, double Y, double Z) position)
    {
        if (_scene.Objects.TryGetValue(handle, out GfxObject? existing)
            && Vec3BitsEqual(existing.V24, position))
        {
            CurrentObject = handle;
            return;
        }
        GetOrCreate(handle, animFlagsMayChange: false).V24 = position;
    }

    /// <summary>Op 0x229: reset the embedded range transform, select [first, first+count), and set its
    /// anchor/pivot. This does not create or mutate an ordinary retained object.</summary>
    public void SetRangeTransform(long first, long count, (double X, double Y, double Z) anchor)
    {
        _scene.RangeTransformFirst = first;
        _scene.RangeTransformCount = System.Math.Max(0, count);
        _scene.RangeTransform = new GfxObject { V18 = anchor };
        MarkRetainedMutation();
    }

    /// <summary>Op 0x22a: immediately replace the embedded range transform's current scale.</summary>
    public void SetRangeScaleCurrent((double X, double Y, double Z) percent)
    {
        _scene.RangeTransform.TransformMarked = true;   // owner+0x490, the embedded record's +0x68
        _scene.RangeTransform.ScaleCurrent = (percent.X / 100.0, percent.Y / 100.0, percent.Z / 100.0);
        MarkRetainedMutation();
    }

    /// <summary>Op 0x22c: immediately replace the embedded range transform's current translation.</summary>
    public void SetRangeTranslationCurrent((double X, double Y, double Z) translation)
    {
        _scene.RangeTransform.TransformMarked = true;
        _scene.RangeTransform.TranslationCurrent = translation;
        MarkRetainedMutation();
    }

    /// <summary>Op 0x22d: arm the range transform's delayed one-shot scale target.</summary>
    public void SetRangeScaleChannel(long delayMs, long durationMs, (double X, double Y, double Z) percent)
    {
        _scene.RangeTransform.TransformMarked = true;
        _scene.RangeTransform.ScaleDelayMs = delayMs;
        _scene.RangeTransform.ScaleDurationMs = durationMs;
        _scene.RangeTransform.ScaleTarget = (percent.X / 100.0, percent.Y / 100.0, percent.Z / 100.0);
        _scene.RangeTransform.ScaleEnabled = durationMs > 0;
        _scene.RangeTransform.OneShotStartMs = -1;
        MarkRetainedMutation();
    }

    /// <summary>Op 0x22e: arm the range transform's delayed one-shot axis-angle rotation target.</summary>
    public void SetRangeRotationChannel(long delayMs, long durationMs,
                                        (double X, double Y, double Z) axis, double angleDegrees)
    {
        _scene.RangeTransform.TransformMarked = true;
        _scene.RangeTransform.RotationDelayMs = delayMs;
        _scene.RangeTransform.RotationDurationMs = durationMs;
        _scene.RangeTransform.RotationTarget = (axis.X, axis.Y, axis.Z, angleDegrees);
        _scene.RangeTransform.RotationChannelEnabled = durationMs > 0;
        _scene.RangeTransform.OneShotStartMs = -1;
        MarkRetainedMutation();
    }

    /// <summary>Op 0x22f: arm the selected retained-gfx range transform's delayed one-shot
    /// translation target. FIELD uses this channel to pan the world while its ordinary minimap object
    /// runs a matching op-0x220 translation.</summary>
    public void SetRangeTranslationChannel(long delayMs, long durationMs,
                                           (double X, double Y, double Z) target)
    {
        _scene.RangeTransform.TransformMarked = true;
        _scene.RangeTransform.TranslationDelayMs = delayMs;
        _scene.RangeTransform.TranslationDurationMs = durationMs;
        _scene.RangeTransform.TranslationTarget = target;
        _scene.RangeTransform.TranslationEnabled = durationMs > 0;
        _scene.RangeTransform.OneShotStartMs = -1;
        MarkRetainedMutation();
    }

    /// <summary>Op 0x21d: clone the native 0x2d4-byte retained-object record from source to destination.</summary>
    /// <remarks>AGE 4.38D's worker (0x494880) clones the source handle's polygon record too, whether or not the handle
    /// has an object, and 4.60B's (gfx_object_clone@0x4ac0d0) its Live2D record; none clones a model of 4.43B's map.
    /// </remarks>
    public bool CloneObject(long sourceHandle, long destinationHandle)
    {
        bool cloned = false;
        if (_scene.Objects.TryGetValue(sourceHandle, out var s))
        {
            bool destinationIsNew = !_scene.Objects.ContainsKey(destinationHandle);
            _scene.Objects[destinationHandle] = CloneState(s);
            if (destinationIsNew) InsertOrderedHandle(destinationHandle);
            CurrentObject = destinationHandle;
            cloned = true;
        }
        if (_scene.Polygons.TryGetValue(sourceHandle, out GfxPolygon? polygon))
        {
            GetOrCreatePolygon(destinationHandle);
            _scene.Polygons[destinationHandle] = polygon.Clone();
            cloned = true;
        }
        bool clonedLive2D = false;
        if (_scene.Live2DModels.TryGetValue(sourceHandle, out GfxModel? live2D))
        {
            _scene.Live2DModels[destinationHandle] = live2D.Clone();
            cloned = true;
            clonedLive2D = true;
        }
        if (clonedLive2D) MarkRetainedMutation();
        else if (cloned) MarkHandleMutation(destinationHandle);
        return cloned;
    }

    /// <summary>Op 0x214: exchange the complete retained-object records at two handles. If exactly
    /// one handle exists, move its record to the missing handle; if neither exists, retain no records.</summary>
    public void SwapObjects(long firstHandle, long secondHandle)
    {
        if (firstHandle == secondHandle)
        {
            MarkFrameDirtyOnly();
            return;
        }

        bool hasFirst = _scene.Objects.TryGetValue(firstHandle, out var first);
        bool hasSecond = _scene.Objects.TryGetValue(secondHandle, out var second);
        if (hasFirst && hasSecond)
        {
            _scene.Objects[firstHandle] = CloneState(second!);
            _scene.Objects[secondHandle] = CloneState(first!);
        }
        else if (hasFirst)
        {
            _scene.Objects.Remove(firstHandle);
            _scene.Objects[secondHandle] = CloneState(first!);
            RemoveOrderedHandle(firstHandle);
            InsertOrderedHandle(secondHandle);
        }
        else if (hasSecond)
        {
            _scene.Objects.Remove(secondHandle);
            _scene.Objects[firstHandle] = CloneState(second!);
            RemoveOrderedHandle(secondHandle);
            InsertOrderedHandle(firstHandle);
        }
        MarkHandleMutation(System.Math.Min(firstHandle, secondHandle));
    }

    /// <summary>The live object.</summary>
    public GfxObject? TryGet(long handle)
    {
        return _scene.Objects.TryGetValue(handle, out var o) ? o : null;
    }

    /// <summary>A present object's source slot (obj+4).</summary>
    public bool TryGetSourceSlot(long handle, out int slot)
    {
        if (_scene.Objects.TryGetValue(handle, out var o))
        {
            slot = o.SourceSlot;
            return true;
        }
        slot = 0;
        return false;
    }

    /// <summary>Op 0x215: look up <paramref name="handle"/> in the retained gfx-object map and return obj+4,
    /// the live source-surface slot written by draw-texture, or -1 when the object is absent.
    /// <paramref name="unboundReadsAbsent"/> selects SYS4433's worker (Kamidori 4.33F/4.33G 0x486120). It also
    /// returns -1 when flag bit 0 (<see cref="GfxObject.Visible"/>, set by draw-texture) is clear, as on an
    /// object a color or geometry setter created. SYS4422's gfx_object_query_source_slot@0x47f280 returns obj+4,
    /// slot 0 by default, for any present object.</summary>
    public int QuerySlot(long handle, bool unboundReadsAbsent = false)
    {
        return _scene.Objects.TryGetValue(handle, out var o) && (o.Visible || !unboundReadsAbsent) ? o.SourceSlot : -1;
    }

    /// <summary>Opcode 0x216 reads the live surface record's resource id (owner+0x700), not an object field or the
    /// texture. A texture kept across op 0x9 therefore reads -1 once the reset has cleared its record.
    /// Both native handlers (SYS4422 0x42a0f0, SYS4433 0x42b010) index owner+0x700+slot*0x14 with no bounds check.
    /// Scripts pass op 0x215's -1 ("no such object") straight through: Kamidori ALLMAP@0x506 and SAVE@0xbda
    /// query object 0xcb2a's slot and test only for zero. Slot -1 reads owner+0x6ec, a word nothing writes, so
    /// native returns 0. Slots 1000..1999 land in the page snapshot table at owner+0x5520. Any other slot reads
    /// unrelated manager memory, which is not modeled.</summary>
    public long QueryField(long idx)
    {
        if (idx is >= 0 and < SurfaceRecordCount)
            return _scene.SurfaceRecords[(int)idx * SurfaceRecordDwords + RecordResourceId];
        if (idx is >= SurfaceRecordCount and < 2 * SurfaceRecordCount)
            return _scene.SurfaceRecordSnapshot[((int)idx - SurfaceRecordCount) * SurfaceRecordDwords + RecordResourceId];
        return idx == -1 ? 0 : -1;
    }

    public void Release(long handle)
    {
        bool removedTransition = RemoveSurfaceTransitionsByCommandKey(
                                     handle, handle == long.MaxValue ? long.MaxValue : handle + 1,
                                     includesMax: handle == long.MaxValue)
                                 | _scene.RadialBlurTransitions.Remove(handle)
                                 | _scene.DirectionalBlurTransitions.Remove(handle)
                                 | _scene.PatternedSurfaceTransitions.Remove(handle);
        // AGE 4.38D's erase workers (0x4942a0, 0x494440) take the handle out of the polygon map too, 4.43B's
        // (0x49a6d0, 0x49a8a0) out of the model map as well, and 4.60B's (gfx_object_erase@0x4ab950) out of the Live2D
        // map.
        bool removedPolygon = RemovePolygon(handle);
        bool removedModel = _scene.Models.Remove(handle) | _scene.Live2DModels.Remove(handle);
        if (_scene.Objects.Remove(handle))
        {
            int index = _scene.OrderedObjectHandles.BinarySearch(handle);
            if (index >= 0) _scene.OrderedObjectHandles.RemoveAt(index);
            if (removedTransition || removedModel) MarkRetainedMutation();
            else MarkHandleMutation(handle);
        }
        else if (removedTransition || removedModel) MarkRetainedMutation();
        else if (removedPolygon) MarkHandleMutation(handle, animFlagsMayChange: false);
    }

    /// <summary>Op 0x1f7 semantics (native gfx_object_erase_range @0x47d8b0): erase handles in
    /// [handle, handle+count) when count>1, else just <paramref name="handle"/>. It is a teardown/erase,
    /// NOT a create — objects are created lazily by the geometry SET ops (gfx_object_get_or_create).</summary>
    public void EraseRange(long handle, long count)
    {
        // Retained-object cleanup (native gfx_object_erase): removes the object from the map, so it stops
        // compositing next frame. Faithful to the engine (the render loop iterates the retained-object map).
        if (count <= 1)
        {
            Release(handle);
            return;
        }

        bool includesMax = handle > long.MaxValue - count;
        long endExclusive = includesMax ? long.MaxValue : handle + count;

        bool removedObj = RemoveSortedRange(_scene.Objects, _scene.OrderedObjectHandles, handle, endExclusive, includesMax);
        bool removedPoly = RemoveSortedRange(_scene.Polygons, _scene.OrderedPolygonHandles, handle, endExclusive, includesMax);
        bool removedGlobal = RemoveSurfaceTransitionsByCommandKey(handle, endExclusive, includesMax);
        removedGlobal |= RemoveDictionaryRange(_scene.RadialBlurTransitions, handle, endExclusive, includesMax);
        removedGlobal |= RemoveDictionaryRange(_scene.DirectionalBlurTransitions, handle, endExclusive, includesMax);
        removedGlobal |= RemoveDictionaryRange(_scene.PatternedSurfaceTransitions, handle, endExclusive, includesMax);
        removedGlobal |= RemoveDictionaryRange(_scene.Models, handle, endExclusive, includesMax);
        removedGlobal |= RemoveDictionaryRange(_scene.Live2DModels, handle, endExclusive, includesMax);
        if (removedGlobal) MarkRetainedMutation();
        else if (removedObj || removedPoly) MarkHandleMutation(handle, animFlagsMayChange: removedObj);
    }

    private static bool RemoveSortedRange<TValue>(
        Dictionary<long, TValue> map, List<long> ordered, long start, long endExclusive, bool includesMax)
    {
        int total = ordered.Count;
        if (total == 0) return false;
        int startIdx = ordered.BinarySearch(start);
        if (startIdx < 0) startIdx = ~startIdx;
        if (startIdx >= total) return false;

        int endIdx;
        if (includesMax)
        {
            endIdx = total;
        }
        else
        {
            endIdx = ordered.BinarySearch(startIdx, total - startIdx, endExclusive, Comparer<long>.Default);
            if (endIdx < 0) endIdx = ~endIdx;
        }
        if (endIdx <= startIdx) return false;

        for (int i = startIdx; i < endIdx; i++)
            map.Remove(ordered[i]);
        ordered.RemoveRange(startIdx, endIdx - startIdx);
        return true;
    }

    private static bool RemoveDictionaryRange<TValue>(
        Dictionary<long, TValue> map, long start, long endExclusive, bool includesMax)
    {
        int dictCount = map.Count;
        if (dictCount == 0) return false;
        if (!includesMax && (ulong)(endExclusive - start) <= (ulong)dictCount)
        {
            bool removed = false;
            for (long h = start; h < endExclusive; h++)
                if (map.Remove(h)) removed = true;
            return removed;
        }

        long[]? rented = null;
        Span<long> matches = dictCount <= 64
            ? stackalloc long[64]
            : (rented = System.Buffers.ArrayPool<long>.Shared.Rent(dictCount));
        int matchCount = 0;
        try
        {
            foreach (long key in map.Keys)
            {
                if (key >= start && (includesMax || key < endExclusive))
                    matches[matchCount++] = key;
            }
            for (int i = 0; i < matchCount; i++)
                map.Remove(matches[i]);
            return matchCount > 0;
        }
        finally
        {
            if (rented != null) System.Buffers.ArrayPool<long>.Shared.Return(rented);
        }
    }

    /// <summary>Op 0x1f6: clear every retained gfx-object record without releasing surface resources.</summary>
    public void ClearRetainedObjects()
    {
        _scene.Objects.Clear();
        _scene.OrderedObjectHandles.Clear();
        _scene.Polygons.Clear();            // AGE 4.38D's worker (0x494100) releases and clears the polygon map too
        _scene.OrderedPolygonHandles.Clear();
        _scene.Models.Clear();              // and 4.43B's (0x49a530) the model map (gfx_model_map_clear@0x498c80)
        _scene.Live2DModels.Clear();        // and 4.60B's (0x4ab7a0) the Live2D map too; the slots stay loaded
        _scene.SurfaceTransitions.Clear();
        _scene.RadialBlurTransitions.Clear();
        _scene.DirectionalBlurTransitions.Clear();
        _scene.PatternedSurfaceTransitions.Clear();
        CurrentObject = 0;
        ClearAnimationServiceForObjectClear();
        MarkRetainedMutation();
    }

    private bool RemoveSurfaceTransitionsByCommandKey(long start, long endExclusive, bool includesMax)
    {
        int count = _scene.SurfaceTransitions.Count;
        if (count == 0) return false;
        int[]? rented = null;
        Span<int> slots = count <= 16
            ? stackalloc int[16]
            : (rented = System.Buffers.ArrayPool<int>.Shared.Rent(count));
        int matchCount = 0;
        try
        {
            foreach (var pair in _scene.SurfaceTransitions)
            {
                long key = pair.Value.CommandKey;
                if (key >= start && (includesMax || key < endExclusive))
                    slots[matchCount++] = pair.Key;
            }
            for (int i = 0; i < matchCount; i++)
                _scene.SurfaceTransitions.Remove(slots[i]);
            return matchCount > 0;
        }
        finally
        {
            if (rented != null) System.Buffers.ArrayPool<int>.Shared.Return(rented);
        }
    }

    /// <summary>retained_gfx_objects_clear@0x47cab0 (op 0x1f6 and scene_context_init_reset): op 0x238's window
    /// ends, and the service flags clear only when bit 16 asks.</summary>
    private void ClearAnimationServiceForObjectClear()
    {
        AnimClockDurationTicks = 0;
        _animClockStartMs = -1;
        AnimClockGeneration++;
        if ((AnimationServiceFlags & AnimationServiceFlagsOneShot) != 0) AnimationServiceFlags = 0;
    }

    private static GfxObject CloneState(GfxObject s)
        => new()
        {
            NativePersistenceRecord = s.NativePersistenceRecord?.ToArray(),
            V18 = s.V18, V24 = s.V24, V16c = s.V16c,
            Color = s.Color, HasColor = s.HasColor, StaticColorMode = s.StaticColorMode,
            OneShotColorTarget = s.OneShotColorTarget, ColorDelayMs = s.ColorDelayMs,
            ColorDurationMs = s.ColorDurationMs, OneShotColorEnabled = s.OneShotColorEnabled,
            OneShotColorBlend = s.OneShotColorBlend, PostBindStaticColorBlend = s.PostBindStaticColorBlend,
            SrcFrameCount = s.SrcFrameCount, SrcColumns = s.SrcColumns, SrcOneShotFlags = s.SrcOneShotFlags,
            SrcDelayMs = s.SrcDelayMs, SrcDurationMs = s.SrcDurationMs, SrcOneShotEnabled = s.SrcOneShotEnabled,
            SrcCollapsed = s.SrcCollapsed,
            SrcPeriod = s.SrcPeriod, SrcStart = s.SrcStart, SrcAnim = s.SrcAnim,
            ColorPeriod = s.ColorPeriod, ColorStart = s.ColorStart, ColorTarget = s.ColorTarget,
            ColorAnim = s.ColorAnim, SourceSlot = s.SourceSlot, SrcRect = s.SrcRect, Visible = s.Visible,
            TransformMarked = s.TransformMarked,
            ScaleCurrent = s.ScaleCurrent, ScaleTarget = s.ScaleTarget,
            ScaleDelayMs = s.ScaleDelayMs, ScaleDurationMs = s.ScaleDurationMs, ScaleEnabled = s.ScaleEnabled,
            TranslationCurrent = s.TranslationCurrent, TranslationTarget = s.TranslationTarget,
            TranslationDelayMs = s.TranslationDelayMs, TranslationDurationMs = s.TranslationDurationMs,
            TranslationEnabled = s.TranslationEnabled,
            RotationCurrent = s.RotationCurrent, RotationTarget = s.RotationTarget,
            EvaluatedRotationCache = s.EvaluatedRotationCache,
            RotationDelayMs = s.RotationDelayMs, RotationDurationMs = s.RotationDurationMs,
            RotationChannelEnabled = s.RotationChannelEnabled,
            OneShotAnimationControlFlags = s.OneShotAnimationControlFlags,
            OneShotStartMs = s.OneShotStartMs,
            RotationPeriodMs = s.RotationPeriodMs, RotationAxis = s.RotationAxis,
            RotationEnabled = s.RotationEnabled, RotationStartMs = s.RotationStartMs,
            ScaleCyclePeriodMs = s.ScaleCyclePeriodMs, ScaleCycleTarget = s.ScaleCycleTarget,
            ScaleCycleEnabled = s.ScaleCycleEnabled, ScaleCycleStartMs = s.ScaleCycleStartMs,
            TranslationCyclePeriodMs = s.TranslationCyclePeriodMs,
            TranslationCycleTarget = s.TranslationCycleTarget,
            TranslationCycleEnabled = s.TranslationCycleEnabled,
            TranslationCycleSawtooth = s.TranslationCycleSawtooth,
            TranslationCycleStartMs = s.TranslationCycleStartMs,
        };

    /// <summary>draw-texture bind (gfx_object_bind_draw): object <paramref name="handle"/> draws surface
    /// <paramref name="slot"/>'s rect at (dstX,dstY) and becomes visible.</summary>
    public void BindDraw(long handle, int slot, int sx, int sy, int w, int h, int dstX, int dstY)
    {
        (double X, double Y, double Z) pos = (dstX, dstY, 0);
        if (_scene.Objects.TryGetValue(handle, out GfxObject? existing)
            && existing.SourceSlot == slot
            && existing.SrcRect == (sx, sy, w, h)
            && !existing.SrcCollapsed
            && Vec3BitsEqual(existing.V24, pos)
            && existing.Visible
            && !existing.PostBindStaticColorBlend)
        {
            CurrentObject = handle;
            return;
        }
        var o = GetOrCreate(handle);
        o.SourceSlot = slot; o.SrcRect = (sx, sy, w, h); o.SrcCollapsed = false; o.V24 = pos; o.Visible = true;
        o.PostBindStaticColorBlend = false;
    }

    /// <summary>Ops 0x13a/0x2da: replace one of the ten styles. Returns false for an index outside them (the
    /// interpreter checks it first).</summary>
    public bool RegisterNumericGlyphStyle(int styleIndex, int surfaceSlot, int atlasX, int atlasY,
                                          int digitWidth, int digitHeight,
                                          int sourceCellSpacing = 0,
                                          int destinationCellSpacing = 0)
    {
        if ((uint)styleIndex >= (uint)_scene.NumericGlyphStyles.Length) return false;
        _scene.NumericGlyphStyles[styleIndex] =
            new NumericGlyphStyle(surfaceSlot, atlasX, atlasY, digitWidth, digitHeight,
                                  sourceCellSpacing, destinationCellSpacing);
        return true;
    }

    /// <summary>Read one registered numeric-glyph style (used by SYS3 direct-surface op 0x13b).</summary>
    public bool TryGetNumericGlyphStyle(int styleIndex, out NumericGlyphStyle style)
    {
        if ((uint)styleIndex < (uint)_scene.NumericGlyphStyles.Length
            && _scene.NumericGlyphStyles[styleIndex].Registered)
        {
            style = _scene.NumericGlyphStyles[styleIndex];
            return true;
        }
        style = default;
        return false;
    }

    /// <summary>Op 0x23b: erase a destination handle range, split a signed 32-bit value into decimal
    /// digits, and bind one retained object per displayed atlas cell. Returns false, erasing nothing, for an
    /// unregistered style or one outside the ten, as the native handler skips it after its trace.</summary>
    public bool DrawDecimalGlyphs(long baseHandle, int styleIndex, int value, int x, int y,
                                  int digitCapacity, int flags)
    {
        if ((uint)styleIndex >= (uint)_scene.NumericGlyphStyles.Length
            || !_scene.NumericGlyphStyles[styleIndex].Registered) return false;

        NumericGlyphStyle style = _scene.NumericGlyphStyles[styleIndex];
        EraseRange(baseHandle, digitCapacity);
        int sourceCellAdvance = unchecked(style.DigitWidth + style.SourceCellSpacing);
        int destinationCellAdvance =
            unchecked(style.DigitWidth + style.DestinationCellSpacing);

        int remaining = value;
        int handleOffset = 0;
        int digitCount = 1;
        for (int n = remaining / 10; n != 0; n /= 10) digitCount++;

        int clampedCapacity = System.Math.Min(digitCapacity, 64);
        for (int slot = clampedCapacity - 1; slot >= 0; slot--)
        {
            int digit = remaining % 10;
            int drawX;
            bool draw;

            if ((flags & 0x2) != 0)
            {
                draw = slot == clampedCapacity - 1 || remaining != 0;
                drawX = unchecked(x + destinationCellAdvance * slot
                    - (clampedCapacity - digitCount) * destinationCellAdvance / 2);
            }
            else if ((flags & 0x4) != 0)
            {
                digitCount--;
                draw = slot == clampedCapacity - 1 || remaining != 0;
                drawX = unchecked(x + destinationCellAdvance * digitCount);
            }
            else
            {
                draw = (flags & 0x1) != 0 || slot == clampedCapacity - 1 || remaining != 0;
                drawX = unchecked(x + destinationCellAdvance * slot);
            }

            if (draw)
            {
                int srcX = unchecked(style.AtlasX + digit * sourceCellAdvance);
                BindDraw(baseHandle + handleOffset, style.SurfaceSlot,
                         srcX, style.AtlasY, style.DigitWidth, style.DigitHeight, drawX, y);
                handleOffset++;
            }
            remaining /= 10;
        }
        return true;
    }

    private void InsertOrderedHandle(long handle)
    {
        int index = _scene.OrderedObjectHandles.BinarySearch(handle);
        if (index < 0) _scene.OrderedObjectHandles.Insert(~index, handle);
    }

    private void RemoveOrderedHandle(long handle)
    {
        int index = _scene.OrderedObjectHandles.BinarySearch(handle);
        if (index >= 0) _scene.OrderedObjectHandles.RemoveAt(index);
    }
}
