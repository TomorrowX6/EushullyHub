# Example mods (mod loader gates 2, 4, 5 and 6)

Three Himegari mods that patch `SC0000.BIN` (mod loader spec §13, gate 2; `Ome.Engine.Tests/ModLinkerTests.cs`):

- `example.sc0000-page3` inserts a line before the third page (site 0x877, as the gate 7 fragment does);
- `example.sc0000-page4` inserts a line before the fourth page (site 0x8ac);
- `example.sc0000-merge` replaces the third and fourth pages (0x874 through 0x8de) with one line, so it overlaps
  both: linking it with either of the others is a hard conflict.

The first two compose.

- `example.prologue` (gate 4) ships an append catalog: record 0 (`AUTO`) registers record 1 (`SCENE`) as New Game's
  scene (SCJUMP decision 0, which falls back to SC0000 in the base game), and `SCENE` is a full ADV scene built on the
  skeleton of the shipped append scene `$1$SC1260`, so the ADV menu, saving and loading work inside it. When it ends
  it clears the row and the opening follows. A scene called with `run` from another scene cannot open the ADV menu:
  native AGE and the port both stop with "Depth が不正です" (`docs/engine-re.md`). `tools/drive/scenarios/himegari-mod-*.steps` drive it.

- `example.depth-error` raises AGE's interpreter error on purpose. SC0000 `run`s its DETOUR script, which waits
  for text while SC0000's ADV bindings are armed, so a right click there is "Depth が不正です".
  `tools/drive/scenarios/himegari-script-error*.steps` answer the box on both targets.

Gate 5 exported `example.prologue`, `example.sc0000-page3` and `example.sc0000-page4` with `Ome.Cli omp export` and
ran the same scenarios on native AGE.

- `example.kamidori-prologue-line` (gate 6) targets Kamidori with the translation overlay: it inserts a line before
  the first page of the translated `patch/SC0000.bin` (site 0xd0a, fingerprinted on the translated bytes).
  `NaturalBootIntegrationTests.KamidoriTranslatedPrologueFragmentIsTheFirstAdvPage` boots a new game into it.

- `example.arterial-prologue-line` is Arterial's first mod (`docs/modding/games/arterial.md`): a line before the
  first page of its opening scene (site 0xf1c, the instruction that sets `G[0x3141]`), through `arterial.adv`.
  `NaturalBootIntegrationTests.ArterialPrologueFragmentIsTheFirstAdvPage` boots a new game into it, and the
  exported `SC0000.BIN` shows the line on native AGE.
- `example.arterial-character-name` is Arterial's base mod example (M3): a data file of `arterial.tables` that
  renames 龍司's third name, the one his name plate shows in the opening, at `arterial.data.layered`.
  `tools/drive/scenarios/port/arterial-character-name.steps` plays a new game to his first line, SC0000's 24th
  page, and checks the cell at the title. It targets `extended`, so it runs in the port only.
- `example.arterial-debug-menu` opens the developers' debug menu, which Arterial's title builds but never shows,
  from the title's Quit (`docs/modding/games/arterial.md`, "The debug menu"). It targets `native`; the exported
  `TITLE.BIN` opens the same menu on native AGE.
- `example.arterial-event-log` logs every event `arterial-base` raises, with its fields, and keeps the list for the
  driver's `lua` step; `example.arterial-area-point` is a data file whose area part moves area 1's 出現地点.
  `tools/drive/scenarios/port/arterial-debug-events.steps` runs the three: a debug battle won to its RESULT (the
  battle and experience events), then the whole map (the area events, and the moved point).
- `example.arterial-polygon-blends` patches `DEBUG.BIN`, which the debug menu's システム runs, before its polygon
  test waits: one polygon takes a second texture, one the replace blend and one the subtractive blend, which no
  script of the game uses. It targets `native`. `tools/drive/scenarios/port/arterial-debug-reference-diff.steps`
  starts with it and the debug menu, and compares the GPU renderer with the reference there.
- `example.arterial-new-scene` adds three scripts in its own append catalog. AUTO, its record 0, runs at boot: it
  renames 龍司's name plate, gives scene 9990 the mod's SCENE, and puts OFFER in SCJUMP's chain. OFFER offers the scene
  on area 1's map, and SCENE is a shipped append scene's skeleton with three pages of the mod's. It targets `native`;
  `tools/drive/scenarios/arterial-new-scene.steps` plays it with `example.arterial-debug-menu`, on both targets.
- `example.arterial-object-blends` patches `SC0000.BIN` before the first page's text. Six panels draw the choice
  window's frame sheet in object colour modes 0 to 3: on the screen, and into render targets made with kinds 1 and 2.
  The game itself draws modes 2 and 3 only in motion. It targets `native`; `tools/drive/scenarios/arterial-object-blends.steps`
  takes the frame on both targets.

- `example.verita-prologue-line` is Verita's first mod (`docs/modding/games/verita.md`): a line before the first
  page of its opening scene (site 0xa14, the instruction that resets the text layout), through `verita.adv`.
  `NaturalBootIntegrationTests.VeritaPrologueFragmentIsTheFirstAdvPage` boots a new game into it, and the exported
  `SC0000.BIN` shows the line on native AGE.
- `example.verita-speaker-name` is Verita's base mod example (M3): a data file of `verita.tables` that renames the
  name plate セリカ (speaker 1) shows, at `verita.data.layered`. `tools/drive/scenarios/port/verita-speaker-name.steps`
  checks the cell at the title and plays a new game to her first line. It targets `extended`, so it runs in the port
  only.
- `example.verita-debug-menu` opens the developers' debug menu, which Verita's title builds but never shows, from the
  title's Quit (`docs/modding/games/verita.md`, "The debug menu"). It targets `native`; the exported `TITLE.BIN`
  opens the same menu on native AGE.
- `example.verita-event-log` logs every event `verita-base` raises, with its fields, gives one item at
  `verita.data.ready` through the base mod's `give_item`, and keeps the list for the driver's `lua` step;
  `example.verita-map-block` is a data file whose dungeon part gives map 11's block 31 its second music as its first.
  `tools/drive/scenarios/port/verita-debug-events.steps` runs the three: 迷宮マップ１ (the map event, and the changed
  block), then ＡＤＶデバッグ（ＰＧ用） (the experience award).

- `example.bg0-prologue-line` is 戦女神ZERO's first mod (`docs/modding/games/bg0.md`): a line before the first page
  of its opening scene (site 0xdf3, the instruction that resets the text layout), through `bg0.adv`.
  `NaturalBootIntegrationTests.Bg0PrologueFragmentIsTheFirstAdvPage` boots a new game into it, and
  `tools/drive/scenarios/bg0-prologue-line.steps` plays it on both targets, native AGE on the exported `SC0000.BIN`.
- `example.bg0-speaker-name` is 戦女神ZERO's base mod example (M3): a data file of `bg0.tables` that renames the
  name plate セリカ (speaker 1) shows, at `bg0.data.layered`. `tools/drive/scenarios/port/bg0-speaker-name.steps`
  checks the cell at the title and plays a new game to his first line. It targets `extended`, so it runs in the port
  only.
- `example.bg0-debug-menu` opens the developers' debug menu, which 戦女神ZERO's title builds but never shows, from
  the title's Quit (`docs/modding/games/bg0.md`, "The debug menu"). It targets `native`; the exported `TITLE.BIN`
  opens the same menu on native AGE, and its 迷宮マップ（ＰＧ１用） the same field map.
- `example.bg0-event-log` logs every event `bg0-base` raises, with its fields, gives one item at `bg0.data.ready`
  through the base mod's `give_item`, and keeps the list for the driver's `lua` step; `example.bg0-map-block` is a
  data file whose dungeon part gives map 1's block 50, where the party starts, music 14, most of the map's blocks'.
  `tools/drive/scenarios/port/bg0-debug-events.steps` runs the three: 迷宮マップ（ＰＧ１用） (the experience award,
  the map event and the changed block). `tools/drive/scenarios/port/bg0-battle-award.steps` runs the debug menu and
  the event log: 戦闘, won on AUTO, and the award RESULT gives each character in the party.

- `example.koukaku-prologue-line` is 魔導巧殻's first mod (`docs/modding/games/koukaku.md`): a line before the first
  page of its opening scene (site 0xecd, the instruction that turns the tick presentation off), through `koukaku.adv`.
  `NaturalBootIntegrationTests.KoukakuPrologueFragmentIsTheFirstAdvPage` boots a new game into it, and
  `tools/drive/scenarios/koukaku-prologue-line.steps` plays it on both targets, native AGE on the exported
  `SC0000.BIN`.
- `example.koukaku-speaker-name` is 魔導巧殻's base mod example (M3): a data file of `koukaku.tables` that renames
  ヴァイスハイト's name form 1, the name plate 戦場を眺める若き将軍, at `koukaku.data.layered`.
  `tools/drive/scenarios/port/koukaku-speaker-name.steps` checks the cell at the title and plays a new game to his
  first line under that form. It targets `extended`, so it runs in the port only.
- `example.koukaku-debug-menu` opens the developers' debug menu, which 魔導巧殻's title builds but never shows, from
  the title's Quit (`docs/modding/games/koukaku.md`, "The debug menu"). It targets `native`; the exported `TITLE.BIN`
  opens the same menu on native AGE.
- `example.koukaku-event-log` logs every event `koukaku-base` raises, with its fields, gives one item at
  `koukaku.data.ready` through the base mod's `give_item`, and keeps the list for the driver's `lua` step;
  `example.koukaku-battlefield-land` is a data file whose battlefield part makes map 98's cell at row 1, column 1
  沼地. `tools/drive/scenarios/port/koukaku-debug-events.steps` runs the three: 全体マップ (the 100 regions' maps
  loaded at the game's start, the last map 98 with the changed cell, and the end of the first week).
  `tools/drive/scenarios/port/koukaku-battle-award.steps` runs the debug menu and the event log: 戦闘, lost at once on
  a map MPINIT does not have, and the award RESULT gives each commander.

- `example.ladea-prologue-line` is 天秤のLa DEA。's first mod (`docs/modding/games/ladea.md`): a line before the first
  page of its opening scene (site 0xed5, the instruction that turns the tick presentation off), through `ladea.adv`.
  `tools/drive/scenarios/ladea-prologue-line.steps` plays it on both targets, native AGE on the exported `SC0000.BIN`.
- `example.ladea-speaker-name` is 天秤のLa DEA。's base mod example (M3): a data file of `ladea.tables` that renames
  シュリ's name form 1, the name plate 荷物を背負った少女, at `ladea.data.layered`.
  `tools/drive/scenarios/port/ladea-speaker-name.steps` checks the cell at the title and plays a new game to her
  first line under that form. It targets `extended`, so it runs in the port only.
- `example.ladea-debug-menu` opens the developers' debug menu, which 天秤のLa DEA。's title builds but never shows, from
  the title's Quit (`docs/modding/games/ladea.md`, "The debug menu"). It targets `native`; the exported `TITLE.BIN`
  opens the same menu on native AGE.
- `example.ladea-event-log` logs every event `ladea-base` raises, with its fields, gives one 治癒の水・小 at
  `ladea.data.ready` through the base mod's `give_item`, and keeps the list for the driver's `lua` step;
  `example.ladea-floor-chest` is a data file whose floor part makes floor 65's chest in slot 8 give nine 治癒の水・小.
  `tools/drive/scenarios/port/ladea-debug-field.steps` runs the three: 迷宮マップ２ (an experience award for each
  party character, then floor 65 with the changed chest, and the same after a save and its load).
  `tools/drive/scenarios/port/ladea-debug-town.steps` runs the debug menu and the event log: 街, and the town event
  for each of the 20 places. `tools/drive/scenarios/port/ladea-battle-award.steps` runs the same two: 索敵 on floor
  65 starts a battle, AUTO戦闘 wins it, and RESULT raises an award for each party character below the cap.

- `example.rhapsody-prologue-line` is 神のラプソディ's first mod (`docs/modding/games/rhapsody.md`): a line before the
  first page of its opening scene (site 0xe16, the instruction that turns the tick presentation off), through
  `rhapsody.adv`. `tools/drive/scenarios/rhapsody-prologue-line.steps` plays it on both targets, native AGE on the
  exported `SC0000.BIN`.
- `example.rhapsody-debug-menu` opens the developers' debug menu, which 神のラプソディ's title builds but never shows,
  from the title's Quit (`docs/modding/games/rhapsody.md`, "The debug menu"). It targets `native`; the exported
  `TITLE.BIN` opens the same menu on native AGE.
- `example.rhapsody-speaker-name` is 神のラプソディ's base mod example (M3): a data file of `rhapsody.tables` that
  renames ラヴィリエ's name form 1, the name plate 赤い髪の女性, at `rhapsody.data.layered`.
  `tools/drive/scenarios/port/rhapsody-speaker-name.steps` checks the cell at the title and plays a new game to her
  first line under that form. It targets `extended`, so it runs in the port only.
- `example.rhapsody-event-log` logs every event `rhapsody-base` raises, with its fields, gives one 薙ぎ払い at
  `rhapsody.data.ready` through the base mod's `give_skill`, and keeps the list for the driver's `lua` step;
  `example.rhapsody-battlefield-land` is a data file whose stage part makes a cell of stage 41's map 湿地.
  `tools/drive/scenarios/port/rhapsody-debug-stage.steps` runs the three: 全体マップ, stage 41's briefing and battle
  (the stage event at each, with the changed cell), and 戦場から撤退, which ends the stage.

- `example.sankai-tutorial-line` is 珊海王の円環's first mod (`docs/modding/games/sankai.md`): a line before the first
  page of its tutorial, SC0700 (site 0x150e, the instruction that tests the game mode), through `sankai.adv`.
  `tools/drive/scenarios/sankai-tutorial-line.steps` plays it on both targets, native AGE on the exported
  `SC0700.BIN`.
- `example.sankai-debug-menu` opens the developers' debug menu, which 珊海王の円環's title builds but never shows, from
  the title's Quit (`docs/modding/games/sankai.md`, "The debug menu"). It targets `native`; the exported `TITLE.BIN`
  opens the same menu on native AGE.
- `example.sankai-sea-edits` is 珊海王の円環's base mod example (M3): a data file of `sankai.tables` with a world's part,
  which renames zone 75 of world 1 (水の谷３) at `sankai.world.loaded`, and a battle field's part, which gives field 79
  BGM 20 at `sankai.field.loaded`. `example.sankai-event-log` logs every event `sankai-base` raises, with its fields,
  gives one 水神の鉾 to the first side's force at `sankai.battle.close` through the base mod's `give_item`, and keeps
  the list for the driver's `lua` step. Both target `extended`, so they run in the port only.
  `tools/drive/scenarios/port/sankai-debug-battle.steps` runs the three: 戦闘１, a battle on field 79 won to its
  RESULT, then 全体マップ, a save on world 1's sea map and its load, which rebuilds the world with the changed zone.

- `example.double-exp-lua` (Lua scripting gate 4) is the Lua version of the Himegari guide's experience patch: a
  handler on `himegari.experience.after_calculation` doubles `L[0x1]`. `ModLuaLinkTests` links it and runs
  `ADDEXP.BIN` with it and with the guide's OMS patch, and both leave the same state. It targets `extended`, so it
  runs in the port only.
- `example.double-exp-event` (Lua scripting §9.4, gate 5) is the same mod as a subscriber of `himegari-base`'s
  `himegari.experience.award`: it names no address, script or fingerprint and has no `vm`. `ModLuaLinkTests` runs it
  on `ADDEXP.BIN` and compares it with the guide's OMS patch too.
- `example.kamidori-double-exp-event` (Lua scripting gate 13) is the same subscriber on Kamidori, of `kamidori-base`'s
  `kamidori.experience.award`. `ModLuaLinkTests` runs it on both Kamidori installs' `ADDEXP.BIN` and compares it
  with the Kamidori guide's OMS patch.
- `example.lua-random` (Lua scripting gate 11) rolls `math.random` when `SC0000.BIN` is entered, in a `pairs` loop
  and with `math.random()`, and keeps the rolls in `maid.state`; `describe()` gives them to the driver's `lua` step.
  `tools/drive/scenarios/port/himegari-lua-random.steps` runs a new game under `rand-seed 7` and fails unless the
  rolls are the ones every seeded run gives. It also serves to try `--lua-reload` on a copy of the folder.
- `example.random-enemies` (Lua scripting plan §11) is a tech demo of `himegari-base`'s stage events: at
  `himegari.stage.loaded` it replaces each ordinary enemy of the stage with one drawn from every ordinary enemy of the
  game, bosses and named characters kept. It draws a seed at a playthrough's first stage and keeps it in `maid.state`,
  so the playthrough's saves keep its draws and a new game draws another. The pick is a function of the seed, the
  stage and the slot, so the loaders' later runs in a stage get the same answer.
  `tools/drive/scenarios/port/himegari-random-enemies.steps` plays a new game to stage 1 under `rand-seed 7` and fails
  unless the draw is the one every seeded run gives.

- `example.stage-enemies` (data patches gate 8) is a data file and nothing else: `himegari-base`'s
  `himegari.tables` applies its stage parts at `himegari.stage.loaded`. Stage 1's slot 2 gets ハルピュア (810) in
  place of 緑プテテット (200), and stage 2's slot 3 サーペント (834), so at stage 1 slot 3 keeps the stage's own
  unit. `example.stage-enemies-mistake` is the same file with a unit's name the save's code page cannot encode, on
  purpose (`é` in unit 810's `display_name`). No shape can say that, so the link takes the file, which matches the
  kind's shape; the boot's notice and `diagnostics/lua.log` name the file and the path, and nothing of it is applied,
  its stage part included. A mistake a shape can say, such as a misspelt field, fails the link instead
  (`omp check`; [docs/modding/data-files.md](../../../docs/modding/data-files.md), "Shapes"). The port
  scenarios `tools/drive/scenarios/port/himegari-stage-enemies.steps` (a new game to stage 1, the camp and back, a
  field save and its load), `himegari-stage-enemies-load.steps` and `-load-without.steps` (that save loaded from the
  title with the mod and without it) and `himegari-stage-enemies-mistake.steps` drive them; their headers give the
  commands.
- `example.kamidori-stage-enemies` (data patches gate 8) does the same on Kamidori with `kamidori.tables`: slot 1 of
  ◆開けた涼風西湖畔◆ (stage 51), which its spawner places at the floor's start, gets 緑プテテット (761) in place of
  ハルピュア (331), and slot 3 of 蒼月の南湖畔 (stage 52) 赤プテテット (762), so stage 51's slot 3 keeps its own 水精
  (402). Its part is applied again where INFO's third tab, アイテム情報, runs the floor's loaders again for its
  獲得地点 view, and where the stage list runs a stage's loaders for its preview.
  `example.kamidori-stage-enemies-mistake` gives unit 761 a `display_name` with `é` on purpose, which the base mod
  refuses at the boot, as the Himegari twin does. The port scenarios
  `tools/drive/scenarios/port/kamidori-stage-enemies.steps` (INFO off a floor, the floor entered afresh, INFO on it,
  a floor save and its load), `kamidori-stage-enemies-list.steps` (the stage list's preview),
  `kamidori-stage-enemies-lake.steps` (saves on 蒼月の南湖畔 loaded with the mod),
  `kamidori-stage-enemies-load-without.steps` (the floor save loaded from the title without the mod) and
  `kamidori-stage-enemies-mistake.steps` drive them. They start from saves in the clean install's story: one in ウィル's
  workshop when シセティカ湖 has just opened, before the first visit to 蒼月の南湖畔, and two on 蒼月の南湖畔 (turns 1
  and 5), at the slots each header names. The repository does not ship them.
- `example.unit-stats` and `example.kamidori-unit-stats` (the data patches plan's derived values, §5.3) each raise
  one unit's maximum HP, which the game copies into the unit's saved stats when it joins (each game's guide page,
  "A unit keeps a copy of its definition" and "A character keeps a copy of its definition").
  `tools/drive/scenarios/port/himegari-unit-stats.steps` starts a new game with the Himegari one, where リリィ (unit
  2) joins and her saved stats take the edit, and saves; `himegari-unit-stats-load-without.steps` loads that save
  without the mod, where her definition is the game's own and her saved stats keep the edit.
  `kamidori-unit-stats.steps` loads the Kamidori workshop save (above) with the Kamidori one: ウィル (unit 1)
  joined long before, so his definition holds the edit and his saved stats the save's own.

- `example.kamidori-title-hover` makes Kamidori's title draw the hovered button in the same tick that finds it. The
  title's 50 ms mouse callback (`TITLE@0x182`) draws the highlight first and reads the cursor second, so a hover
  shows one tick late, 50 to 100 ms after the cursor arrives, on native AGE and the port alike. Himegari's title and
  every other Kamidori menu read the cursor first. The fragment swaps the two calls and skips the draw on a tick
  that started an action, which draws its own. Measured on native AGE on 2026-11-15, the hover showed within
  50 ms (the original took up to about 100 ms), and Load Data and Option still opened and returned. It targets the untranslated
  `TITLE.BIN`; the translated one has the same code at the same offsets, and the fragment names its fingerprint.

Each folder is an unpacked Open Maid Pack; `Ome.Cli omp build DIR` packs one into a `.omp` with stored plans.
