<!-- DO NOT EDIT -- generated from vm-map/patch-points-rhapsody.toml by tools/patch_points_build.py --build -->
# Named patch points — rhapsody (generated)

Stable site names for OMS fragments (`before site <name> { … }`; mod loader spec §5,
`docs/superpowers/specs/2026-11-03-mod-loader-design.md`). Each point lists its site per script revision;
a fragment compiles only against a revision its point lists.

## `rhapsody.boot.data_layered`

Script: `INIT2.BIN`

The instruction after op 0x143 (INIT2@0x26e). Every layer has written its data: the 27 base *INIT scripts (INIT2@0x0 to 0x4e), INIT2's hook chains and constants (INIT2@0x51 to 0x268), then each append's AUTORUN, $1$AUTORUN and $2$AUTORUN, which runs its $n$*INIT layer and fills its slot of the chains. INIT2 goes on to give each of CVINIT's 4,000 colours to the shared profile where it left none (INIT2@0x26e to 0x2d2), to rebuild the battle map (its map and unit chains, SETMAPTEX, SETHEX) or the world map (SETWORLDTEX) under a scene, on a load inside a scene that plays over the map (G[0x46d7], INIT2@0x2d5 to 0x302), which reads the tables, to clear bits 0 and 1 of G[0xa2183] and zero G[0xa4a14] for each of 100 ids whose bit 1 is set and whose G[0xa6cd8] and G[0x197375] are 0 (INIT2@0x305 to 0x38c), and to set G[0xb3e49] (INIT2@0x38f). The boot tables lie above the saved prefix (G[0xb3e48], GS[0x35a]), so a save holds none of them: SYSTEM4 runs INIT2 on every boot and again while a load restores (SYSTEM4@0x2ac, before the restore at SYSTEM4@0x2f0), so control reaches here again then, with the save's cells back.

| Revision | Site |
|---|---|
| `sha256:6fad500b430274fbd656ef87dfe515d93f479fb69a295e7cb11f17c58f7944c1` | `0x26e` |

## `rhapsody.boot.data_ready`

Script: `INIT2.BIN`

INIT2's exit. Every data table is built: the 27 base *INIT scripts, INIT2's hook chains and constants, the appends' $1$AUTORUN and $2$AUTORUN and their layers (op 0x143), and INIT2's own work after them (rhapsody.boot.data_layered): the colours, on such a load the rebuilt battle or world map, the 100 ids' cells and G[0xb3e49]. An edit made here comes after that work. SYSTEM4 runs INIT2 on every boot and again while a load restores, so control reaches here again then.

| Revision | Site |
|---|---|
| `sha256:6fad500b430274fbd656ef87dfe515d93f479fb69a295e7cb11f17c58f7944c1` | `0x394` |

## `rhapsody.stage.after_map_loaders_briefing`

Script: `BRIEF.BIN`

The briefing's map and deployment are written: BRIEF has cleared the same arrays and walked the MPINIT and USINIT chains slot by slot (BRIEF@0xcbb to 0xd8f) for field_map and deployment_set, copied from the stage's STINIT cells (BRIEF@0x3d to 0x50). The `ret` returns to BRIEF@0x7c, which copies the map's size and layers 0 to 2 into the battle's cells and runs SETHEX to draw the stage's preview.

| Revision | Site |
|---|---|
| `sha256:6ce65cdac4153b0b27e78daa1ea173a7f44435340b7ff6f8dbc454cb0e2806fe` | `0xd92` |

## `rhapsody.stage.after_map_loaders_field`

Script: `FIELD.BIN`

A stage's map and deployment are written: FIELD has cleared the tile pictures, layer 0 and the deployment arrays and walked the MPINIT and USINIT chains slot by slot (FIELD@0x1584b to 0x1591f) for field_map and deployment_set, which it copied from the stage's STINIT cells (FIELD@0xba to 0xcd). The `ret` returns to FIELD@0x209, where a new battle (G[0x66fe] 0) copies the map's size and layers into the battle's saved cells (FIELD@0x209 to 0x304) and later places the deployment's units (FIELD@0x3331 and after). FIELD calls the walk only while scene_over_map is 0 (FIELD@0x1f8), so this point is skipped with it. FIELD's opening runs on each entry and again on a load inside the field, up to its restore (FIELD@0x9b5).

| Revision | Site |
|---|---|
| `sha256:f504fc95fdea5321d250215053adad98d1ff9ce17c59f177a21c532a890f6356` | `0x15922` |

## `rhapsody.stage.after_map_loaders_restore`

Script: `INIT2.BIN`

On a load inside a scene that plays over the stage (scene_over_map and G[0x66fc] set, INIT2@0x2d5 to 0x2e3), INIT2 has cleared the same arrays and walked the MPINIT and USINIT chains slot by slot (INIT2@0x396 to 0x46a) for the saved field_map and deployment_set. The `ret` returns to INIT2@0x2e6, which runs SETMAPTEX and SETHEX to draw the map beneath the scene. This comes after rhapsody.boot.data_layered and before rhapsody.boot.data_ready.

| Revision | Site |
|---|---|
| `sha256:6fad500b430274fbd656ef87dfe515d93f479fb69a295e7cb11f17c58f7944c1` | `0x46d` |

## `rhapsody.stage.before_contracts`

Script: `RESULT.BIN`

A stage has ended and RESULT is giving its results: FIELD runs RESULT once battle_result is set and the scenes SCJUMP offers after a battle (context 6) have played (FIELD@0x1562d to 0x156b2). RESULT has played the result's sound and the speaker's voice (RESULT@0x0 to 0x156), and on a victory of a stage not yet cleared set stage_cleared for current_stage (RESULT@0x480 to 0x4af). Next it runs CHECKCONTRACT (RESULT@0x4bb), then counts and gives the quests' rewards and the first-clear bonuses.

| Revision | Site |
|---|---|
| `sha256:fd4dd23d3fd388fa299325586398b3cb334fa2ac0d8c4865b9deda2e208449a4` | `0x4b4` |
