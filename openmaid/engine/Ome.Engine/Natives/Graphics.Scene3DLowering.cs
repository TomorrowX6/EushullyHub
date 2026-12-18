using System.Numerics;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Sys4;

namespace Ome.Engine.Natives;

// The 3D effects in the frame lowering (docs/superpowers/specs/2026-11-20-title-leaves-design.md §3 for the leaves;
// docs/engine-re.md, "The 3D scene", for the rain and the snow). Native draws them in the frame walk, depth off and
// alpha blended: the leaves and the rain with Direct3D's fixed function, the snow with a vertex and pixel shader. The
// port transforms and lights each here, on the engine thread, and hands the renderers polygon items, so neither has a
// 3D pass.
public sealed partial class Graphics
{
    /// <summary>The most steps one frame takes (display_scene_effects_step_60hz@0x44f6f0).</summary>
    private const int MostStepsAFrame = 100;
    private const int MostStepsAFrameNativeAccel = 4;
    private const int DirectionalLight = 3;

    private sealed class Scene3DScratch
    {
        // Scratch for one leaf's corners: projected screen coords, depth-in-range flag, lighting / single-material colors.
        public float[] LeafScreenX = [];
        public float[] LeafScreenY = [];
        public bool[] LeafInDepth = [];
        public Vector3[] LeafLight = [];
        public uint[] LeafVertexColor = [];
        // Pre-filtered directional lights for the current LowerLeaves pass: (toLightX,Y,Z, diffR,G,B) * LightCount.
        public readonly float[] LeafLights = new float[Scene3DState.LightCount * 6];
        // Double-buffered frame vertex storage ([0],[1] match _frames[0],[1]; [2] for synchronous offscreen publishes)
        // so animated 3D effects produce zero per-frame LOH allocations without aliasing across in-flight frames.
        public readonly FramePolygonVertex[][] LeafVertexBuffers = [[], [], []];
        public readonly FramePolygonVertex[][] RainRingVertexBuffers = [[], [], []];
        public readonly FramePolygonVertex[][] RainStreakVertexBuffers = [[], [], []];
        public readonly FramePolygonVertex[][] SnowVertexBuffers = [[], [], []];
        public float[] SnowDepth = [];
    }

    private long? _sceneEffectsLastMs;
    // The viewport the effects land in: the screen, or the surface a render target publication draws into, whose
    // whole size Direct3D's SetRenderTarget makes the viewport. The projection stays the device's (the screen's).
    private (int Width, int Height) _effectViewport;
    private readonly bool[] _skippedLightReported = new bool[Scene3DState.LightCount];
    private readonly Scene3DScratch _scene3DScratch = new();

    /// <summary>Whether a walk has an effect to draw at op 0x325's first handle: the rain's rings.</summary>
    private bool HasFirstHandleEffects => _scene3D.Rain is { Drops.Count: > 0 };

    /// <summary>Whether it has one at the second: the rain's streaks, the snow, the leaves.</summary>
    private bool HasSecondHandleEffects
        => HasFirstHandleEffects || _scene3D.Snow is { Flakes.Count: > 0 } || _scene3D.Leaf is { Leaves.Count: > 0 };

    /// <summary>
    /// display_scene_effects_at_handle@0x44f7a0 through one walk of the objects and polygons, as the frame render
    /// (gfx_render_frame@0x49ab00) and a range present (gfx_present_object_range@0x49adf0) call it, into the screen or a
    /// render target: each group once, the rain's rings before the first object or polygon whose handle is at or past op
    /// 0x325's first handle, the rain's streaks, the snow and the leaves before the first at or past its second. At its
    /// end the walk calls it once more: the frame render with -1, which draws every group still pending, a range present
    /// with its first handle plus its count, which leaves a group whose handle is past that undrawn. Native calls it for
    /// hidden objects too, which puts a group in the same place among the visible ones.
    /// </summary>
    private struct SceneEffectWalk(Graphics graphics, bool draws, int viewportWidth, int viewportHeight,
                                   bool allowGpuResident = false)
    {
        private bool _firstPending = draws && graphics.HasFirstHandleEffects;
        private bool _secondPending = draws && graphics.HasSecondHandleEffects;

        /// <summary>The walk reaches an object or polygon with this handle.</summary>
        public void At(long handle, List<FrameItem> items)
        {
            if (!_firstPending && !_secondPending) return;
            (long first, long second) = graphics._scene3D.EffectHandles;
            graphics._effectViewport = (viewportWidth, viewportHeight);
            if (_firstPending && handle >= first)
            {
                graphics.LowerRain(items, rings: true);
                _firstPending = false;
            }
            if (_secondPending && handle >= second)
            {
                graphics.LowerSecondHandleEffects(items, allowGpuResident);
                _secondPending = false;
            }
        }

        /// <summary>The walk ends: <paramref name="lastHandle"/> is a range's first handle plus its count, or
        /// <see cref="long.MaxValue"/> for a walk of every object.</summary>
        public void End(long lastHandle, List<FrameItem> items) => At(lastHandle, items);
    }

    // Whether the device's projection and the viewport have a size to draw at.
    private bool EffectsDrawable
        => _screenWidth > 0 && _screenHeight > 0 && _effectViewport.Width > 0 && _effectViewport.Height > 0;

    /// <summary>The handle a range present's walk ends with: its first handle plus its count, saturated.</summary>
    private static long WalkEnd(long firstHandle, long count)
        => count >= long.MaxValue - Math.Max(firstHandle, 0) ? long.MaxValue : firstHandle + count;

    /// <summary>
    /// display_scene_effects_step_60hz@0x44f6f0, which runs after each frame walk: the 1/60 s ticks between the last
    /// lowering and this one, at most 100, each a step of the rain, then the snow, then the leaves. It runs whether or
    /// not an effect exists, so a new effect starts from the present.
    /// </summary>
    private void StepSceneEffects(long nowMs)
    {
        long last = _sceneEffectsLastMs ?? nowMs;
        _sceneEffectsLastMs = nowMs;
        int maxSteps = NativeAcceleration.IsAvailable ? MostStepsAFrameNativeAccel : MostStepsAFrame;
        long ticks = Math.Min(FloorDiv(nowMs * 60, 1000) - FloorDiv(last * 60, 1000), maxSteps);
        for (long tick = 0; tick < ticks; tick++)
        {
            _scene3D.Rain?.Step(GameRandom);
            _scene3D.Snow?.Step(GameRandom);
            _scene3D.Leaf?.Step(GameRandom, 1);
        }

        static long FloorDiv(long value, long divisor)
            => value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);
    }

    /// <summary>display_scene_effects_at_handle@0x44f7a0 at op 0x325's second handle: the rain's streaks, the snow, then
    /// the leaves.</summary>
    private void LowerSecondHandleEffects(List<FrameItem> items, bool allowGpuResident)
    {
        LowerRain(items, rings: false);
        LowerSnow(items, allowGpuResident);
        LowerLeaves(items);
    }

    private int ActiveScene3DBufferIndex => _surfaceCoW.InDisplayLowerFrame ? _surfaceCoW.CurrentLowerFrameBuffer : 2;

    /// <summary>
    /// The leaves where they are, batched into one polygon item in exact index order, as leaf_effect_draw_all@0x471e50
    /// draws them: world = scale · yaw-pitch-roll · translation; every material colour times (1, 1, 1, sin(π(5 - y)/5));
    /// Direct3D 9's fixed-function lighting; counter-clockwise triangles on screen culled; the alpha blend; no depth test.
    /// </summary>
    private void LowerLeaves(List<FrameItem> items)
    {
        if (_scene3D.Leaf is not { } effect || effect.Leaves.Count == 0 || !EffectsDrawable) return;

        int leafCount = effect.Leaves.Count;
        int totalExpectedVerts = 0;
        for (int i = 0; i < leafCount; i++)
        {
            if (effect.Meshes[effect.Leaves[i].Mesh].Geometry is { TriangleCount: > 0 } m)
                totalExpectedVerts += m.TriangleCount * 3;
        }
        if (totalExpectedVerts == 0) return;

        Matrix4x4 viewProjection = View() * Projection(_screenWidth, _screenHeight, _scene3D.Projection);
        Vector3 ambient = Rgb(_scene3D.AmbientArgb ?? 0);
        uint leafColor = _scene3D.LeafColorArgb;
        float tintR = ((leafColor >> 16) & 0xff) / 255f;
        float tintG = ((leafColor >> 8) & 0xff) / 255f;
        float tintB = (leafColor & 0xff) / 255f;
        float tintA = (leafColor >> 24) / 255f;
        float viewportW = _effectViewport.Width;
        float viewportH = _effectViewport.Height;

        Scene3DScratch scratch = _scene3DScratch;
        float[] lightsBuf = scratch.LeafLights;
        int lightCount = CollectDirectionalLights(lightsBuf);

        int bufIdx = ActiveScene3DBufferIndex;
        FramePolygonVertex[] outBuf = scratch.LeafVertexBuffers[bufIdx];
        if (outBuf.Length < totalExpectedVerts)
        {
            outBuf = new FramePolygonVertex[totalExpectedVerts];
            scratch.LeafVertexBuffers[bufIdx] = outBuf;
        }
        int outCount = 0;
        NativeAcceleration.LowerLeafDelegate? nativeLowerLeaf = NativeAcceleration.LowerLeaf;

        for (int i = 0; i < leafCount; i++)
        {
            Scene3DLeaf leaf = effect.Leaves[i];
            if (effect.Meshes[leaf.Mesh].Geometry is not { TriangleCount: > 0 } mesh) continue;
            int maxLeafVerts = mesh.TriangleCount * 3;
            if (outBuf.Length - outCount < maxLeafVerts)
            {
                int needed = outCount + maxLeafVerts;
                int newCap = Math.Max(needed, outBuf.Length * 2);
                Array.Resize(ref outBuf, newCap);
                scratch.LeafVertexBuffers[bufIdx] = outBuf;
            }

            Matrix4x4 rotation = Matrix4x4.CreateFromYawPitchRoll(leaf.Rotation.X, leaf.Rotation.Y, leaf.Rotation.Z);
            Matrix4x4 world = Matrix4x4.CreateScale(leaf.Scale) * rotation * Matrix4x4.CreateTranslation(leaf.Position);
            Matrix4x4 clipFromMesh = world * viewProjection;
            // leaf_particle_draw@0x471c80: the angle in floats, as native's single-precision x87 computes it.
            float fade = (float)Math.Sin((Scene3DLeafEffect.Height - leaf.Position.Y) * Scene3DLeafEffect.NativePi
                                         / Scene3DLeafEffect.Height);
            float invScale = leaf.Scale != 0f ? 1f / leaf.Scale : 0f;
            bool useDirectNormal = leaf.Scale != 0f && float.IsFinite(invScale);

            if (nativeLowerLeaf != null && useDirectNormal)
            {
                int written = nativeLowerLeaf(
                    mesh.VertexArray,
                    mesh.IndexArray,
                    mesh.TriangleMaterialArray,
                    mesh.MaterialParamsArray,
                    mesh.MaterialArray.Length,
                    in rotation,
                    in clipFromMesh,
                    lightsBuf.AsSpan(0, lightCount * 6),
                    lightCount,
                    outBuf.AsSpan(outCount),
                    leafColor,
                    viewportW,
                    viewportH,
                    invScale,
                    fade,
                    ambient.X,
                    ambient.Y,
                    ambient.Z);
                if (written >= 0)
                {
                    outCount += written;
                    continue;
                }
            }

            outCount = AppendLeafVerticesManaged(
                mesh, in rotation, invScale, useDirectNormal, in world, in clipFromMesh,
                lightsBuf, lightCount, ambient, fade, tintR, tintG, tintB, tintA,
                viewportW, viewportH, outBuf, outCount);
        }

        if (outCount > 0)
            items.Add(FrameItem.PolygonItem(new FramePolygonGeometry(outBuf, outCount, _scene3D.EffectBlend), 1f));
    }

    // Pre-filter active directional lights once per LowerLeaves pass so per-vertex lighting never touches
    // IReadOnlyList<Scene3DLight?> or allocates/unpacks RGB per vertex. Non-directional lights are reported once.
    private int CollectDirectionalLights(float[] lightsBuf)
    {
        int count = 0;
        IReadOnlyList<Scene3DLight?> lights = _scene3D.Lights;
        for (int index = 0; index < lights.Count; index++)
        {
            if (lights[index] is not { } set) continue;
            if (set.Type != DirectionalLight)
            {
                if (!_skippedLightReported[index])
                {
                    _skippedLightReported[index] = true;
                    _timeline?.Event("leaf-light-skipped", new() { ["light"] = index, ["type"] = set.Type });
                }
                continue;
            }
            int off = count * 6;
            lightsBuf[off] = -set.Direction.X;
            lightsBuf[off + 1] = -set.Direction.Y;
            lightsBuf[off + 2] = -set.Direction.Z;
            uint diff = set.DiffuseArgb;
            lightsBuf[off + 3] = ((diff >> 16) & 0xff) / 255f;
            lightsBuf[off + 4] = ((diff >> 8) & 0xff) / 255f;
            lightsBuf[off + 5] = (diff & 0xff) / 255f;
            count++;
        }
        return count;
    }

    private int AppendLeafVerticesManaged(
        XMesh mesh, in Matrix4x4 rotation, float invScale, bool useDirectNormal,
        in Matrix4x4 world, in Matrix4x4 clipFromMesh,
        float[] lightsBuf, int lightCount, Vector3 ambient,
        float fade, float tintR, float tintG, float tintB, float tintA,
        float viewportW, float viewportH, FramePolygonVertex[] outBuf, int outCount)
    {
        XMeshVertex[] vertices = mesh.VertexArray;
        int vertCount = vertices.Length;
        Scene3DScratch scratch = _scene3DScratch;
        if (scratch.LeafScreenX.Length < vertCount)
        {
            scratch.LeafScreenX = new float[vertCount];
            scratch.LeafScreenY = new float[vertCount];
            scratch.LeafInDepth = new bool[vertCount];
            scratch.LeafLight = new Vector3[vertCount];
            scratch.LeafVertexColor = new uint[vertCount];
        }
        float[] screenX = scratch.LeafScreenX;
        float[] screenY = scratch.LeafScreenY;
        bool[] inDepthArr = scratch.LeafInDepth;

        // Direct3D lights in camera space, with the normal through the inverse transpose of world·view and not
        // renormalized (D3DRS_NORMALIZENORMALS is off). For uniform scale * orthogonal rotation,
        // Transpose(Invert(s * R)) == (1 / s) * R, avoiding 4x4 matrix inversion on every leaf.
        Matrix4x4 fallbackNormalMatrix = !useDirectNormal
            ? (Matrix4x4.Invert(world, out Matrix4x4 inverse) ? Matrix4x4.Transpose(inverse) : world)
            : default;

        XMeshMaterial[] materials = mesh.MaterialArray;
        bool singleMaterial = materials.Length == 1;
        float halfW = viewportW * 0.5f;
        float halfH = viewportH * 0.5f;

        if (singleMaterial)
        {
            XMeshMaterial m0 = materials[0];
            uint alphaBits = UnitByte(m0.Diffuse.W * fade * tintA) << 24;
            float dR = m0.Diffuse.X, dG = m0.Diffuse.Y, dB = m0.Diffuse.Z;
            float eR = m0.Emissive.X, eG = m0.Emissive.Y, eB = m0.Emissive.Z;
            uint[] vertColors = scratch.LeafVertexColor;

            for (int index = 0; index < vertCount; index++)
            {
                ref readonly XMeshVertex v = ref vertices[index];
                Vector4 clip = Vector4.Transform(new Vector4(v.Position, 1f), clipFromMesh);
                bool inDepth = clip.W > 0f && clip.Z >= 0f && clip.Z <= clip.W;
                inDepthArr[index] = inDepth;
                if (!inDepth) continue;
                float invW = 1f / clip.W;
                screenX[index] = (1f + clip.X * invW) * halfW + 0.5f;
                screenY[index] = (1f - clip.Y * invW) * halfH + 0.5f;

                Vector3 n = useDirectNormal
                    ? Vector3.TransformNormal(v.Normal, rotation) * invScale
                    : Vector3.TransformNormal(v.Normal, fallbackNormalMatrix);
                float lx = ambient.X, ly = ambient.Y, lz = ambient.Z;
                for (int l = 0; l < lightCount; l++)
                {
                    int off = l * 6;
                    float lit = n.X * lightsBuf[off] + n.Y * lightsBuf[off + 1] + n.Z * lightsBuf[off + 2];
                    if (lit > 0f)
                    {
                        lx += lightsBuf[off + 3] * lit;
                        ly += lightsBuf[off + 4] * lit;
                        lz += lightsBuf[off + 5] * lit;
                    }
                }
                vertColors[index] = alphaBits
                    | (UnitByte((eR + dR * lx) * tintR) << 16)
                    | (UnitByte((eG + dG * ly) * tintG) << 8)
                    | UnitByte((eB + dB * lz) * tintB);
            }

            int[] indices = mesh.IndexArray;
            int triCount = mesh.TriangleCount;
            for (int triangle = 0; triangle < triCount; triangle++)
            {
                int baseIdx = triangle * 3;
                int i0 = indices[baseIdx];
                int i1 = indices[baseIdx + 1];
                int i2 = indices[baseIdx + 2];
                if (!inDepthArr[i0] || !inDepthArr[i1] || !inDepthArr[i2]) continue;
                float x0 = screenX[i0], y0 = screenY[i0];
                float x1 = screenX[i1], y1 = screenY[i1];
                float x2 = screenX[i2], y2 = screenY[i2];
                // On a screen whose y runs down, a positive cross product is a clockwise winding (D3DCULL_CCW).
                if ((x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0) <= 0f) continue;
                outBuf[outCount++] = new FramePolygonVertex(x0, y0, vertColors[i0], 0, 0);
                outBuf[outCount++] = new FramePolygonVertex(x1, y1, vertColors[i1], 0, 0);
                outBuf[outCount++] = new FramePolygonVertex(x2, y2, vertColors[i2], 0, 0);
            }
            return outCount;
        }

        Vector3[] lightArr = scratch.LeafLight;
        for (int index = 0; index < vertCount; index++)
        {
            ref readonly XMeshVertex v = ref vertices[index];
            Vector4 clip = Vector4.Transform(new Vector4(v.Position, 1f), clipFromMesh);
            bool inDepth = clip.W > 0f && clip.Z >= 0f && clip.Z <= clip.W;
            inDepthArr[index] = inDepth;
            if (!inDepth) continue;
            float invW = 1f / clip.W;
            screenX[index] = (1f + clip.X * invW) * halfW + 0.5f;
            screenY[index] = (1f - clip.Y * invW) * halfH + 0.5f;

            Vector3 n = useDirectNormal
                ? Vector3.TransformNormal(v.Normal, rotation) * invScale
                : Vector3.TransformNormal(v.Normal, fallbackNormalMatrix);
            float lx = ambient.X, ly = ambient.Y, lz = ambient.Z;
            for (int l = 0; l < lightCount; l++)
            {
                int off = l * 6;
                float lit = n.X * lightsBuf[off] + n.Y * lightsBuf[off + 1] + n.Z * lightsBuf[off + 2];
                if (lit > 0f)
                {
                    lx += lightsBuf[off + 3] * lit;
                    ly += lightsBuf[off + 4] * lit;
                    lz += lightsBuf[off + 5] * lit;
                }
            }
            lightArr[index] = new Vector3(lx, ly, lz);
        }

        int[] mIndices = mesh.IndexArray;
        int[] triangleMaterials = mesh.TriangleMaterialArray;
        int mTriCount = mesh.TriangleCount;
        for (int triangle = 0; triangle < mTriCount; triangle++)
        {
            int baseIdx = triangle * 3;
            int i0 = mIndices[baseIdx];
            int i1 = mIndices[baseIdx + 1];
            int i2 = mIndices[baseIdx + 2];
            if (!inDepthArr[i0] || !inDepthArr[i1] || !inDepthArr[i2]) continue;
            float x0 = screenX[i0], y0 = screenY[i0];
            float x1 = screenX[i1], y1 = screenY[i1];
            float x2 = screenX[i2], y2 = screenY[i2];
            if ((x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0) <= 0f) continue;
            XMeshMaterial material = materials[triangleMaterials[triangle]];
            outBuf[outCount++] = new FramePolygonVertex(x0, y0, LitColor(material, lightArr[i0], fade, tintR, tintG, tintB, tintA), 0, 0);
            outBuf[outCount++] = new FramePolygonVertex(x1, y1, LitColor(material, lightArr[i1], fade, tintR, tintG, tintB, tintA), 0, 0);
            outBuf[outCount++] = new FramePolygonVertex(x2, y2, LitColor(material, lightArr[i2], fade, tintR, tintG, tintB, tintA), 0, 0);
        }
        return outCount;
    }

    // The fixed function's colour with the material native draws: its ambient is its diffuse (mesh_load_from_x_memory
    // copies it), and every colour is multiplied by (1, 1, 1, fade); AGE 4.43B multiplies it by op 0x33f's colour, alpha
    // times fade (the leaf draw 0x474970 and 0x4747d0), which is white until the op runs. Each channel is clamped, then
    // rounded to a byte.
    private static uint LitColor(XMeshMaterial material, Vector3 light, float fade,
                                 float tintR, float tintG, float tintB, float tintA)
    {
        Vector4 diffuse = material.Diffuse;
        Vector3 emissive = material.Emissive;
        return UnitByte(diffuse.W * fade * tintA) << 24
             | UnitByte((emissive.X + diffuse.X * light.X) * tintR) << 16
             | UnitByte((emissive.Y + diffuse.Y * light.Y) * tintG) << 8
             | UnitByte((emissive.Z + diffuse.Z * light.Z) * tintB);
    }

    /// <summary>A colour channel from 0 to 1 as a byte: clamped, then rounded.</summary>
    private static uint UnitByte(float value) => (uint)(Math.Clamp(value, 0f, 1f) * 255f + 0.5f);

    /// <summary>
    /// The rain's drops in index order, as effect_rain_draw@0x47ab00 draws them: at the first handle the rings, at the
    /// second the streaks (rain_drop_draw@0x47a800 draws a drop only for its part). A drop's world is scale ·
    /// yaw-pitch-roll · translation (the display's world, which follows, is the identity), then the device's view and
    /// projection. Direct3D lights it with no normal in its vertices, so the ambient part alone is left: op 0x32d's
    /// colour, times the material's ambient of (1, 1, 1), with the material's alpha (<see cref="Scene3DRainEffect.Alpha"/>).
    /// A streak is the line from (0, 0.5, 0) to (0, -0.5, 0), a ring the sixteen lines round the unit circle in y = 0.
    /// One polygon item a drop.
    /// </summary>
    private void LowerRain(List<FrameItem> items, bool rings)
    {
        if (_scene3D.Rain is not { } effect || effect.Drops.Count == 0 || !EffectsDrawable) return;
        int matchingDrops = 0;
        for (int i = 0; i < effect.Drops.Count; i++)
            if (effect.Drops[i].Rippling == rings) matchingDrops++;
        if (matchingDrops == 0) return;

        int maxVerts = matchingDrops * (rings ? Scene3DRainEffect.RingSegments * 6 : 6);
        int bufIdx = ActiveScene3DBufferIndex;
        FramePolygonVertex[][] pool = rings ? _scene3DScratch.RainRingVertexBuffers : _scene3DScratch.RainStreakVertexBuffers;
        FramePolygonVertex[] outBuf = pool[bufIdx];
        if (outBuf.Length < maxVerts)
        {
            outBuf = new FramePolygonVertex[maxVerts];
            pool[bufIdx] = outBuf;
        }
        int outCount = 0;

        Matrix4x4 viewProjection = View() * Projection(_screenWidth, _screenHeight, _scene3D.Projection);
        uint rgb = (_scene3D.AmbientArgb ?? 0) & 0xffffff;
        for (int i = 0; i < effect.Drops.Count; i++)
        {
            Scene3DRainDrop drop = effect.Drops[i];
            if (drop.Rippling != rings) continue;
            Matrix4x4 clipFromDrop = Matrix4x4.CreateScale(drop.Scale)
                                     * Matrix4x4.CreateFromYawPitchRoll(drop.Rotation.X, drop.Rotation.Y, drop.Rotation.Z)
                                     * Matrix4x4.CreateTranslation(drop.Position) * viewProjection;
            uint argb = UnitByte(Scene3DRainEffect.Alpha(drop)) << 24 | rgb;
            if (rings)
            {
                for (int segment = 0; segment < Scene3DRainEffect.RingSegments; segment++)
                    LowerLine(Scene3DRainEffect.Ring[segment], Scene3DRainEffect.Ring[segment + 1], clipFromDrop, argb,
                              outBuf, ref outCount);
            }
            else LowerLine(Scene3DRainEffect.StreakTop, Scene3DRainEffect.StreakBottom, clipFromDrop, argb, outBuf, ref outCount);
        }
        if (outCount > 0)
            items.Add(FrameItem.PolygonItem(new FramePolygonGeometry(outBuf, outCount, _scene3D.EffectBlend), 1f));
    }

    // A line as Direct3D 9 draws one, a pixel thick: the part of it inside the depth range, then a parallelogram that
    // reaches half a pixel either side of it along its shorter screen axis. With the item's pixel-centre rule that
    // covers one pixel a column of a wide line and one a row of a tall one, as the line rule does; the pixel where two
    // lines of a ring meet may be covered by both.
    private void LowerLine(Vector3 from, Vector3 to, Matrix4x4 clipFromLocal, uint argb,
                           FramePolygonVertex[] outBuf, ref int outCount)
    {
        Vector4 a = Vector4.Transform(new Vector4(from, 1f), clipFromLocal);
        Vector4 b = Vector4.Transform(new Vector4(to, 1f), clipFromLocal);
        if (!ClipToDepth(ref a, ref b)) return;
        (float ax, float ay) = Screen(a);
        (float bx, float by) = Screen(b);
        (float dx, float dy) = Math.Abs(bx - ax) >= Math.Abs(by - ay) ? (0f, 0.5f) : (0.5f, 0f);
        var a0 = new FramePolygonVertex(ax - dx, ay - dy, argb, 0, 0);
        var a1 = new FramePolygonVertex(ax + dx, ay + dy, argb, 0, 0);
        var b0 = new FramePolygonVertex(bx - dx, by - dy, argb, 0, 0);
        var b1 = new FramePolygonVertex(bx + dx, by + dy, argb, 0, 0);
        outBuf[outCount++] = a0;
        outBuf[outCount++] = b0;
        outBuf[outCount++] = b1;
        outBuf[outCount++] = a0;
        outBuf[outCount++] = b1;
        outBuf[outCount++] = a1;
    }

    // The part of a line in clip space inside 0 <= z <= w, Direct3D's near and far planes; false when none is.
    private static bool ClipToDepth(ref Vector4 a, ref Vector4 b)
    {
        float start = 0f, end = 1f;
        if (!Keep(a.Z, b.Z, ref start, ref end) || !Keep(a.W - a.Z, b.W - b.Z, ref start, ref end)) return false;
        (Vector4 from, Vector4 to) = (a, b);
        a = Vector4.Lerp(from, to, start);
        b = Vector4.Lerp(from, to, end);
        return true;

        // Narrow start..end to where f, running from fa to fb along the line, is at least 0.
        static bool Keep(float fa, float fb, ref float start, ref float end)
        {
            if (fa < 0 && fb < 0) return false;
            if (fa < 0) start = Math.Max(start, fa / (fa - fb));
            else if (fb < 0) end = Math.Min(end, fa / (fa - fb));
            return start <= end;
        }
    }

    /// <summary>
    /// The snow as effect_snow_draw@0x49bdb0 draws it with resource 202's "Snow" shader: each flake's centre through the
    /// world (the identity) and the display's view (<see cref="Scene3DState.EffectView"/>); the flakes sorted there,
    /// farthest first, which keeps their new order; then each flake a square facing the viewer, its size either side of
    /// the centre, projected, with the slot's whole texture times (1, 1, 1, alpha) (<see cref="Scene3DSnowEffect.Alpha"/>),
    /// one polygon item a flake. A flake outside the depth range is not drawn.
    /// </summary>
    private void LowerSnow(List<FrameItem> items, bool allowGpuResident)
    {
        if (_scene3D.Snow is not { } effect || effect.Flakes.Count == 0 || !EffectsDrawable)
            return;
        Matrix4x4 view = _scene3D.EffectView,
                  projection = Projection(_screenWidth, _screenHeight, _scene3D.EffectProjection);
        int flakeCount = effect.Flakes.Count;
        Scene3DScratch scratch = _scene3DScratch;
        if (scratch.SnowDepth.Length < flakeCount) scratch.SnowDepth = new float[flakeCount];
        float[] snowDepth = scratch.SnowDepth;
        for (int index = 0; index < flakeCount; index++)
            snowDepth[index] = Vector4.Transform(new Vector4(effect.Flakes[index].Position, 1f), view).Z;
        effect.SortFarthestFirst(snowDepth);
        long resId = _surfaceResources.GetValueOrDefault(effect.TextureSlot);
        ResolvedFrameTexture? texture = allowGpuResident
            ? ResolveDisplaySurfaceTexture(effect.TextureSlot, resId, -1)
            : ResolveSurfaceTexture(effect.TextureSlot, resId) is { } cpu
                ? new ResolvedFrameTexture(cpu.Image, cpu.Name, cpu.AssetId, cpu.IsDynamic,
                                           cpu.Image.Width, cpu.Image.Height, cpu.ContentVersion)
                : null;
        int maxVerts = flakeCount * 6;
        int bufIdx = ActiveScene3DBufferIndex;
        FramePolygonVertex[] outBuf = scratch.SnowVertexBuffers[bufIdx];
        if (outBuf.Length < maxVerts)
        {
            outBuf = new FramePolygonVertex[maxVerts];
            scratch.SnowVertexBuffers[bufIdx] = outBuf;
        }
        int outCount = 0;
        for (int i = 0; i < flakeCount; i++)
        {
            Scene3DSnowFlake flake = effect.Flakes[i];
            Vector4 centre = Vector4.Transform(new Vector4(flake.Position, 1f), view);
            float size = flake.Size;
            Vector4 topLeft = Corner(centre.X - size, centre.Y + size), topRight = Corner(centre.X + size, centre.Y + size);
            Vector4 bottomLeft = Corner(centre.X - size, centre.Y - size);
            Vector4 bottomRight = Corner(centre.X + size, centre.Y - size);
            if (topLeft.W <= 0 || topLeft.Z < 0 || topLeft.Z > topLeft.W) continue;
            uint argb = UnitByte(effect.Alpha(flake)) << 24 | 0xffffff;
            FramePolygonVertex v0 = Vertex(topLeft, 0, 0), v1 = Vertex(topRight, 1, 0);
            FramePolygonVertex v2 = Vertex(bottomLeft, 0, 1), v3 = Vertex(bottomRight, 1, 1);
            outBuf[outCount++] = v0;
            outBuf[outCount++] = v1;
            outBuf[outCount++] = v2;
            outBuf[outCount++] = v1;
            outBuf[outCount++] = v3;
            outBuf[outCount++] = v2;

            Vector4 Corner(float x, float y) => Vector4.Transform(new Vector4(x, y, centre.Z, 1f), projection);

            FramePolygonVertex Vertex(Vector4 clip, float u, float v)
            {
                (float x, float y) = Screen(clip);
                return new FramePolygonVertex(x, y, argb, u, v);
            }
        }
        if (outCount > 0)
        {
            var geometry = new FramePolygonGeometry(outBuf, outCount, _scene3D.EffectBlend);
            items.Add(texture is { } image
                ? FrameItem.PolygonItem(geometry, 1f, image.Image, image.AssetId, image.IsDynamic,
                                        effect.TextureSlot, -1, second: null, image.Width, image.Height,
                                        image.ContentVersion)
                : FrameItem.PolygonItem(geometry, 1f));
        }
    }

    // The viewport's mapping (the screen, or a render target's surface), plus the half pixel that makes the renderers' Direct3D 9 pixel-centre rule
    // land a corner where Direct3D does: a polygon item's coordinates are native's vertex position + 0.5.
    private (float X, float Y) Screen(Vector4 clip)
    {
        float x = clip.X / clip.W, y = clip.Y / clip.W;
        return ((1f + x) * _effectViewport.Width / 2f + 0.5f, (1f - y) * _effectViewport.Height / 2f + 0.5f);
    }

    /// <summary>Op 0x32c's view, D3DXMatrixLookAtLH with the y axis up; identity until the op runs, as Direct3D's view
    /// starts.</summary>
    private Matrix4x4 View()
    {
        if (_scene3D.Camera is not { } camera) return Matrix4x4.Identity;
        var eye = new Vector3(camera.Eye.X, camera.Eye.Y, camera.Eye.Z);
        var target = new Vector3(camera.Target.X, camera.Target.Y, camera.Target.Z);
        return LookAtLeftHanded(eye, target, Vector3.UnitY);
    }

    /// <summary>D3DXMatrixLookAtLH.</summary>
    internal static Matrix4x4 LookAtLeftHanded(Vector3 eye, Vector3 target, Vector3 up)
    {
        Vector3 zAxis = Vector3.Normalize(target - eye);
        Vector3 xAxis = Vector3.Normalize(Vector3.Cross(up, zAxis));
        Vector3 yAxis = Vector3.Cross(zAxis, xAxis);
        return new Matrix4x4(xAxis.X, yAxis.X, zAxis.X, 0,
                             xAxis.Y, yAxis.Y, zAxis.Y, 0,
                             xAxis.Z, yAxis.Z, zAxis.Z, 0,
                             -Vector3.Dot(xAxis, eye), -Vector3.Dot(yAxis, eye), -Vector3.Dot(zAxis, eye), 1);
    }

    // The degrees-to-radians factor gfx_build_projection@0x48a4f0 multiplies by: π/180 as a float, widened (0x6202f0).
    private const double RadiansPerDegree = 0.01745329238474369;

    /// <summary>Native's projection, gfx_build_projection: D3DXMatrixPerspectiveFovLH(the field of view in radians, the
    /// viewport's width over its height, near, far). 45° gives π/4 exactly, 4.38D's fixed projection.</summary>
    internal static Matrix4x4 Projection(int width, int height, Scene3DProjection projection)
    {
        float fieldOfView = (float)(projection.FieldOfViewDegrees * RadiansPerDegree);
        float yScale = 1f / MathF.Tan(fieldOfView / 2f);
        float xScale = yScale / ((float)width / height);
        float depth = projection.Far / (projection.Far - projection.Near);
        return new Matrix4x4(xScale, 0, 0, 0,
                             0, yScale, 0, 0,
                             0, 0, depth, 1,
                             0, 0, -projection.Near * depth, 0);
    }

    // A D3DCOLOR's red, green and blue, 0 to 1, as Direct3D reads a colour render state and as native's ops convert
    // their bytes (each times 1/255).
    private static Vector3 Rgb(uint argb)
        => new(((argb >> 16) & 0xff) / 255f, ((argb >> 8) & 0xff) / 255f, (argb & 0xff) / 255f);
}
