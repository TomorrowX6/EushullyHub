<!-- DO NOT EDIT -- generated from vm-map/patch-points-sankai.toml by tools/patch_points_build.py --build -->
# Named patch points — sankai (generated)

Stable site names for OMS fragments (`before site <name> { … }`; mod loader spec §5,
`docs/superpowers/specs/2026-11-03-mod-loader-design.md`). Each point lists its site per script revision;
a fragment compiles only against a revision its point lists.

## `sankai.battle.aftermath`

Script: `AFTERMATH.BIN`

AFTERMATH's entry: a battle has ended with a result. FIELD has set the winning side in G[0x346160] (0 or 1, 2 when neither side wins; -1 while the battle runs, FIELD@0x53d0 to 0x5496), and COMMITPARTY has set each unit's experience from the battle (G[0x79e41d], at most 500, COMMITPARTY@0x54f to 0x58c). AFTERMATH goes on to add that experience to the first side's units (AFTERMATH@0x0 to 0x12e, sankai.experience.before_add), to clear a cell of each of the player's legions after a battle of a mode above 0 (G[0x3437f8], AFTERMATH@0x131 to 0x1d7), and, when the first side won (G[0x346160] = 0), to give a special fleet's item and the magic it teaches, and a ruin floor's item (AFTERMATH@0x1da to 0x30b).

| Revision | Site |
|---|---|
| `sha256:674ac244f6efd29b7093ee1fa3ce52d5eb0fc3bb17abed5322762af3600a489c` | `0x0` |

## `sankai.boot.data_layered`

Script: `INIT2.BIN`

The instruction after op 0x143 (INIT2@0x2a2). Every layer has written its data: INIT2's constants (INIT2@0x0 to 0xe1), the 41 base *INIT scripts (INIT2@0xe6 to 0x15e), INIT2's hook chains and lists (INIT2@0x161 to 0x29c), then each append's AUTORUN, $1$AUTORUN, $2$AUTORUN and $3$AUTORUN, which runs its $n$*INIT layer and fills its slot of the chains. INIT2 goes on to give each of CVINIT's 1,000 colours to the shared profile where it left none (INIT2@0x2a2 to 0x306), to rebuild the world in play when a load restores one (G[0x7923d0] = 1, then SETWORLD, INIT2@0x309 to 0x30e; at a fresh boot current_world is still 0 and SETWORLD returns at once), which reads the tables, to redraw the sea map under a scene on a load inside a scene that plays over the map (G[0x4fba]: SETMAPTEX, SETADJOIN and DRAWZONEPOLY, INIT2@0x311 to 0x31e), and to set G[0x34f103] (INIT2@0x321). The boot tables lie above the saved prefix (G[0x34f102], GS[0x3f0]), so a save holds none of them: SYSTEM4 runs INIT2 on every boot and again while a load restores (SYSTEM4@0x243, before the restore's op 0xae at SYSTEM4@0x28a), so control reaches here again then, with the save's cells back.

| Revision | Site |
|---|---|
| `sha256:32c33954b6ab835f002107159697cc7458b66a8ad7cb9d2208aac786d5063943` | `0x2a2` |

## `sankai.boot.data_ready`

Script: `INIT2.BIN`

INIT2's exit. Every data table is built: the 41 base *INIT scripts, INIT2's constants, hook chains and lists, the appends' $1$AUTORUN to $3$AUTORUN and their layers (op 0x143), and INIT2's own work after them (sankai.boot.data_layered): the colours, the world in play rebuilt by SETWORLD, on such a load the redrawn sea map, and G[0x34f103]. An edit made here comes after that work. SYSTEM4 runs INIT2 on every boot and again while a load restores, so control reaches here again then.

| Revision | Site |
|---|---|
| `sha256:32c33954b6ab835f002107159697cc7458b66a8ad7cb9d2208aac786d5063943` | `0x326` |

## `sankai.experience.before_add`

Script: `AFTERMATH.BIN`

One unit's experience from a battle, before AFTERMATH adds it: for each unit of the first side's legions (G[0x79f0db] row 0, G[0x79f333] of them) whose battle flags G[0x79e8cd] have bit 16 set, AFTERMATH adds the experience COMMITPARTY gave it in the battle (the add's third operand, G[0x79e41d] by legion and slot) to the unit's experience (G[0x344798]); each 100 then makes a level, up to the class's highest (class_max_levels), where the experience goes to 0 (AFTERMATH@0xa1 to 0x105). Local 5 is the legion, local 6 the slot, local 10 the unit's CLINIT class.

| Revision | Site |
|---|---|
| `sha256:674ac244f6efd29b7093ee1fa3ce52d5eb0fc3bb17abed5322762af3600a489c` | `0x9a` |

## `sankai.field.after_loaders_battle`

Script: `FIELD.BIN`

A battle field's settings and geometry are written: FIELD has set field_id (FIELD@0x4c6 to 0x5fd: a duel's field, 199 for a battle of mode 2, the ship's field or the sea area's), cleared the walls, exit areas and objects (FIELD@0x216 to 0x220) and walked the FIINIT chain, all 32 slots, then the FMINIT chain (FIELD@0x6be to 0x72b). Nothing has read them yet: FIELD goes on to take the battle's music (FIELD@0x72e) and set the battle up.

| Revision | Site |
|---|---|
| `sha256:8849db0aef01eeedf5c657894138db647f388b4c65e1e211bb9f763fa09557b8` | `0x72e` |

## `sankai.field.after_loaders_briefing`

Script: `BRIEF.BIN`

A battle field's settings and geometry are written for the briefing: BRIEF has set field_id (BRIEF@0x1d45 to 0x1dfd), cleared the cell grid and the objects (BRIEF@0x1e02 to 0x1e24) and walked the FIINIT and FMINIT chains slot by slot (BRIEF@0x1e31 to 0x1e76). BRIEF goes on to copy the grid into its own preview (BRIEF@0x1e79 to 0x1ed1).

| Revision | Site |
|---|---|
| `sha256:bb2d88370164cd7728210b688b35ac0c319b0a0718f3139d8c980a614d7437a7` | `0x1e79` |

## `sankai.field.after_loaders_map`

Script: `MAP.BIN`

A battle field's settings and geometry are written for the sea map: MAP has set field_id (a ruin floor's field, the ship's, the sea area's or the zone's, MAP@0x12ece to 0x12f74), cleared the cell grid and the objects (MAP@0x12f79 to 0x12f9b) and walked the FIINIT and FMINIT chains slot by slot (MAP@0x12fa0 to 0x12fed). MAP goes on to copy the grid into its own locals (MAP@0x12ff0).

| Revision | Site |
|---|---|
| `sha256:e649015cac3c1ba28e69fcd332dbf6918ee3355c36214a015084ede06d764b29` | `0x12ff0` |

## `sankai.world.after_loaders_debug_field`

Script: `DEBUGFIELD.BIN`

The debug menu's 戦闘１ (DEBUGFIELD) has walked the ZOINIT and MOINIT chains again for current_world (DEBUGFIELD@0xa to 0x77), so the zones and sea areas hold the world in play's records again, written over SETWORLD's. DEBUGFIELD goes on to set up a battle on field 79 (DEBUGFIELD@0x7a to 0x27c).

| Revision | Site |
|---|---|
| `sha256:fd71c0c630d237fa14d1440cd2c8197cf20792aecf3e146bdd85ec43f03c4ede` | `0x7a` |

## `sankai.world.after_loaders_debug_map`

Script: `DEBUGMAP.BIN`

The debug menu's 全体マップ (DEBUGMAP): to list the worlds it has walked the WRINIT chain for each world 0 to 9 (DEBUGMAP@0x16 to 0xea), then set current_world back and walked the chain again for it (DEBUGMAP@0x116 to 0x150), so world_map holds the world in play's settings again. DEBUGMAP goes on to act on the world chosen (DEBUGMAP@0x153): CHANGEWORLD for another world, SETWORLD for world 3.

| Revision | Site |
|---|---|
| `sha256:70ddcd56acdcf85f8bf5c56c182927fe34e683c580ff5c1ff46ff611acb9a706` | `0x153` |

## `sankai.world.after_loaders_new`

Script: `SETWORLD.BIN`

A new world's tables are written: SETWORLD mode 0 (G[0x7923d0] = 0, from INITGAME and CHANGEWORLD) has cleared the world's arrays and walked, slot by slot, the WORLDxx scripts and the WRINIT chain for current_world (SETWORLD@0x477 to 0x4cf), then SETZONE (ZOINIT's chain) and SETMOOR mode 0 (MOINIT's) and SETADJOIN (SETWORLD@0x4d2 to 0x4e2). The `ret` returns to SETWORLD@0x57, which goes on to set up the world's harvests, ruins, ships, forces, legions, reinforcements and obstacles from the tables (SETHARVEST, SETRUIN, SETSHIP, SETFORCE, SETLEG, SETREIN, SETREEF), so an edit made here reaches them.

| Revision | Site |
|---|---|
| `sha256:44e8b76b97973f6db5f7e18c747daf6c159292987907189ed8582c2cb3c2052b` | `0x4e5` |

## `sankai.world.after_loaders_prompt`

Script: `MAP.BIN`

The world in play's settings are written again after the sea map's prompt to move to another world: MAP has set current_world to the other world, walked the WRINIT chain for it to take its name (MAP@0x16d09 to 0x16d53), set current_world back and walked the chain again for it (MAP@0x16d62 to 0x16d9c), so world_map holds the world in play's settings again. MAP goes on to ask 「…に移動しますか？」 with the other world's name (MAP@0x16d9f); CHANGEWORLD then builds that world when the player agrees.

| Revision | Site |
|---|---|
| `sha256:e649015cac3c1ba28e69fcd332dbf6918ee3355c36214a015084ede06d764b29` | `0x16d9f` |

## `sankai.world.after_loaders_restore`

Script: `SETWORLD.BIN`

The world in play's tables are written again while a load restores: SETWORLD mode 1 (G[0x7923d0] = 1, from INIT2@0x309, which SYSTEM4 runs again with the save's cells back) has cleared the world's arrays and walked the WORLDxx scripts and the WRINIT chain for current_world (SETWORLD@0x4f5 to 0x54d), then SETZONE, SETMOOR mode 3 and SETADJOIN (SETWORLD@0x550 to 0x560). The forces, legions and ships are the save's: this mode sets none of them up. The `ret` returns to SETWORLD@0x25, which exits to INIT2@0x311. At a fresh boot control does not reach here: current_world is still 0 (INIT sets it to 1 after INIT2, SYSTEM4@0x298), and mode 1 returns at once (SETWORLD@0x4e6 to 0x4f4).

| Revision | Site |
|---|---|
| `sha256:44e8b76b97973f6db5f7e18c747daf6c159292987907189ed8582c2cb3c2052b` | `0x563` |
