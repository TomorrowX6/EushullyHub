using Ome.Engine.Devices;

namespace Ome.Engine.Model;

// AGE 4.38D's polygon objects (ops 0x320 to 0x323): a second kind of retained object, kept in a map of its own beside
// the retained objects' and keyed by the same handles. What native does with one, function by function, is in
// docs/superpowers/specs/2026-11-19-polygon-objects-design.md §2.
public sealed partial class GfxState
{
    /// <summary>One vertex as op 0x320 gives it: its place on the canvas, its own colour (0xAARRGGBB) and its texture
    /// coordinates. Native draws it pre-transformed, with a w of 1.</summary>
    public readonly record struct PolygonVertex(float X, float Y, float Z, uint Argb, float U, float V);

    /// <summary>A polygon record (native's 15 dwords; gfx_polygon_record_init@0x488f70 gives the defaults).</summary>
    public sealed class GfxPolygon
    {
        /// <summary>The vertices op 0x320 last gave, with each one's own colour.</summary>
        public PolygonVertex[] Vertices = [];
        /// <summary>Record flag 1: op 0x320 has built the vertices, so the polygon is drawn.</summary>
        public bool Made;
        /// <summary>Op 0x320's flags, bit 0: a triangle fan; otherwise a triangle strip.</summary>
        public bool Fan;
        /// <summary>Op 0x320's flags, bit 1 under AGE 4.48I's <see cref="GfxRules.PolygonTriangleLists"/>, bit 0 clear: a
        /// triangle list.</summary>
        public bool List;
        /// <summary>The surface slots of texture stages 0 and 1 (op 0x321); negative is none.</summary>
        public int TextureSlot0 = -1, TextureSlot1 = -1;
        /// <summary>Op 0x322's mode: 1 additive, 2 replace, 3 subtractive, anything else alpha.</summary>
        public int BlendMode;
        /// <summary>The polygon's colour (record +0x34), which multiplies each vertex's own. A fade starts from it.
        /// </summary>
        public uint Color = 0xffffffff;
        /// <summary>The colour the vertices were last multiplied by: native writes it into the vertex buffer when the
        /// colour is set, when the polygon is built and at each draw of a running fade past its delay, and the buffer
        /// keeps it in between. So a fade that another replaces leaves its last drawn colour showing through the new
        /// one's delay.</summary>
        public uint ShownColor = 0xffffffff;
        /// <summary>Record flag 2: a fade to <see cref="FadeTarget"/> runs (op 0x323).</summary>
        public bool FadeEnabled;
        /// <summary>The frame time of the fade's first draw, or -1 before it (native keeps 0).</summary>
        public long FadeStartMs = -1;
        public long FadeDelayMs, FadeDurationMs;
        public uint FadeTarget = 0xffffffff;

        // Level 1: unmodulated depth-clipped & winding-culled triangles, invalidated only when vertices or cullMode change.
        internal FramePolygonVertex[]? ClippedBaseVertices;
        internal int ClippedCullMode;

        // Level 2: final color-modulated geometry for the current ShownColor and BlendMode. During display LowerFrame,
        // modulated vertices ping-pong across two backing arrays matching Graphics._frames[2] lifetime so 0x323 fade
        // animations allocate zero vertex arrays per frame without aliasing in-flight frames or retained snapshots.
        internal FramePolygonGeometry? Geometry;
        internal uint GeometryColor;
        internal int GeometryBlendMode;
        internal int GeometryCullMode;
        internal bool GeometryIsPooled;
        internal FramePolygonVertex[]?[]? PingPongModulatedVertices;
        internal int PingPongIndex;
        internal long LastPingPongFrameId = -1;
        internal RenderObjectExtras? CachedStaticExtras;
        internal FramePolygonGeometry? CachedStaticGeometry;
        internal PolygonTextureState CachedStaticTex0;
        internal PolygonTextureState CachedStaticTex1;

        internal GfxPolygon Clone() => new()
        {
            Vertices = Vertices, Made = Made, Fan = Fan, List = List, TextureSlot0 = TextureSlot0,
            TextureSlot1 = TextureSlot1,
            BlendMode = BlendMode, Color = Color, ShownColor = ShownColor, FadeEnabled = FadeEnabled,
            FadeStartMs = FadeStartMs, FadeDelayMs = FadeDelayMs, FadeDurationMs = FadeDurationMs,
            FadeTarget = FadeTarget,
        };
    }

    /// <summary>The polygon record of a handle, or null.</summary>
    public GfxPolygon? TryGetPolygon(long handle) => _scene.Polygons.GetValueOrDefault(handle);

    /// <summary>How many polygon records the scene holds.</summary>
    public int PolygonCount => _scene.Polygons.Count;

    // gfx_polygon_get_or_create@0x4938f0: every polygon op makes the handle's record when it has none.
    private GfxPolygon GetOrCreatePolygon(long handle)
    {
        if (_scene.Polygons.TryGetValue(handle, out GfxPolygon? polygon)) return polygon;
        polygon = new GfxPolygon();
        _scene.Polygons[handle] = polygon;
        int index = _scene.OrderedPolygonHandles.BinarySearch(handle);
        _scene.OrderedPolygonHandles.Insert(index < 0 ? ~index : index, handle);
        return polygon;
    }

    private bool RemovePolygon(long handle)
    {
        if (!_scene.Polygons.Remove(handle)) return false;
        int index = _scene.OrderedPolygonHandles.BinarySearch(handle);
        if (index >= 0) _scene.OrderedPolygonHandles.RemoveAt(index);
        return true;
    }

    /// <summary>gfx_polygon_map_clear@0x40a760: every polygon goes. A numbered load calls it
    /// (save_data_deserialize_and_begin_restore@0x40fe90), and a save holds none.</summary>
    public void ClearPolygons()
    {
        if (_scene.Polygons.Count == 0) return;
        _scene.Polygons.Clear();
        _scene.OrderedPolygonHandles.Clear();
        MarkRetainedMutation();
    }

    /// <summary>Op 0x320 (gfx_polygon_create@0x4965c0): build the handle's polygon from <paramref name="vertices"/>.
    /// Bit 0 of <paramref name="flags"/> makes it a triangle fan, and with <paramref name="triangleLists"/> (AGE 4.48I's
    /// <see cref="GfxRules.PolygonTriangleLists"/>) bit 1 a triangle list. The record's textures, blend mode, colour
    /// and fade stay; the new vertices take the polygon's colour at once.</summary>
    public void CreatePolygon(long handle, PolygonVertex[] vertices, long flags, bool triangleLists = false)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        GfxPolygon polygon = GetOrCreatePolygon(handle);
        polygon.Vertices = vertices;
        polygon.Made = true;
        polygon.Fan = (flags & 1) == 1;
        polygon.List = !polygon.Fan && triangleLists && (flags & 2) != 0;
        polygon.ShownColor = polygon.Color;
        polygon.ClippedBaseVertices = null;
        polygon.Geometry = null;
        polygon.GeometryIsPooled = false;
        polygon.PingPongModulatedVertices = null;
        polygon.CachedStaticExtras = null;
        MarkHandleMutation(handle, animFlagsMayChange: false);
    }

    /// <summary>Op 0x321 (gfx_polygon_set_texture@0x496860): the surface slot of texture stage 0 or 1. The caller
    /// keeps <paramref name="stage"/> to those two: native writes at record +0x1c + stage * 4 unchecked.</summary>
    public void SetPolygonTexture(long handle, int stage, int surfaceSlot)
    {
        if (_scene.Polygons.TryGetValue(handle, out GfxPolygon? existing))
        {
            int current = stage == 0 ? existing.TextureSlot0 : existing.TextureSlot1;
            if (current == surfaceSlot) return;
            if (stage == 0) existing.TextureSlot0 = surfaceSlot;
            else existing.TextureSlot1 = surfaceSlot;
            MarkHandleMutation(handle, animFlagsMayChange: false);
            return;
        }
        GfxPolygon polygon = GetOrCreatePolygon(handle);
        if (stage == 0) polygon.TextureSlot0 = surfaceSlot;
        else polygon.TextureSlot1 = surfaceSlot;
        MarkHandleMutation(handle, animFlagsMayChange: false);
    }

    /// <summary>The colour ops 0x322 and 0x323 build from their alpha and RGB operands: an alpha of 0x100 or more is
    /// 0xff, and a negative alpha or RGB keeps the polygon's current one (gfx_polygon_get_color@0x4969a0, which gives
    /// 0xffffffff for a handle with no record). During a fade the current colour is the one the fade started from.
    /// </summary>
    public uint ResolvePolygonColor(long handle, long alpha, long rgb)
    {
        uint current = _scene.Polygons.TryGetValue(handle, out GfxPolygon? polygon) ? polygon.Color : 0xffffffff;
        int a = unchecked((int)alpha), c = unchecked((int)rgb);
        uint alphaByte = a >= 0x100 ? 0xff : a < 0 ? current >> 24 : (uint)a;
        uint color = c < 0 ? current : unchecked((uint)c);
        return (alphaByte << 24) | (color & 0xffffff);
    }

    /// <summary>Op 0x322 (gfx_polygon_set_color@0x4968a0): the polygon's blend mode and colour. A running fade goes
    /// on, now from this colour.</summary>
    public void SetPolygonColor(long handle, int blendMode, uint argb)
    {
        if (_scene.Polygons.TryGetValue(handle, out GfxPolygon? existing))
        {
            if (existing.BlendMode == blendMode
                && existing.Color == argb
                && existing.ShownColor == argb)
                return;
            existing.BlendMode = blendMode;
            existing.Color = argb;
            existing.ShownColor = argb;
            MarkHandleMutation(handle, animFlagsMayChange: false);
            return;
        }
        GfxPolygon polygon = GetOrCreatePolygon(handle);
        polygon.BlendMode = blendMode;
        polygon.Color = argb;
        polygon.ShownColor = argb;
        MarkHandleMutation(handle, animFlagsMayChange: false);
    }

    /// <summary>Op 0x323 (gfx_polygon_fade_color@0x496910): fade the polygon's colour to <paramref name="target"/>
    /// after a delay, over a duration. The fade starts at the polygon's next draw, from its colour: one that replaces
    /// a running fade does not start from where that one had come to.</summary>
    public void FadePolygonColor(long handle, long delayMs, long durationMs, uint target)
    {
        GfxPolygon polygon = GetOrCreatePolygon(handle);
        polygon.FadeEnabled = true;
        polygon.FadeStartMs = -1;
        polygon.FadeDelayMs = delayMs;
        polygon.FadeDurationMs = durationMs;
        polygon.FadeTarget = target;
        MarkHandleMutation(handle, animFlagsMayChange: false);
    }

    // gfx_render_polygon@0x496d10's fade, at a draw: the start is the frame time of the first draw; a duration below 1
    // only ends the fade, its target never applied; at or past the end the colour becomes the target; between the
    // delay and the end the vertices take the two colours mixed. Native compares the times as unsigned 32-bit values.
    private static void SamplePolygonFade(GfxPolygon polygon, long nowMs)
    {
        if (!polygon.FadeEnabled) return;
        if (polygon.FadeStartMs < 0) polygon.FadeStartMs = nowMs;
        int duration = unchecked((int)polygon.FadeDurationMs);
        if (duration < 1)
        {
            polygon.FadeEnabled = false;
            polygon.FadeStartMs = -1;
            return;
        }
        uint now = unchecked((uint)nowMs), start = unchecked((uint)polygon.FadeStartMs);
        uint delay = unchecked((uint)polygon.FadeDelayMs);
        if (unchecked((uint)duration + delay + start) <= now)
        {
            CommitPolygonFade(polygon);
            return;
        }
        if (unchecked(delay + start) < now)
        {
            // (float)elapsed / (float)duration, stored as a float, then each channel on the x87 stack.
            float progress = (float)((double)unchecked(now - delay - start) / duration);
            polygon.ShownColor = MixPolygonColor(polygon.Color, polygon.FadeTarget, progress);
        }
    }

    // The end of a fade, or the force flag (manager +0xb590) at a draw: the colour becomes the target.
    private static void CommitPolygonFade(GfxPolygon polygon)
    {
        polygon.Color = polygon.FadeTarget;
        polygon.ShownColor = polygon.Color;
        polygon.FadeTarget = 0xffffffff;
        polygon.FadeDelayMs = 0;
        polygon.FadeDurationMs = 0;
        polygon.FadeEnabled = false;
        polygon.FadeStartMs = -1;
    }

    // What a forced render does to a polygon it draws: a fade ends at its target, and one with a duration below 1
    // just ends. A polygon not yet built is not drawn, and keeps its fade.
    private int ForceCompletePolygonFades()
    {
        int completed = 0;
        foreach (GfxPolygon polygon in _scene.Polygons.Values)
        {
            if (!polygon.Made || !polygon.FadeEnabled) continue;
            if (unchecked((int)polygon.FadeDurationMs) < 1)
            {
                polygon.FadeEnabled = false;
                polygon.FadeStartMs = -1;
            }
            else CommitPolygonFade(polygon);
            completed++;
        }
        return completed;
    }

    // A fade that keeps an effect wait waiting (manager +0xb594): one a draw would leave running at nowMs.
    private static bool PolygonFadeRunning(GfxPolygon polygon, long nowMs)
    {
        if (!polygon.Made || !polygon.FadeEnabled) return false;
        int duration = unchecked((int)polygon.FadeDurationMs);
        if (duration < 1) return false;
        if (polygon.FadeStartMs < 0) return true;
        uint now = unchecked((uint)nowMs), start = unchecked((uint)polygon.FadeStartMs);
        return unchecked((uint)duration + unchecked((uint)polygon.FadeDelayMs) + start) > now;
    }

    /// <summary>gfx_polygon_calc_diffuse@0x48b9d0's colour at <paramref name="progress"/>: each channel is
    /// <c>target * progress + current * (1 - progress)</c>, truncated. In floats: native's x87 runs at single precision
    /// and rounds each operation to a float (engine-re.md, "The x87 runs at single precision"), so a channel that does
    /// not change can still drop by one mid-fade (127 at 0.003 gives 126).</summary>
    public static uint MixPolygonColor(uint current, uint target, float progress)
    {
        float rest = 1f - progress;
        uint mixed = 0;
        for (int shift = 24; shift >= 0; shift -= 8)
        {
            float channel = ((target >> shift) & 0xff) * progress + ((current >> shift) & 0xff) * rest;
            mixed |= (unchecked((uint)(int)channel) & 0xff) << shift;
        }
        return mixed;
    }

    /// <summary>A vertex's colour under the polygon's (gfx_polygon_calc_diffuse): each channel is the vertex's own
    /// times the polygon's, divided by 255; the colour 0xffffffff leaves it as it is.</summary>
    public static uint ModulatePolygonColor(uint vertex, uint color)
    {
        if (color == 0xffffffff) return vertex;
        uint modulated = 0;
        for (int shift = 24; shift >= 0; shift -= 8)
            modulated |= (((vertex >> shift) & 0xff) * ((color >> shift) & 0xff) / 0xff) << shift;
        return modulated;
    }

    // The polygon's triangles for a frame. A strip's triangle i is vertices i, i + 1, i + 2, a fan's is 0, i + 1, i + 2
    // and a list's 3i, 3i + 1, 3i + 2 (gfx_draw_polygon_buffer@0x490860 draws vertices / 3 of them, so a remainder is
    // not drawn); fewer than three vertices draw nothing. Built again only when the vertices, the colour shown, the
    // blend mode or the cull mode changed.
    //
    // Direct3D's defaults decide two things the engine never sets before AGE 4.48I (read and probed on native
    // 2026-11-20; engine-re.md, "Polygon objects: winding, depth, texture size and the render targets"): a triangle
    // wound counter-clockwise on screen is culled (D3DCULL_CCW; a strip's odd triangles count their first two corners
    // swapped), and only what lies at depths 0 to 1 is drawn. AGE 4.48I's op 0x340 sets the cull mode
    // (<see cref="CullMode"/>). A vertex's w is 1, so its z runs linearly across the screen and the triangle is cut at
    // those depths exactly. Native also tests each polygon's depth against the polygons before it; the port does not,
    // and draws a later polygon over an earlier one (backlog.md, "Polygons are not depth-tested").
    private FramePolygonGeometry LowerPolygon(GfxPolygon polygon, int cullMode, bool allowPingPong)
    {
        uint shownColor = polygon.ShownColor;
        if (polygon.Geometry is { } lowered
            && (!polygon.GeometryIsPooled || allowPingPong)
            && polygon.GeometryColor == shownColor
            && polygon.GeometryBlendMode == polygon.BlendMode
            && polygon.GeometryCullMode == cullMode)
            return lowered;

        FramePolygonVertex[] baseVertices = polygon.ClippedBaseVertices is { } cachedBase
            && polygon.ClippedCullMode == cullMode
            ? cachedBase
            : BuildClippedBaseVertices(polygon, cullMode);

        FramePolygonBlend blend = polygon.BlendMode switch
        {
            1 => FramePolygonBlend.Additive,
            2 => FramePolygonBlend.Replace,
            3 => FramePolygonBlend.Subtractive,
            _ => FramePolygonBlend.Alpha,
        };

        FramePolygonVertex[] finalVertices;
        bool usedPingPong = false;
        if (shownColor == 0xffffffff || baseVertices.Length == 0)
        {
            finalVertices = baseVertices;
        }
        else
        {
            uint ca = shownColor >> 24;
            uint cr = (shownColor >> 16) & 0xffu;
            uint cg = (shownColor >> 8) & 0xffu;
            uint cb = shownColor & 0xffu;
            if (allowPingPong && polygon.LastPingPongFrameId != _live2DDisplayFrameId)
            {
                polygon.PingPongIndex ^= 1;
                polygon.LastPingPongFrameId = _live2DDisplayFrameId;
                polygon.PingPongModulatedVertices ??= new FramePolygonVertex[]?[2];
                FramePolygonVertex[]? slot = polygon.PingPongModulatedVertices[polygon.PingPongIndex];
                if (slot != null && slot.Length == baseVertices.Length)
                {
                    finalVertices = slot;
                }
                else
                {
                    finalVertices = new FramePolygonVertex[baseVertices.Length];
                    polygon.PingPongModulatedVertices[polygon.PingPongIndex] = finalVertices;
                }
                usedPingPong = true;
            }
            else
            {
                finalVertices = new FramePolygonVertex[baseVertices.Length];
            }
            for (int i = 0; i < baseVertices.Length; i++)
            {
                ref readonly FramePolygonVertex v = ref baseVertices[i];
                uint va = v.Argb;
                uint argb = (((va >> 24) * ca / 0xffu) << 24)
                          | ((((va >> 16) & 0xffu) * cr / 0xffu) << 16)
                          | ((((va >> 8) & 0xffu) * cg / 0xffu) << 8)
                          | ((va & 0xffu) * cb / 0xffu);
                finalVertices[i] = new FramePolygonVertex(v.X, v.Y, argb, v.U, v.V);
            }
        }

        polygon.Geometry = new FramePolygonGeometry(finalVertices, blend);
        polygon.GeometryColor = shownColor;
        polygon.GeometryBlendMode = polygon.BlendMode;
        polygon.GeometryCullMode = cullMode;
        polygon.GeometryIsPooled = usedPingPong;
        return polygon.Geometry;
    }

    private static FramePolygonVertex[] BuildClippedBaseVertices(GfxPolygon polygon, int cullMode)
    {
        PolygonVertex[] source = polygon.Vertices;
        int triangles = polygon.List ? source.Length / 3 : System.Math.Max(0, source.Length - 2);
        var vertices = new List<FramePolygonVertex>(triangles * 3);
        for (int triangle = 0; triangle < triangles; triangle++)
        {
            int ia, ib, ic;
            if (polygon.List) { ia = 3 * triangle; ib = ia + 1; ic = ia + 2; }
            else { ia = polygon.Fan ? 0 : triangle; ib = triangle + 1; ic = triangle + 2; }
            ref readonly PolygonVertex a = ref source[ia];
            ref readonly PolygonVertex b = ref source[ib];
            ref readonly PolygonVertex c = ref source[ic];
            float cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (!polygon.Fan && !polygon.List && (triangle & 1) == 1) cross = -cross;
            // On a screen whose y runs down, a positive cross product is a clockwise winding.
            if (Culled(cross, cullMode)) continue;
            ClipToDepthRange(in a, in b, in c, vertices);
        }
        FramePolygonVertex[] clipped = vertices.Count == 0 ? [] : vertices.ToArray();
        polygon.ClippedBaseVertices = clipped;
        polygon.ClippedCullMode = cullMode;
        return clipped;
    }

    // Whether Direct3D culls a triangle of the cross product's winding: D3DCULL_NONE (1) none, D3DCULL_CW (2) a
    // clockwise one, D3DCULL_CCW (3, the default) a counter-clockwise one. A zero cross product is a degenerate
    // triangle, which covers no pixel either way.
    private static bool Culled(float cross, int cullMode) => cullMode switch
    {
        CullNone => cross == 0,
        CullClockwise => cross >= 0,
        _ => cross <= 0,
    };

    private const int CullNone = 1, CullClockwise = 2, CullCounterClockwise = 3;

    /// <summary>The device's D3DRS_CULLMODE, which AGE 4.48I's op 0x340 sets (gfx_set_cull_mode@0x48c820, graphics
    /// manager <c>+0xd9e0</c>; a device reset applies it again, gfx_device_apply_render_states@0x492f20). It starts as
    /// D3DCULL_CCW (3; gfx_manager_construct@0x49c0c0) and lasts the process: neither op 0x9's reset nor a load changes
    /// it. The polygons follow it; a value other than 1 and 2 culls as 3 does.</summary>
    public int CullMode { get; private set; } = CullCounterClockwise;

    /// <summary>Op 0x340: the cull mode the polygons are drawn under.</summary>
    public void SetCullMode(int mode)
    {
        if (CullMode == mode) return;
        CullMode = mode;
        MarkRetainedMutation();
    }

    // The part of a triangle at depths 0 to 1, as triangles fanned from its first corner: none when it lies wholly
    // outside, the triangle itself when wholly inside. A corner the cut makes takes each attribute in proportion.
    private static void ClipToDepthRange(in PolygonVertex a, in PolygonVertex b, in PolygonVertex c,
                                         List<FramePolygonVertex> output)
    {
        if (a.Z is >= 0f and <= 1f && b.Z is >= 0f and <= 1f && c.Z is >= 0f and <= 1f)
        {
            output.Add(LowerVertex(in a));
            output.Add(LowerVertex(in b));
            output.Add(LowerVertex(in c));
            return;
        }
        if ((a.Z < 0f && b.Z < 0f && c.Z < 0f) || (a.Z > 1f && b.Z > 1f && c.Z > 1f))
            return;

        // Clipping a triangle against 2 parallel depth planes yields at most 5 vertices (stackalloc 8 for margin).
        Span<PolygonVertex> buf0 = stackalloc PolygonVertex[8];
        Span<PolygonVertex> buf1 = stackalloc PolygonVertex[8];
        buf0[0] = a;
        buf0[1] = b;
        buf0[2] = c;
        int count = CutNear(buf0, 3, buf1);
        if (count < 3) return;
        count = CutFar(buf1, count, buf0);
        for (int index = 1; index + 1 < count; index++)
        {
            output.Add(LowerVertex(in buf0[0]));
            output.Add(LowerVertex(in buf0[index]));
            output.Add(LowerVertex(in buf0[index + 1]));
        }

        static FramePolygonVertex LowerVertex(in PolygonVertex vertex)
            => new(vertex.X, vertex.Y, vertex.Argb, vertex.U, vertex.V);

        // Keeps z >= 0 (Sutherland-Hodgman).
        static int CutNear(ReadOnlySpan<PolygonVertex> input, int inputCount, Span<PolygonVertex> result)
        {
            int outCount = 0;
            for (int index = 0; index < inputCount; index++)
            {
                ref readonly PolygonVertex from = ref input[index];
                ref readonly PolygonVertex to = ref input[index + 1 < inputCount ? index + 1 : 0];
                float d0 = from.Z, d1 = to.Z;
                if (d0 >= 0f) result[outCount++] = from;
                if ((d0 >= 0f) != (d1 >= 0f)) result[outCount++] = Between(in from, in to, d0 / (d0 - d1));
            }
            return outCount;
        }

        // Keeps 1 - z >= 0 (Sutherland-Hodgman).
        static int CutFar(ReadOnlySpan<PolygonVertex> input, int inputCount, Span<PolygonVertex> result)
        {
            int outCount = 0;
            for (int index = 0; index < inputCount; index++)
            {
                ref readonly PolygonVertex from = ref input[index];
                ref readonly PolygonVertex to = ref input[index + 1 < inputCount ? index + 1 : 0];
                float d0 = 1f - from.Z, d1 = 1f - to.Z;
                if (d0 >= 0f) result[outCount++] = from;
                if ((d0 >= 0f) != (d1 >= 0f)) result[outCount++] = Between(in from, in to, d0 / (d0 - d1));
            }
            return outCount;
        }

        static PolygonVertex Between(in PolygonVertex from, in PolygonVertex to, float t)
        {
            uint argb = 0;
            for (int shift = 24; shift >= 0; shift -= 8)
            {
                float channel = ((from.Argb >> shift) & 0xff) * (1f - t) + ((to.Argb >> shift) & 0xff) * t;
                argb |= (uint)System.Math.Clamp((int)MathF.Round(channel), 0, 255) << shift;
            }
            return new PolygonVertex(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t,
                                     from.Z + (to.Z - from.Z) * t, argb,
                                     from.U + (to.U - from.U) * t, from.V + (to.V - from.V) * t);
        }
    }

    // The polygon of a handle in a snapshot, in its turn of the walk: gfx_render_frame draws one that is built, after
    // running its fade.
    private void SnapshotPolygon(long handle, long nowMs, List<RenderObject> list, bool poolExtras)
    {
        GfxPolygon polygon = _scene.Polygons[handle];
        if (!polygon.Made) return;
        list.Add(BuildPolygonRenderObject(handle, polygon, nowMs, poolExtras));
    }

    private RenderObject BuildPolygonRenderObject(long handle, GfxPolygon polygon, long nowMs, bool poolExtras)
    {
        SamplePolygonFade(polygon, nowMs);
        bool allowPingPong = poolExtras && _allowLive2DPingPong;
        FramePolygonGeometry geom = LowerPolygon(polygon, CullMode, allowPingPong: allowPingPong);
        PolygonTextureState tex0 = Texture(polygon.TextureSlot0);
        PolygonTextureState tex1 = Texture(polygon.TextureSlot1);
        RenderObjectExtras extras;
        if (poolExtras)
        {
            extras = _extrasPool.Rent(polygon: new PolygonRenderState(geom, tex0, tex1));
        }
        else if (!polygon.FadeEnabled
            && !polygon.GeometryIsPooled
            && polygon.CachedStaticExtras is { } cachedExtras
            && ReferenceEquals(polygon.CachedStaticGeometry, geom)
            && polygon.CachedStaticTex0 == tex0
            && polygon.CachedStaticTex1 == tex1)
        {
            extras = cachedExtras;
        }
        else
        {
            extras = new RenderObjectExtras(Polygon: new PolygonRenderState(geom, tex0, tex1));
            if (!polygon.FadeEnabled && !polygon.GeometryIsPooled)
            {
                polygon.CachedStaticExtras = extras;
                polygon.CachedStaticGeometry = geom;
                polygon.CachedStaticTex0 = tex0;
                polygon.CachedStaticTex1 = tex1;
            }
        }
        // To code that knows no polygons this is an object that draws nothing: no surface, and opaque.
        return new RenderObject(handle, 0, -1, 0, 0, 0, 0, 0, 0, default, 255, 0xffffff, 0,
                                BlendKind.Opaque, false, timeVarying: polygon.FadeEnabled,
                                copiesIntoAlphaTarget: false, sourceSlot: null, extras: extras);

        PolygonTextureState Texture(int slot)
        {
            if (slot < 0) return PolygonTextureState.None;
            var (resourceId, colorKey) = _surfaces.TryGetValue(slot, out var surface) ? surface : (0L, -1L);
            return new PolygonTextureState(slot, resourceId, colorKey);
        }
    }
}
