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

        Matrix4x4 viewProjection = ComputeViewProjection();
        uint ambientArgb = _scene3D.AmbientArgb ?? 0;
        float ambR = ((ambientArgb >> 16) & 0xff) / 255f;
        float ambG = ((ambientArgb >> 8) & 0xff) / 255f;
        float ambB = (ambientArgb & 0xff) / 255f;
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

            // leaf_particle_draw@0x471c80: the angle in floats, as native's single-precision x87 computes it.
            float fade = (float)Math.Sin((Scene3DLeafEffect.Height - leaf.Position.Y) * Scene3DLeafEffect.NativePi
                                         / Scene3DLeafEffect.Height);
            float scale = leaf.Scale;
            float invScale = scale != 0f ? 1f / scale : 0f;
            bool useDirectNormal = scale != 0f && float.IsFinite(invScale);

            if (nativeLowerLeaf != null && useDirectNormal)
            {
                int written = nativeLowerLeaf(
                    mesh.VertexArray,
                    mesh.IndexArray,
                    mesh.TriangleMaterialArray,
                    mesh.MaterialParamsArray,
                    mesh.MaterialArray.Length,
                    in viewProjection,
                    lightsBuf.AsSpan(0, lightCount * 6),
                    lightCount,
                    viewportW,
                    viewportH,
                    leaf.Position.X,
                    leaf.Position.Y,
                    leaf.Position.Z,
                    leaf.Rotation.X,
                    leaf.Rotation.Y,
                    leaf.Rotation.Z,
                    scale,
                    fade,
                    ambR,
                    ambG,
                    ambB,
                    leafColor,
                    outBuf.AsSpan(outCount));
                if (written >= 0)
                {
                    outCount += written;
                    continue;
                }
            }

            Matrix4x4 rotation = CreateYawPitchRollScalar(leaf.Rotation.X, leaf.Rotation.Y, leaf.Rotation.Z);
            Matrix4x4 world = new(
                rotation.M11 * scale, rotation.M12 * scale, rotation.M13 * scale, 0f,
                rotation.M21 * scale, rotation.M22 * scale, rotation.M23 * scale, 0f,
                rotation.M31 * scale, rotation.M32 * scale, rotation.M33 * scale, 0f,
                leaf.Position.X, leaf.Position.Y, leaf.Position.Z, 1f);
            Matrix4x4 clipFromMesh = MultiplyMatrix4x4Scalar(in world, in viewProjection);
            outCount = AppendLeafVerticesManaged(
                mesh, in rotation, invScale, useDirectNormal, in world, in clipFromMesh,
                lightsBuf, lightCount, ambR, ambG, ambB, fade, tintR, tintG, tintB, tintA,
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
        float[] lightsBuf, int lightCount, float ambR, float ambG, float ambB,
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
        float nm11, nm12, nm13, nm21, nm22, nm23, nm31, nm32, nm33;
        if (useDirectNormal)
        {
            nm11 = rotation.M11 * invScale; nm12 = rotation.M12 * invScale; nm13 = rotation.M13 * invScale;
            nm21 = rotation.M21 * invScale; nm22 = rotation.M22 * invScale; nm23 = rotation.M23 * invScale;
            nm31 = rotation.M31 * invScale; nm32 = rotation.M32 * invScale; nm33 = rotation.M33 * invScale;
        }
        else
        {
            Matrix4x4 fallbackNormalMatrix = Matrix4x4.Invert(world, out Matrix4x4 inverse)
                ? Matrix4x4.Transpose(inverse)
                : world;
            nm11 = fallbackNormalMatrix.M11; nm12 = fallbackNormalMatrix.M12; nm13 = fallbackNormalMatrix.M13;
            nm21 = fallbackNormalMatrix.M21; nm22 = fallbackNormalMatrix.M22; nm23 = fallbackNormalMatrix.M23;
            nm31 = fallbackNormalMatrix.M31; nm32 = fallbackNormalMatrix.M32; nm33 = fallbackNormalMatrix.M33;
        }

        float cm11 = clipFromMesh.M11, cm12 = clipFromMesh.M12, cm13 = clipFromMesh.M13, cm14 = clipFromMesh.M14;
        float cm21 = clipFromMesh.M21, cm22 = clipFromMesh.M22, cm23 = clipFromMesh.M23, cm24 = clipFromMesh.M24;
        float cm31 = clipFromMesh.M31, cm32 = clipFromMesh.M32, cm33 = clipFromMesh.M33, cm34 = clipFromMesh.M34;
        float cm41 = clipFromMesh.M41, cm42 = clipFromMesh.M42, cm43 = clipFromMesh.M43, cm44 = clipFromMesh.M44;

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
                float px = v.Position.X, py = v.Position.Y, pz = v.Position.Z;
                float cx = px * cm11 + py * cm21 + pz * cm31 + cm41;
                float cy = px * cm12 + py * cm22 + pz * cm32 + cm42;
                float cz = px * cm13 + py * cm23 + pz * cm33 + cm43;
                float cw = px * cm14 + py * cm24 + pz * cm34 + cm44;
                bool inDepth = cw > 0f && cz >= 0f && cz <= cw;
                inDepthArr[index] = inDepth;
                if (!inDepth) continue;
                float invW = 1f / cw;
                screenX[index] = (1f + cx * invW) * halfW + 0.5f;
                screenY[index] = (1f - cy * invW) * halfH + 0.5f;

                float vnx = v.Normal.X, vny = v.Normal.Y, vnz = v.Normal.Z;
                float nx = vnx * nm11 + vny * nm21 + vnz * nm31;
                float ny = vnx * nm12 + vny * nm22 + vnz * nm32;
                float nz = vnx * nm13 + vny * nm23 + vnz * nm33;
                float lx = ambR, ly = ambG, lz = ambB;
                for (int l = 0; l < lightCount; l++)
                {
                    int off = l * 6;
                    float lit = nx * lightsBuf[off] + ny * lightsBuf[off + 1] + nz * lightsBuf[off + 2];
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
            float px = v.Position.X, py = v.Position.Y, pz = v.Position.Z;
            float cx = px * cm11 + py * cm21 + pz * cm31 + cm41;
            float cy = px * cm12 + py * cm22 + pz * cm32 + cm42;
            float cz = px * cm13 + py * cm23 + pz * cm33 + cm43;
            float cw = px * cm14 + py * cm24 + pz * cm34 + cm44;
            bool inDepth = cw > 0f && cz >= 0f && cz <= cw;
            inDepthArr[index] = inDepth;
            if (!inDepth) continue;
            float invW = 1f / cw;
            screenX[index] = (1f + cx * invW) * halfW + 0.5f;
            screenY[index] = (1f - cy * invW) * halfH + 0.5f;

            float vnx = v.Normal.X, vny = v.Normal.Y, vnz = v.Normal.Z;
            float nx = vnx * nm11 + vny * nm21 + vnz * nm31;
            float ny = vnx * nm12 + vny * nm22 + vnz * nm32;
            float nz = vnx * nm13 + vny * nm23 + vnz * nm33;
            float lx = ambR, ly = ambG, lz = ambB;
            for (int l = 0; l < lightCount; l++)
            {
                int off = l * 6;
                float lit = nx * lightsBuf[off] + ny * lightsBuf[off + 1] + nz * lightsBuf[off + 2];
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

        Matrix4x4 viewProjection = ComputeViewProjection();
        float vp11 = viewProjection.M11, vp12 = viewProjection.M12, vp13 = viewProjection.M13, vp14 = viewProjection.M14;
        float vp21 = viewProjection.M21, vp22 = viewProjection.M22, vp23 = viewProjection.M23, vp24 = viewProjection.M24;
        float vp31 = viewProjection.M31, vp32 = viewProjection.M32, vp33 = viewProjection.M33, vp34 = viewProjection.M34;
        float vp41 = viewProjection.M41, vp42 = viewProjection.M42, vp43 = viewProjection.M43, vp44 = viewProjection.M44;
        float halfW = _effectViewport.Width * 0.5f;
        float halfH = _effectViewport.Height * 0.5f;
        uint rgb = (_scene3D.AmbientArgb ?? 0) & 0xffffff;
        Span<float> ringX = stackalloc float[Scene3DRainEffect.RingSegments + 1];
        Span<float> ringY = stackalloc float[Scene3DRainEffect.RingSegments + 1];
        Span<float> ringZ = stackalloc float[Scene3DRainEffect.RingSegments + 1];
        Span<float> ringW = stackalloc float[Scene3DRainEffect.RingSegments + 1];
        IReadOnlyList<Vector3> ringPoints = Scene3DRainEffect.Ring;

        for (int i = 0; i < effect.Drops.Count; i++)
        {
            Scene3DRainDrop drop = effect.Drops[i];
            if (drop.Rippling != rings) continue;
            uint argb = UnitByte(Scene3DRainEffect.Alpha(drop)) << 24 | rgb;
            float px = drop.Position.X, py = drop.Position.Y, pz = drop.Position.Z;
            float scale = drop.Scale;
            float yaw = drop.Rotation.X, pitch = drop.Rotation.Y, roll = drop.Rotation.Z;
            bool zeroRot = yaw == 0f && pitch == 0f && roll == 0f;

            if (rings)
            {
                float m11, m12, m13, m31, m32, m33;
                if (zeroRot)
                {
                    m11 = scale; m12 = 0f; m13 = 0f;
                    m31 = 0f;    m32 = 0f; m33 = scale;
                }
                else
                {
                    ComputeYawPitchRollAxes(yaw, pitch, roll,
                        out float r11, out float r12, out float r13,
                        out _, out _, out _,
                        out float r31, out float r32, out float r33);
                    m11 = r11 * scale; m12 = r12 * scale; m13 = r13 * scale;
                    m31 = r31 * scale; m32 = r32 * scale; m33 = r33 * scale;
                }
                for (int p = 0; p <= Scene3DRainEffect.RingSegments; p++)
                {
                    Vector3 rp = ringPoints[p];
                    float wx = px + rp.X * m11 + rp.Z * m31;
                    float wy = py + rp.X * m12 + rp.Z * m32;
                    float wz = pz + rp.X * m13 + rp.Z * m33;
                    ringX[p] = wx * vp11 + wy * vp21 + wz * vp31 + vp41;
                    ringY[p] = wx * vp12 + wy * vp22 + wz * vp32 + vp42;
                    ringZ[p] = wx * vp13 + wy * vp23 + wz * vp33 + vp43;
                    ringW[p] = wx * vp14 + wy * vp24 + wz * vp34 + vp44;
                }
                for (int segment = 0; segment < Scene3DRainEffect.RingSegments; segment++)
                {
                    int next = segment + 1;
                    LowerClipLine(
                        ringX[segment], ringY[segment], ringZ[segment], ringW[segment],
                        ringX[next], ringY[next], ringZ[next], ringW[next],
                        halfW, halfH, argb, outBuf, ref outCount);
                }
            }
            else
            {
                float dx, dy, dz;
                if (zeroRot)
                {
                    dx = 0f; dy = 0.5f * scale; dz = 0f;
                }
                else
                {
                    ComputeYawPitchRollAxes(yaw, pitch, roll,
                        out _, out _, out _,
                        out float r21, out float r22, out float r23,
                        out _, out _, out _);
                    float halfScale = 0.5f * scale;
                    dx = r21 * halfScale; dy = r22 * halfScale; dz = r23 * halfScale;
                }
                float tx = px + dx, ty = py + dy, tz = pz + dz;
                float bx = px - dx, by = py - dy, bz = pz - dz;
                LowerClipLine(
                    tx * vp11 + ty * vp21 + tz * vp31 + vp41,
                    tx * vp12 + ty * vp22 + tz * vp32 + vp42,
                    tx * vp13 + ty * vp23 + tz * vp33 + vp43,
                    tx * vp14 + ty * vp24 + tz * vp34 + vp44,
                    bx * vp11 + by * vp21 + bz * vp31 + vp41,
                    bx * vp12 + by * vp22 + bz * vp32 + vp42,
                    bx * vp13 + by * vp23 + bz * vp33 + vp43,
                    bx * vp14 + by * vp24 + bz * vp34 + vp44,
                    halfW, halfH, argb, outBuf, ref outCount);
            }
        }
        if (outCount > 0)
            items.Add(FrameItem.PolygonItem(new FramePolygonGeometry(outBuf, outCount, _scene3D.EffectBlend), 1f));
    }

    // A line as Direct3D 9 draws one, a pixel thick: the part of it inside the depth range 0 <= z <= w, then a
    // parallelogram that reaches half a pixel either side of it along its shorter screen axis. Plain scalar float math
    // avoids Debug CoreLib Vector4/Matrix4x4 software SIMD overhead on Switch Mono interpreter.
    private static void LowerClipLine(
        float ax, float ay, float az, float aw,
        float bx, float by, float bz, float bw,
        float halfW, float halfH, uint argb,
        FramePolygonVertex[] outBuf, ref int outCount)
    {
        float start = 0f, end = 1f;
        if (!Keep(az, bz, ref start, ref end) || !Keep(aw - az, bw - bz, ref start, ref end))
            return;
        float cax = ax + (bx - ax) * start;
        float cay = ay + (by - ay) * start;
        float caw = aw + (bw - aw) * start;
        float cbx = ax + (bx - ax) * end;
        float cby = ay + (by - ay) * end;
        float cbw = aw + (bw - aw) * end;
        float sax = (1f + cax / caw) * halfW + 0.5f;
        float say = (1f - cay / caw) * halfH + 0.5f;
        float sbx = (1f + cbx / cbw) * halfW + 0.5f;
        float sby = (1f - cby / cbw) * halfH + 0.5f;
        float dx, dy;
        if (MathF.Abs(sbx - sax) >= MathF.Abs(sby - say))
        {
            dx = 0f;
            dy = 0.5f;
        }
        else
        {
            dx = 0.5f;
            dy = 0f;
        }
        var a0 = new FramePolygonVertex(sax - dx, say - dy, argb, 0f, 0f);
        var a1 = new FramePolygonVertex(sax + dx, say + dy, argb, 0f, 0f);
        var b0 = new FramePolygonVertex(sbx - dx, sby - dy, argb, 0f, 0f);
        var b1 = new FramePolygonVertex(sbx + dx, sby + dy, argb, 0f, 0f);
        outBuf[outCount++] = a0;
        outBuf[outCount++] = b0;
        outBuf[outCount++] = b1;
        outBuf[outCount++] = a0;
        outBuf[outCount++] = b1;
        outBuf[outCount++] = a1;

        static bool Keep(float fa, float fb, ref float start, ref float end)
        {
            if (fa < 0f && fb < 0f) return false;
            if (fa < 0f)
            {
                float t = fa / (fa - fb);
                if (t > start) start = t;
            }
            else if (fb < 0f)
            {
                float t = fa / (fa - fb);
                if (t < end) end = t;
            }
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
        float v11 = view.M11, v12 = view.M12, v13 = view.M13;
        float v21 = view.M21, v22 = view.M22, v23 = view.M23;
        float v31 = view.M31, v32 = view.M32, v33 = view.M33;
        float v41 = view.M41, v42 = view.M42, v43 = view.M43;
        float p11 = projection.M11, p22 = projection.M22, p33 = projection.M33, p34 = projection.M34, p43 = projection.M43;
        float halfW = _effectViewport.Width * 0.5f;
        float halfH = _effectViewport.Height * 0.5f;

        int flakeCount = effect.Flakes.Count;
        Scene3DScratch scratch = _scene3DScratch;
        if (scratch.SnowDepth.Length < flakeCount) scratch.SnowDepth = new float[flakeCount];
        float[] snowDepth = scratch.SnowDepth;
        for (int index = 0; index < flakeCount; index++)
        {
            Vector3 p = effect.Flakes[index].Position;
            snowDepth[index] = p.X * v13 + p.Y * v23 + p.Z * v33 + v43;
        }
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
            float fx = flake.Position.X, fy = flake.Position.Y, fz = flake.Position.Z;
            float cx = fx * v11 + fy * v21 + fz * v31 + v41;
            float cy = fx * v12 + fy * v22 + fz * v32 + v42;
            float cz = fx * v13 + fy * v23 + fz * v33 + v43;
            float clipW = cz * p34;
            float clipZ = cz * p33 + p43;
            if (clipW <= 0f || clipZ < 0f || clipZ > clipW) continue;
            float invW = 1f / clipW;
            float size = flake.Size;
            float xL = (1f + (cx - size) * p11 * invW) * halfW + 0.5f;
            float xR = (1f + (cx + size) * p11 * invW) * halfW + 0.5f;
            float yT = (1f - (cy + size) * p22 * invW) * halfH + 0.5f;
            float yB = (1f - (cy - size) * p22 * invW) * halfH + 0.5f;
            uint argb = UnitByte(effect.Alpha(flake)) << 24 | 0xffffff;
            var v0 = new FramePolygonVertex(xL, yT, argb, 0f, 0f);
            var v1 = new FramePolygonVertex(xR, yT, argb, 1f, 0f);
            var v2 = new FramePolygonVertex(xL, yB, argb, 0f, 1f);
            var v3 = new FramePolygonVertex(xR, yB, argb, 1f, 1f);
            outBuf[outCount++] = v0;
            outBuf[outCount++] = v1;
            outBuf[outCount++] = v2;
            outBuf[outCount++] = v1;
            outBuf[outCount++] = v3;
            outBuf[outCount++] = v2;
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

    private Matrix4x4 ComputeViewProjection()
    {
        Matrix4x4 proj = Projection(_screenWidth, _screenHeight, _scene3D.Projection);
        if (_scene3D.Camera is not { } camera) return proj;
        Matrix4x4 view = LookAtLeftHanded(
            new Vector3(camera.Eye.X, camera.Eye.Y, camera.Eye.Z),
            new Vector3(camera.Target.X, camera.Target.Y, camera.Target.Z),
            Vector3.UnitY);
        return MultiplyMatrix4x4Scalar(in view, in proj);
    }

    // Plain scalar 4x4 matrix multiplication avoiding Debug CoreLib Matrix4x4 software SIMD overhead.
    internal static Matrix4x4 MultiplyMatrix4x4Scalar(in Matrix4x4 a, in Matrix4x4 b)
        => new(
            a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31 + a.M14 * b.M41,
            a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32 + a.M14 * b.M42,
            a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33 + a.M14 * b.M43,
            a.M11 * b.M14 + a.M12 * b.M24 + a.M13 * b.M34 + a.M14 * b.M44,

            a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31 + a.M24 * b.M41,
            a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32 + a.M24 * b.M42,
            a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33 + a.M24 * b.M43,
            a.M21 * b.M14 + a.M22 * b.M24 + a.M23 * b.M34 + a.M24 * b.M44,

            a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31 + a.M34 * b.M41,
            a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32 + a.M34 * b.M42,
            a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33 + a.M34 * b.M43,
            a.M31 * b.M14 + a.M32 * b.M24 + a.M33 * b.M34 + a.M34 * b.M44,

            a.M41 * b.M11 + a.M42 * b.M21 + a.M43 * b.M31 + a.M44 * b.M41,
            a.M41 * b.M12 + a.M42 * b.M22 + a.M43 * b.M32 + a.M44 * b.M42,
            a.M41 * b.M13 + a.M42 * b.M23 + a.M43 * b.M33 + a.M44 * b.M43,
            a.M41 * b.M14 + a.M42 * b.M24 + a.M43 * b.M34 + a.M44 * b.M44);

    // Matches System.Numerics.Matrix4x4.CreateFromYawPitchRoll(yaw, pitch, roll) using plain scalar floats.
    private static void ComputeYawPitchRollAxes(
        float yaw, float pitch, float roll,
        out float r11, out float r12, out float r13,
        out float r21, out float r22, out float r23,
        out float r31, out float r32, out float r33)
    {
        float halfRoll = roll * 0.5f;
        float sr = MathF.Sin(halfRoll), cr = MathF.Cos(halfRoll);
        float halfPitch = pitch * 0.5f;
        float sp = MathF.Sin(halfPitch), cp = MathF.Cos(halfPitch);
        float halfYaw = yaw * 0.5f;
        float sy = MathF.Sin(halfYaw), cy = MathF.Cos(halfYaw);

        float qx = cy * sp * cr + sy * cp * sr;
        float qy = sy * cp * cr - cy * sp * sr;
        float qz = cy * cp * sr - sy * sp * cr;
        float qw = cy * cp * cr + sy * sp * sr;

        float xx = qx * qx, yy = qy * qy, zz = qz * qz;
        float xy = qx * qy, wz = qz * qw, xz = qz * qx, wy = qy * qw, yz = qy * qz, wx = qx * qw;

        r11 = 1f - 2f * (yy + zz); r12 = 2f * (xy + wz);      r13 = 2f * (xz - wy);
        r21 = 2f * (xy - wz);      r22 = 1f - 2f * (zz + xx); r23 = 2f * (yz + wx);
        r31 = 2f * (xz + wy);      r32 = 2f * (yz - wx);      r33 = 1f - 2f * (yy + xx);
    }

    private static Matrix4x4 CreateYawPitchRollScalar(float yaw, float pitch, float roll)
    {
        if (yaw == 0f && pitch == 0f && roll == 0f)
            return Matrix4x4.Identity;
        ComputeYawPitchRollAxes(yaw, pitch, roll,
            out float r11, out float r12, out float r13,
            out float r21, out float r22, out float r23,
            out float r31, out float r32, out float r33);
        return new Matrix4x4(
            r11, r12, r13, 0f,
            r21, r22, r23, 0f,
            r31, r32, r33, 0f,
            0f,  0f,  0f,  1f);
    }

    /// <summary>Op 0x32c's view, D3DXMatrixLookAtLH with the y axis up; identity until the op runs, as Direct3D's view
    /// starts.</summary>
    private Matrix4x4 View()
    {
        if (_scene3D.Camera is not { } camera) return Matrix4x4.Identity;
        return LookAtLeftHanded(
            new Vector3(camera.Eye.X, camera.Eye.Y, camera.Eye.Z),
            new Vector3(camera.Target.X, camera.Target.Y, camera.Target.Z),
            Vector3.UnitY);
    }

    /// <summary>D3DXMatrixLookAtLH.</summary>
    internal static Matrix4x4 LookAtLeftHanded(Vector3 eye, Vector3 target, Vector3 up)
    {
        float zx = target.X - eye.X, zy = target.Y - eye.Y, zz = target.Z - eye.Z;
        float zLen = MathF.Sqrt(zx * zx + zy * zy + zz * zz);
        zx /= zLen; zy /= zLen; zz /= zLen;

        float xx = up.Y * zz - up.Z * zy;
        float xy = up.Z * zx - up.X * zz;
        float xz = up.X * zy - up.Y * zx;
        float xLen = MathF.Sqrt(xx * xx + xy * xy + xz * xz);
        xx /= xLen; xy /= xLen; xz /= xLen;

        float yx = zy * xz - zz * xy;
        float yy = zz * xx - zx * xz;
        float yz = zx * xy - zy * xx;

        float tx = -(xx * eye.X + xy * eye.Y + xz * eye.Z);
        float ty = -(yx * eye.X + yy * eye.Y + yz * eye.Z);
        float tz = -(zx * eye.X + zy * eye.Y + zz * eye.Z);

        return new Matrix4x4(xx, yx, zx, 0f,
                             xy, yy, zy, 0f,
                             xz, yz, zz, 0f,
                             tx, ty, tz, 1f);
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
}
