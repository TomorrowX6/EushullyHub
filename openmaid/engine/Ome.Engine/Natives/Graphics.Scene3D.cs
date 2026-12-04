using System.Globalization;
using System.Numerics;
using Ome.Engine.Devices;
using Ome.Engine.Sys4;

namespace Ome.Engine.Natives;

/// <summary>A mesh slot's file (AGE 4.38D, op 0x329): the catalog record it was loaded from and the mesh read from it,
/// which a run with no catalog has none of.</summary>
public readonly record struct Scene3DMesh(long ResourceId, string Name, XMesh? Geometry = null);

/// <summary>A Direct3D light as op 0x32e sets it (native keeps a D3DLIGHT9): its type, its position, its direction
/// (normalized, as native stores it), its diffuse colour (0xAARRGGBB) and its range.</summary>
public readonly record struct Scene3DLight(int Type, (float X, float Y, float Z) Position,
                                           (float X, float Y, float Z) Direction, uint DiffuseArgb, float Range);

/// <summary>
/// AGE 4.38D's 3D scene as the scripts set it (ops 0x324 to 0x32f): mesh slots, a camera, an ambient colour, lights,
/// and the display's three effect objects (the rain, the snow and the leaves) with the two handles the frame walk draws
/// them at. 創刻のアテリアル's title builds its drifting leaves with it, and DEBUG.BIN all three; the frame lowering
/// draws them (Graphics.Scene3DLowering.cs; docs/superpowers/specs/2026-11-20-title-leaves-design.md for the leaves,
/// docs/engine-re.md, "The 3D scene", for the other two).
/// </summary>
/// <remarks>Native keeps all of it across a scene reset: only the opcodes, the manager's constructor and a lost device
/// touch the mesh slots, the lights and the camera, and only op 0x324 and the display's destructor release the
/// effects. So it is not scene state here either.</remarks>
public readonly record struct Scene3DProjection(float FieldOfViewDegrees, float Near, float Far)
{
    /// <summary>The manager constructor's: 45°, 1 and 1000.</summary>
    public static Scene3DProjection Default { get; } = new(45f, 1f, 1000f);
}

public sealed class Scene3DState
{
    /// <summary>Native's mesh slots (manager +0xc5f4), which op 0x32b releases one by one.</summary>
    public const int MeshSlotCount = 1000;
    /// <summary>Native's light records (manager +0xd5bc) and their enabled flags (+0xd594).</summary>
    public const int LightCount = 10;

    private readonly Dictionary<int, Scene3DMesh> _meshes = new();
    private readonly Scene3DLight?[] _lights = new Scene3DLight?[LightCount];

    /// <summary>The mesh each loaded slot holds.</summary>
    public IReadOnlyDictionary<int, Scene3DMesh> Meshes => _meshes;
    /// <summary>The lights that are set and enabled, by index.</summary>
    public IReadOnlyList<Scene3DLight?> Lights => _lights;
    /// <summary>Op 0x32c's camera: an eye point and the point it looks at, with the y axis up. Null until set.</summary>
    public ((float X, float Y, float Z) Eye, (float X, float Y, float Z) Target)? Camera { get; internal set; }
    /// <summary>Op 0x32d's ambient colour (0xAARRGGBB). Null until set.</summary>
    public uint? AmbientArgb { get; internal set; }
    /// <summary>Op 0x325's two handles: the frame walk starts the first effect when it reaches the first, and draws
    /// the effects when it reaches the second.</summary>
    public (long First, long Second) EffectHandles { get; internal set; }
    /// <summary>Op 0x327's effect, the display's first (+0x408).</summary>
    public Scene3DRainEffect? Rain { get; internal set; }
    /// <summary>Op 0x326's effect, the display's second (+0x40c).</summary>
    public Scene3DSnowEffect? Snow { get; internal set; }
    /// <summary>Op 0x328's effect, the display's third (+0x410).</summary>
    public Scene3DLeafEffect? Leaf { get; internal set; }
    /// <summary>
    /// The view the display last handed its effects (+0x458). Native copies it from the manager's view (+0xa3a8) only
    /// when it sets the Direct3D device up (gfx_setup_3d_transforms_and_lights@0x486260): at the start, when the view
    /// is the identity, and on a screen-mode switch or a reset device, when it is op 0x32c's camera. Op 0x32c sets only
    /// the device's view. The snow projects with this one; the rain and the leaves are drawn with the device's.
    /// </summary>
    public Matrix4x4 EffectView { get; internal set; } = Matrix4x4.Identity;
    /// <summary>The device's projection (manager +0xd9e4 to +0xd9ec), which the rain and the leaves are drawn with.
    /// AGE 4.43B's op 0x33d sets it; the manager's constructor (0x499e60 in 4.43B) gives 45°, 1 and 1000, the
    /// projection 4.38D fixes.</summary>
    public Scene3DProjection Projection { get; internal set; } = Scene3DProjection.Default;
    /// <summary>The projection the display last handed its effects (+0x418), with <see cref="EffectView"/>: the snow
    /// projects with it.</summary>
    public Scene3DProjection EffectProjection { get; internal set; } = Scene3DProjection.Default;
    /// <summary>AGE 4.43B's op 0x33f: the blend mode the three effects are drawn with (the display's +0x4ec: 1 additive,
    /// 2 one and zero, 3 reverse subtract, any other value the alpha blend), and the colour the leaves are multiplied by
    /// (+0x4f0). The display's constructor (0x450980) makes them 0 and opaque white, which are 4.38D's.</summary>
    public int EffectBlendMode { get; internal set; }

    /// <inheritdoc cref="EffectBlendMode"/>
    public uint LeafColorArgb { get; internal set; } = 0xffffffff;

    /// <summary>The blend <see cref="EffectBlendMode"/> names (display_scene_effects_at_handle@0x450ec0).</summary>
    public FramePolygonBlend EffectBlend => EffectBlendMode switch
    {
        1 => FramePolygonBlend.Additive,
        2 => FramePolygonBlend.Replace,
        3 => FramePolygonBlend.Subtractive,
        _ => FramePolygonBlend.Alpha,
    };

    internal void SetMesh(int slot, Scene3DMesh mesh) => _meshes[slot] = mesh;
    internal bool RemoveMesh(int slot) => _meshes.Remove(slot);
    internal void ClearMeshes() => _meshes.Clear();
    internal void SetLight(int index, Scene3DLight? light) => _lights[index] = light;
}

// The 3D scene's ops, each one call as native runs it (gfx_mesh_slot_load, gfx_set_view_look_at, gfx_set_light and
// the rest; each carries its reading in the Ghidra image /arterial/4.38D).
public sealed partial class Graphics
{
    private readonly Scene3DState _scene3D = new();

    /// <summary>The 3D scene the scripts have set.</summary>
    public Scene3DState Scene3D => _scene3D;

    /// <summary>Whether the 3D scene has at least one active drawable effect (rain, snow, or leaves).</summary>
    public bool HasActiveScene3DEffects
        => _screenWidth > 0 && _screenHeight > 0 && (HasFirstHandleEffects || HasSecondHandleEffects);

    /// <summary>Op 0x329: load a catalog file into a mesh slot. Native releases the slot's mesh first, whether or not
    /// the load then succeeds. False when the file is no text Direct3D .X mesh (<see cref="XMeshDecoder"/>);
    /// <paramref name="name"/> is then the file native's error names. With no catalog (a headless run) every load
    /// succeeds, and the slot holds no geometry.</summary>
    public bool LoadMesh(long resourceId, int slot, out string name)
    {
        _scene3D.RemoveMesh(slot);
        name = resourceId.ToString(CultureInfo.InvariantCulture);
        XMesh? geometry = null;
        if (_res != null)
        {
            name = _res.RecordName(resourceId) ?? name;
            AssetEntry? entry = _res.ResolveMesh(resourceId);
            if (entry == null) return false;
            name = entry.Name;
            try
            {
                geometry = _res.DecodeMesh(entry);
            }
            catch (OutOfMemoryException)
            {
                RecoverMemoryPressure();
                try { geometry = _res.DecodeMesh(entry); }
                catch (Exception error) when (error is XMeshFormatException or IOException
                                                  or InvalidDataException or UnauthorizedAccessException
                                                  or OutOfMemoryException)
                {
                    _print(error.Message);
                    return false;
                }
            }
            catch (Exception error) when (error is XMeshFormatException or IOException
                                              or InvalidDataException or UnauthorizedAccessException)
            {
                _print(error.Message);
                return false;
            }
        }
        _scene3D.SetMesh(slot, new Scene3DMesh(resourceId, name, geometry));
        _timeline?.Event("mesh-load", new() { ["slot"] = slot, ["resource"] = resourceId, ["name"] = name });
        return true;
    }

    /// <summary>Op 0x32a: release a mesh slot.</summary>
    public void ReleaseMesh(int slot) => _scene3D.RemoveMesh(slot);

    /// <summary>Op 0x32b: release every mesh slot.</summary>
    public void ReleaseAllMeshes() => _scene3D.ClearMeshes();

    /// <summary>The engine build's <c>GfxRules.CameraHandsEffectsTheView</c>: whether op 0x32c hands the display's
    /// effects the transforms at once (AGE 4.43B), where older builds hand them at the next device setup.</summary>
    public bool CameraHandsEffectsTheView { get; init; }

    /// <summary>Op 0x32c: the camera, a left-handed look-at view from <paramref name="eye"/> to
    /// <paramref name="target"/> with the y axis up. With <see cref="CameraHandsEffectsTheView"/> the display's effects
    /// take the new view at once.</summary>
    public void SetCameraLookAt((float X, float Y, float Z) eye, (float X, float Y, float Z) target)
    {
        _scene3D.Camera = (eye, target);
        if (CameraHandsEffectsTheView) HandEffectsTheTransforms();
        if (HasActiveScene3DEffects) RequestPresentation();
    }

    /// <summary>AGE 4.43B's op 0x33d (gfx_set_projection_fov_near_far@0x48a5a0): the device's projection, a field of
    /// view in degrees with its near and far planes, which the display's effects take at once
    /// (display_scene_effects_set_transforms@0x450a80, called whenever the display exists, manager +0xc600). Native
    /// checks none of the three.</summary>
    public void SetProjection(float fieldOfViewDegrees, float near, float far)
    {
        _scene3D.Projection = new Scene3DProjection(fieldOfViewDegrees, near, far);
        HandEffectsTheTransforms();
        if (HasActiveScene3DEffects) RequestPresentation();
    }

    /// <summary>Op 0x32d: the ambient light colour (0xAARRGGBB).</summary>
    public void SetAmbientLight(uint argb)
    {
        _scene3D.AmbientArgb = argb;
        if (HasActiveScene3DEffects) RequestPresentation();
    }

    /// <summary>Op 0x32e: set a light and enable it. Native normalizes the direction.</summary>
    public void SetLight(int index, int type, (float X, float Y, float Z) position,
                         (float X, float Y, float Z) direction, uint diffuseArgb, float range)
    {
        float length = MathF.Sqrt(direction.X * direction.X + direction.Y * direction.Y + direction.Z * direction.Z);
        if (length > 0) direction = (direction.X / length, direction.Y / length, direction.Z / length);
        _scene3D.SetLight(index, new Scene3DLight(type, position, direction, diffuseArgb, range));
        if (HasActiveScene3DEffects) RequestPresentation();
    }

    /// <summary>Op 0x32f: disable a light.</summary>
    public void DisableLight(int index)
    {
        _scene3D.SetLight(index, null);
        if (HasActiveScene3DEffects) RequestPresentation();
    }

    /// <summary>Op 0x325: the two handles the frame walk draws the effects at.</summary>
    public void SetEffectHandles(long first, long second)
    {
        _scene3D.EffectHandles = (first, second);
        if (HasActiveScene3DEffects) RequestPresentation();
    }

    /// <summary>Op 0x33f: the effects' blend mode and the leaves' colour (<see cref="Scene3DState.EffectBlendMode"/>).
    /// </summary>
    public void SetEffectBlendAndColor(int blendMode, uint leafColorArgb)
    {
        _scene3D.EffectBlendMode = blendMode;
        _scene3D.LeafColorArgb = leafColorArgb;
        if (HasActiveScene3DEffects) RequestPresentation();
    }

    /// <summary>Op 0x324: release the display's three effect objects. The two handles stay.</summary>
    public void ReleaseEffects()
    {
        bool hadEffects = _scene3D.Rain != null || _scene3D.Snow != null || _scene3D.Leaf != null;
        _scene3D.Rain = null;
        _scene3D.Snow = null;
        _scene3D.Leaf = null;
        if (hadEffects) RequestPresentation();
    }

    /// <summary>gfx_setup_3d_transforms_and_lights@0x486260, as a screen-mode switch runs it: the display hands its
    /// effects the projection, the camera's view and the world again (<see cref="Scene3DState.EffectView"/>).</summary>
    public void SetUpDeviceTransforms()
    {
        HandEffectsTheTransforms();
        if (HasActiveScene3DEffects) RequestPresentation();
    }

    // display_scene_effects_set_transforms: the display keeps the device's projection and view (and the identity world)
    // for its effects.
    private void HandEffectsTheTransforms()
    {
        _scene3D.EffectView = View();
        _scene3D.EffectProjection = _scene3D.Projection;
    }

    /// <summary>
    /// The pixel shader level native keeps at manager +0xb62c (gfx_create_device_objects@0x4907f0, at device creation):
    /// display:PixelShader when it is 0, 1 or 2, otherwise what the device offers (2 for pixel shader 2.0 or above, 1
    /// for 1.x, 0 below). The port's renderers take the device as 2. Op 0x326 reads it (native builds the snow only above
    /// 0), and so does start-up: the composite surfaces 36 and 37 are render targets of kind 1 at level 2 and of kind 2
    /// below it (<see cref="CreateCompositeSurfaces"/>).
    /// </summary>
    public int PixelShaderLevel
    {
        get => _pixelShaderLevel;
        init
        {
            _pixelShaderLevel = value;
            CreateCompositeSurfaces();
        }
    }

    private int _pixelShaderLevel = 2;

    /// <summary>The level a display:PixelShader setting gives the port.</summary>
    public static int PixelShaderLevelFor(int setting) => setting is >= 0 and <= 2 ? setting : 2;

    /// <summary>Op 0x327: build the display's first effect, the rain, with <paramref name="drops"/> drops, in place of
    /// the one it had. Its drops draw from the game's generator.</summary>
    public void SetRainEffect(long drops)
    {
        _scene3D.Rain = new Scene3DRainEffect(drops, GameRandom);
        RequestPresentation();
        _timeline?.Event("rain-effect", new() { ["drops"] = drops });
    }

    /// <summary>Op 0x326 (Set3DEffectSnow): build the snow effect with <paramref name="flakes"/> flakes of a surface
    /// slot's texture, in place of the one the display had. Its flakes draw from the game's generator. Native acts only
    /// when the pixel shader level is above 0 (<see cref="PixelShaderLevel"/>), and says nothing otherwise. False when
    /// the slot holds no texture: native traces it and leaves the effect as it was.</summary>
    public bool SetSnowEffect(long flakes, int textureSlot, float speed, long option)
    {
        if (PixelShaderLevel <= 0) return true;
        if (!_surfaceImages.ContainsKey(textureSlot) && !_surfaceResources.ContainsKey(textureSlot)) return false;
        _scene3D.Snow = new Scene3DSnowEffect(flakes, textureSlot, speed, option, GameRandom);
        RequestPresentation();
        _timeline?.Event("snow-effect", new() { ["flakes"] = flakes, ["texture"] = textureSlot });
        return true;
    }

    /// <summary>Op 0x328 (Set3DEffectLeaf): build the leaf effect with <paramref name="count"/> leaves, in place of
    /// the one the display had, and give it the mesh of each named slot. Its leaves draw from the game's generator
    /// (<see cref="GameRandom"/>). Returns the slots that hold no mesh, which native traces and skips.</summary>
    public IReadOnlyList<int> SetLeafEffect(long count, IReadOnlyList<int> meshSlots)
    {
        var meshes = new List<Scene3DMesh>(meshSlots.Count);
        List<int>? empty = null;
        foreach (int slot in meshSlots)
        {
            if (_scene3D.Meshes.TryGetValue(slot, out Scene3DMesh mesh)) meshes.Add(mesh);
            else (empty ??= new List<int>()).Add(slot);
        }
        _scene3D.Leaf = new Scene3DLeafEffect(count, meshes, GameRandom);
        RequestPresentation();
        _timeline?.Event("leaf-effect", new() { ["leaves"] = count, ["meshes"] = meshes.Count });
        return empty ?? (IReadOnlyList<int>)System.Array.Empty<int>();
    }
}
