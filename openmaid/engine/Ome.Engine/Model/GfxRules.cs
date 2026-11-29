namespace Ome.Engine.Model;

/// <summary>
/// The graphics rules an engine build gives the graphics natives (docs/superpowers/specs/2026-11-12-engine-layering-design.md
/// §7.3). The builds that differ are declared in <c>Ome.Engine.Vm/EngineBuilds.cs</c>.
/// </summary>
/// <param name="UnboundObjectReadsAbsent">Whether op 0x215's object query reads an object that no draw-texture has
/// bound as absent (-1) instead of its source slot. 4.33G's worker <c>0x486120</c> tests bit 0 of the record first;
/// 4.24J's returns the slot (docs/engine-re.md, "SYS4433 reads a draw-unbound object as absent";
/// <see cref="GfxState.QuerySlot"/>).</param>
/// <param name="SpriteAlphaTest">Whether an object's draw keeps the alpha test D3DX's sprite turns on at
/// <c>Begin(D3DXSPRITE_ALPHABLEND)</c>, so a texel whose alpha is 0 is not written. Only a copy (colour mode 2 into a
/// kind-1 render target, <see cref="BlendKind.Copy"/>) shows it; the other blends leave the target as it is for such a
/// texel (docs/engine-re.md, "Object blend modes").</param>
/// <param name="GuardsFrameSurface">Whether start-up guards slot 38, the frame's surface, from the release worker as well
/// as the composite surfaces 36 and 37. 4.24J's start-up sets only those two guards; 4.24N's, 4.33G's and 4.38D's set
/// the third too, whether or not they create the surface (docs/engine-re.md, "Engine-owned surfaces").</param>
/// <param name="CameraHandsEffectsTheView">Whether op 0x32c hands the display's 3D effects the projection, the new view
/// and the world at once, as AGE 4.43B's camera (0x48a050) does whenever the display exists; older builds' hand them
/// only at the next device setup. Only the snow projects with the transforms it was handed (docs/engine-re.md, "Arterial
/// against 魔導巧殻, triaged").</param>
/// <param name="PolygonTriangleLists">Whether bit 1 of op 0x320's flags makes a polygon a triangle list, its vertices
/// taken three at a time, when bit 0 (a fan) is clear. AGE 4.48I's gfx_render_polygon (<c>0x49ffe0</c>) draws
/// D3DPT_TRIANGLELIST for it; older builds draw a strip whatever bit 1 is (docs/engine-re.md, "神のラプソディ against
/// 珊海王の円環, triaged").</param>
public sealed record GfxRules(bool UnboundObjectReadsAbsent, bool SpriteAlphaTest = true, bool GuardsFrameSurface = false,
                              bool CameraHandsEffectsTheView = false, bool PolygonTriangleLists = false);
