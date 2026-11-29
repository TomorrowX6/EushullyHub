# Modding Sankaiou no Yubiwa

珊海王の円環-specific facts for the generic guides. The identity block (game id, engine ABI, modules, tables, patch
points) is generated on [the games page](README.md#sankaiou-no-yubiwa).

Script mods, text packages, data files and Lua mods work for this game (modding level M3), through its base mod,
`sankai-base`: it names the game's cells, declares its events, gives a helper and accepts the data kind
`sankai.tables`. The generated page says which level the game is at.

## Install and options

The install this guide was written against mounts three append catalogs, `APPEND01.AAI`, `APPEND02.AAI` and
`APPEND03.AAI` (selectors 1 to 3), and its title screen shows `Version 1.04.0015` and the three appends' lines; its
scripts are 469 base and 195 append records. Its folder also holds 45 loose scripts and eight loose pictures beside the
catalogs. AGE opens a loose file named for a record before it reads the record from the archive, and so does the port,
so a loose script is the one that runs and the one a fragment's fingerprint names. A profile made on it in the
launcher needs nothing else, so the guides' commands take `--profile <profile>` alone. Without a profile, they take
the game's options:

| Install | Options |
|---|---|
| 珊海王の円環 | `--game sankai --game-root DIR` |

- **From source:** the conventional install is `games/sankai/` beside the repository, so `--game-root ../games/sankai`
  from `age-reimpl/`. The port is `.\run-godot.cmd -Game sankai`, with `-Mod PATH` for a mod. The driver is
  `py -3.11 -X utf8 tools/drive.py --game sankai port start --mod PATH`. Its points for the game include `title.start`
  (Game Start on the title screen), `title.quit` (Quit), `start.begin` (開始 on GAMESTART's page of scenarios),
  `adv.next`, and `menu.save` and `menu.load`, the SAVE and LOAD buttons of the ship's wheel a page's right click opens
  (the driver's [珊海王の円環 points](../../../tools/drive/sankai.toml)).
- Game Start opens GAMESTART, a row of seven WANTED posters, one a scenario. The first, the tutorial (チュートリアル編),
  is selected at first, and 開始 starts it at SC0700; the second, アリツ・グラナドス編, is the story mode, which opens
  at SN0000 through NOVEL.
- Native AGE shows Japanese dialogs, so `dialogs` and `answer` use Japanese labels. コメント編集 on a saved slot keeps
  a comment to 324 pixels at 18 for a full-width character and 9 for a half-width one: at most 18 full-width
  characters, as its prompt says.
- The menu bar, the fullscreen strip, the 終了 dialog and 設定 are the port's own.
- `use sankai.globals` names the cells by [the global reference](../../global-reference-sankai.md); a cell it does not
  name is written by its address (`G[0x3f19]`), as the decompiled scripts print it.

## First mod values

The values for [your first mod](../first-mod.md), on the tutorial, the scenario a new game selects first:

| Step | Value |
|---|---|
| Page | The tutorial's first page (アナスタシア's `「おかえりなさいませ、ご主人様。…」`), in `SC0700.BIN`. |
| Site | `0x150e` |
| Fingerprint | `sha256:44b58d56323a4363a4d14973a2c76aa90b95c47afd192c597c098ebb297da65f` |

A page of this game starts at the instruction that tests the game mode (`G[0x0] == 4`, the story mode), before it
resets the text layouts. That instruction is the site to insert a page before:

```text
oms 1
patch "SC0700.BIN" fingerprint "sha256:44b58d56323a4363a4d14973a2c76aa90b95c47afd192c597c098ebb297da65f"
use sankai.adv

before site 0x150e {
    "[MOD] Hello from my first mod."
}
```

The finished mod is [example.sankai-tutorial-line](../../../oms/examples/mods/example.sankai-tutorial-line/). Its line
is the first page on both targets (native AGE on the exported `SC0700.BIN`, and the port with `--mod`), at
`SC0700@0x155e`; the game's own first page follows it, at `SC0700@0x178a` (the driver's
[tutorial line](../../../tools/drive/scenarios/sankai-tutorial-line.steps) scenario, 2026-11-28).

## Dialogue lines

The prelude's template is `line(text, speaker = none, face = none, voice = none, form = 0x0, sound = none)`:

```text
アナスタシア "「おかえりなさいませ、ご主人様。ボクの名前はアナスタシア。ここからはゲームのチュートリアルなのです」" (voice: 0x1db)
アリツ "「なぁ頭領、ちょっと相談があるんだけど」" (face: 0x6d, voice: 0x257)
ヴィート "（その通りだ）" (face: 0x169, voice: 0x51a, form: 0x1)
"このマップは『孤児院』を護りながら戦う特殊ルールとなります。" (sound: 0x67)
```

- A **speaker** is a name of the prelude's `speaker` enum, the index into the names CNINIT writes: a row of six name
  forms for each character. The enum names the 66 speakers the scenes set. A name that is not an identifier, or that
  two ids share, carries its id, with the name in a comment: ソーニャ, アニエス, ラファエラ, ダモン, ウルリカ and ルェアイ
  have two ids each (`speaker_0x2` and `speaker_0x51` are ソーニャ), ボルハ three. アムドシアス (`0x29`) is the first
  append's. A line without a speaker is narration.
- `form` picks the name form the name plate shows, 0 (the default) to 5: ヴィート's form 1 is `魔鎌`. Form 0 shows the
  character's full name instead while the options say so (an option bit of `G[0xa9c9]`). Any other value shows
  `？？？？`; the scenes' pages in form -1 stay core statements.
- `face` is the face picture the message window shows, a picture's resource id; a line without one shows none. Before
  the face is shown the face hooks (`G[0x7d18e2]`, 32 script ids) run in turn, but no script of the install or its
  appends sets one. Copy a face from a line of the character you want, in the decompiled scene (`OME-Tool
  oms-decompile --level idiomatic --script SC0700.BIN --profile <profile>`).
- `voice` is the voice clip, played on the first of the game's voice channels at the volume of the speaker's voice
  class. The template mutes it as the game does: while skipping, and for a voice class the player turned off.
- `sound` is a sound effect that starts before the voice: the maps' introductions chime `0x67`.

The scene library is 天秤のLa DEA。's, and the subs the two games share take that game's names. The scene header has
this game's own button bar at the right of the screen (the charm): nine slots for commands, which CHARMEDIT edits, a
pin and a hide button. Pages in the story mode (game mode 4) draw on a text layout of their own; pages that carry
furigana, span more than one `show_text` call or belong to the story mode's text batches stay core statements in a
decompiled scene, as do pages in form -1. The prelude lifts 13,898 of the scenes' 14,287 pages.

## Text and language packages

`omp text extract` writes a catalog for every script that draws text (209 files and about 18,500 entries for this
install). The game's text uses private-use characters (`U+E000` most, and `U+E001`, `U+E002` and `U+E003`), which it
draws with its own font, `AGE Extend`, which the catalog ships: the first append's `$1$SC0720` has a line that starts
`「`, `U+E001` and `U+E003`, `我、参上せり！」`. They do not show in most editors, so copy a `source` from the
extracted catalog instead of typing it; `omp text check` warns of an entry that matches nothing. A translation leaves
them out or keeps them as it likes. The names on the name plates are strings the boot tables store: an entry of
`_global.toml` translates one wherever it is drawn (`source = "アナスタシア"`, `text = "Anastasia"`).

A language package with the tutorial's first three lines and the name アナスタシア was checked and run in the port
(2026-11-28, `--mod …` and the options panel's language `en`): the tutorial's first three pages read in English, and
its name plate shows `Anastasia`. Nothing larger has been tried on this game.

## Data edits

A data file ([data files](../data-files.md)) changes the game's record tables with no Lua and no script. `sankai-base`
accepts the kind `sankai.tables`. It applies each file's boot tables at `sankai.data.layered`, after the base and the
three appends have written them and before INIT2's last work reads them. A world's part comes each time the game has
written the world's tables (`sankai.world.loaded`): for a new game, a move to another world and a load, and when the
sea map or a debug screen writes them again. A battle field's part comes each time FIELD, BRIEF or the sea map has
written the field's tables (`sankai.field.loaded`). This one renames a zone of world 1 and gives a battle field other
music; the comments give the game's own values:

```toml
# data/sea.toml; the manifest names it with [[data]] kind = "sankai.tables", file = "sea.toml"
[world.1.zone.75]
name = "[MOD] 水の谷３"                 # 水の谷３

[battle_field.79.setting.0]
bgm = 20                                # 0
```

A fragment can read and write the same tables (`use sankai.globals`). The tables a file edits, by what they hold (the
generated page lists them with their fields):

| Kind | Tables |
|---|---|
| Characters | `character`, `voice_setting`, `personality`, `profile`, `glossary` |
| Units | `class`, `skill`, `legion_set`, `formation` |
| Items and magic | `item`, `magic`, `ruse`, `device` |
| Ships and forces | `ship_type`, `faction`, `encounter`, `special_fleet`, `reinforcement` |
| The sea | `scenario`, `map_event`, `blockade`, `sea_obstacle`, `obstacle_marker`, `ruin`, `ruin_floor`; `world_map`, `zone` and `sea_area` through the scope `world` (below) |
| Battle | `routine`, `battle_animation`, `battle_result`, `object_kind`, `duel`; `field_setting`, `field_wall`, `field_exit_area`, `field_object` and `field_cell` through the scope `battle_field` (below) |
| Registries and screens | `scene`, `cg_gallery_entry`, `replay`, `music`, `option_item`, `option_control`, `option_page`, `tutorial`, `tip` |

```text
use sankai.globals

item[101].name = "[MOD] 水神の鉾"
```

- **Tables and fields** are those of [the global reference](../../global-reference-sankai.md), "Tables", by the names
  in its `field` column. Every table's layout, and what each of its fields holds, is in
  [珊海王の円環's data tables](../../sankai-data-tables.md). A field of several cells without names takes its columns by
  number.
- **Ids.** Items are one id space, 1 to 1999: the items below 1000 are stocked by a force, and the materials (kind 5,
  1001 and up) add their resource yields to the force's resources when given. A class is 10 × character + k, and a
  ruin floor 100 × the ruin's row + floor.
- **A world's tables** are named through the world: `world.1.zone.75.name` is the name of zone 75 of world 1
  (`world.1.world_map.0` is world 1's settings, a table of one record, so its id is 0; worlds 1 to 29). The game holds
  the tables of the world in play only, so a world's part is written while that world is the one built.
- **A battle field's tables** are named through the field: `battle_field.79.setting.0.bgm` is the music of field 79
  (fields 0 to 373). `wall`, `exit_area` and `object` are the field's walls, exit areas and objects, and `cell` its
  grid, a cell being 20 × row + column. A field's music of 0 lets FIELD choose 17 or 18; a duel and a battle against a
  special fleet play their own music instead (`duel.bgm`, `special_fleet`'s music), whatever the field's.
- **Saved fields are refused:** `scene.played`, `scene.seen`, `tutorial.shown`, `sea_area.blockade_open`,
  `sea_area.obstacle_kind`, `sea_obstacle.active`, `.count`, `.start_turn` and `.end_turn`, `ruin.state` and `.zone`,
  `reinforcement.active`, `.count`, `.start_turn` and `.last_turn`, and `duel.state`. They lie below the saved prefix,
  so a load would bring the saved value back over the edit. The game keeps the rest of what a save holds in cells of
  its own, which a data file does not reach either: a force's stocks and resources (`force_item_stocks`,
  `force_resources`) and its legions' levels and experience (`legion_unit_levels`, `legion_unit_experience`). Change
  them from Lua.
- **Tables a file does not edit:** the ones the game fills for one battle, one force, one dock or one shop when it
  needs them: BTANINIT's effects, SETUN's battle units, FRINIT's force growth, DCINIT's dock investments, SHINIT's
  offers and DDINIT's deeds. The kind has no event at those loaders; a fragment or a Lua hook at the loader's script
  reaches them.
- **The shape.** `sankai-base` ships the kind's shape, `shapes/tables.schema.json` ([data files](../data-files.md),
  "Shapes"), so the link, `omp check` and `omp build` refuse a table, field or column the reference does not name, a
  saved field, an id or a column out of range and a value of the wrong kind, with the file's line. `omp lua-stubs
  --game sankai` writes a copy and prints the `#:schema` line for an editor.
- **Saves.** Past those fields, no table is in a save: boot rebuilds every boot table at each start and each load, and
  a load rebuilds the world in play, so a changed value is there on an old save too, where the game reads it from the
  table. What the game copies out of a table into saved state, so that a change does not reach it, is listed in
  [the data tables](../../sankai-data-tables.md) under each part's "What is saved": among it a faction's starting
  rank, resources, items and legions when a new world sets its force up, and a legion's classes and levels when SETLEG
  builds it.
- A fragment's write to a table is not saved, and it lasts until the game builds the tables again, at its next start
  at the latest. A data file's edit is made again at each boot, each world built and each field written, while its mod
  is enabled.
- **Run in the game:** [example.sankai-sea-edits](../../../oms/examples/mods/example.sankai-sea-edits/), both its
  parts, in the port (the [sankai-debug-battle](../../../tools/drive/scenarios/port/sankai-debug-battle.steps)
  scenario): the zone's name in world 1's tables after a new world and again after a load, and field 79's music in
  the battle. No edit was run on native AGE (data files are port-only).

## Patch points and events

The named points ([the patch point reference](../../patch-point-reference-sankai.md) gives each one's description and
fingerprint) sit after the loaders the appends' layers run as well, so a fragment or a Lua hook there sees every
layer's work:

| Point | Script | Where |
|---|---|---|
| `sankai.boot.data_layered` | `INIT2.BIN` | after the base tables and the appends' (op `0x143` runs `$1$AUTORUN` to `$3$AUTORUN`) |
| `sankai.boot.data_ready` | `INIT2.BIN` | INIT2's exit, after its own work on the tables |
| `sankai.world.after_loaders_new` | `SETWORLD.BIN` | after the world chains, for a new world |
| `sankai.world.after_loaders_restore` | `SETWORLD.BIN` | after the world chains, while a load restores the world in play |
| `sankai.world.after_loaders_prompt` | `MAP.BIN` | after the sea map's second walk of the WRINIT chain, which writes the world in play's settings back once 「…に移動しますか？」 has named another world |
| `sankai.world.after_loaders_debug_map` | `DEBUGMAP.BIN` | after the debug world map's walk of the WRINIT chain |
| `sankai.world.after_loaders_debug_field` | `DEBUGFIELD.BIN` | after the debug battle's walk of the ZOINIT and MOINIT chains |
| `sankai.field.after_loaders_battle` | `FIELD.BIN` | after the FIINIT and FMINIT chains, as FIELD opens a battle |
| `sankai.field.after_loaders_briefing` | `BRIEF.BIN` | after the same chains, for the briefing's preview |
| `sankai.field.after_loaders_map` | `MAP.BIN` | after the same chains, for the sea map |
| `sankai.battle.aftermath` | `AFTERMATH.BIN` | AFTERMATH's start, on a finished battle's results |
| `sankai.experience.before_add` | `AFTERMATH.BIN` | before AFTERMATH adds a unit's experience from the battle |

`sankai-base` declares six game events ([the Lua guide](../lua.md), "Game events"):

| Event | Fields |
|---|---|
| `sankai.data.layered`, `sankai.data.ready` | none |
| `sankai.world.loaded` | `world` (`current_world`) |
| `sankai.field.loaded` | `field` (`field_id`) |
| `sankai.battle.close` | `winner` (`battle_winner`: 0 the first side won, 1 the second, 2 neither), `mode` (`battle_mode`), `field` (`field_id`), `first_force` and `second_force` (`battle_forces`) |
| `sankai.experience.award` | `amount` (read and write: the experience the unit gets from the battle, at most 500), `legion`, `slot`, `class`, `level` and `experience` (before the award) |

- A fresh boot has no world yet, so it does not raise `sankai.world.loaded`; a load raises it between the two boot
  events, as SETWORLD rebuilds the saved world (`maid.session.restoring` is true).
- `sankai.experience.award` comes once for each unit of the first side's legions that the battle counts: each 100 of
  experience then makes a level, up to the class's highest. A handler that changes `amount` changes what is added.

Its helper changes the game through its own script, as the game's own gifts do, and puts back the cells it used:

- `give_item(item, count, force)` (item 1 to 1999; count 1 to 999, 1 by default; force 1 to 99, the player's force by
  default) runs `ADDITEM`. It adds the count to the force's stock of the item, kept within 0 and 999, or for a
  material adds the count times the item's resource yields to the force's resources. The rings 1 to 6 and item 25 are
  unique: giving one takes it from the force that held it. It marks the item seen in the item book (in the save and in
  the shared profile), and returns the force's new stock of the item (0 for a material).

Every event has been raised in a run of the port: the boot events, the world event on a load, the helper and the data
file's world part by `ModLuaLinkTests`, and every event, the helper and both of the data file's parts by the
[sankai-debug-battle](../../../tools/drive/scenarios/port/sankai-debug-battle.steps) scenario: the debug menu's
戦闘１ (below) builds world 1 and plays a battle on field 79, which the first side wins, with six awards of
experience and one 水神の鉾 given at `sankai.battle.close`; its 全体マップ opens world 1's sea map, and a save there
and its load rebuild the world. A lost battle has not been played to its end.

## The debug menu

The title builds the developers' デバッグメニュー right after its Quit calls QUIT, which ends the game
(`TITLE@0x56a`), so no retail run reaches it.
[example.sankai-debug-menu](../../../oms/examples/mods/example.sankai-debug-menu/) deletes that call, so Quit opens
the menu. Every entry but キャンセル runs INITGAME first, which builds a new game and world 1 (SETWORLD mode 0), then
sets the mode (`system_mode`) and leaves the title through its common exit, as Game Start does. It targets `native`:
`omp export` gives a `TITLE.BIN` that opens the same menu on native AGE.

| Entry | Point | What it runs |
|---|---|---|
| 通常ＡＤＶ | | a scene picker (`SC????.BIN`), AGERC's dialog on native AGE |
| ＡＤＶデバッグ１（ＰＧ用）, ＡＤＶデバッグ２（スクリプタ用） | | the scenes `DEBUGADV` and `DEBUGADV2`, in the ADV mode |
| 戦闘１（ＰＧ用） | 640 405 | `DEBUGFIELD`: a page that picks the first side (歩兵 at 640 545), then the battle's mode (通常 at 640 475), then a battle on field 79 (深海魚の中) that plays by itself |
| 戦闘２（スクリプタ用） | | `DEBUGFIELD2`, which sets a battle of force 1 against force 5 on field 56 |
| 全体マップ | 640 545 | `DEBUGMAP`: a page that picks the world (World1 at 640 265), then an option (なし at 640 475), then the world's sea map |
| 店 | | a shop, DEAL (mode 5, with `shop_in_play` 1) |
| キャンセル | | back to the title |

- Run in the port: 戦闘１ and 全体マップ, in the
  [sankai-debug-battle](../../../tools/drive/scenarios/port/sankai-debug-battle.steps) scenario. The other entries
  have not been run, and no entry has been run on native AGE.
- The scene picker needs AGERC's dialog, which the port does not have: there op `0x140` picks nothing.

## Catalogs, scenes and saves

- **Selectors.** The install ships three append catalogs (`APPEND01.AAI` to `APPEND03.AAI`, selectors 1 to 3), so a
  first mod's catalog normally gets selector 4.
- **Untested.** No 珊海王の円環 mod that adds a scene or a script has been tested, on either target. Start from one of
  the game's own append scenes, and test saving on native AGE as well as in the port.

## Examples

| Path | What it shows |
|---|---|
| [example.sankai-tutorial-line](../../../oms/examples/mods/example.sankai-tutorial-line/) | a line inserted before the tutorial's first page |
| [example.sankai-debug-menu](../../../oms/examples/mods/example.sankai-debug-menu/) | a script mod that opens the title's debug menu from Quit |
| [example.sankai-sea-edits](../../../oms/examples/mods/example.sankai-sea-edits/) | a data file with a world's part (a zone's name) and a battle field's part (its music) |
| [example.sankai-event-log](../../../oms/examples/mods/example.sankai-event-log/) | a Lua mod that logs every event of `sankai-base` and gives an item through its helper |
