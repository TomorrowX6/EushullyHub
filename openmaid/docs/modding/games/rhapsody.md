# Modding Kami no Rhapsody

神のラプソディ-specific facts for the generic guides. The identity block (game id, engine ABI, modules, tables, patch
points) is generated on [the games page](README.md#kami-no-rhapsody).

Script mods, text packages, data files and Lua mods work for this game (modding level M3), through its base mod,
`rhapsody-base`: it names the game's cells, declares its events, gives a helper and accepts the data kind
`rhapsody.tables`. The generated page says which level the game is at.

## Install and options

The install this guide was written against mounts two append catalogs, `APPEND01.AAI` (selector 1) and
`APPEND02.AAI` (selector 2, 「BugBug250号記念」), and its title screen shows `Version 1.01.0011` and the two appends'
lines, AP01's and AP02's; its scripts are 378 base and 101 append records (53 of the first append, 48 of the second).
Its folder also holds 60 loose scripts and five loose sounds beside the catalogs, from the game's update and its first
append. AGE opens a
loose file named for a record before it reads the record from the archive, and so does the port, so a loose script is
the one that runs and the one a fragment's fingerprint names. A profile made on it in the launcher needs nothing
else, so the guides' commands take `--profile <profile>` alone. Without a profile, they take the game's options:

| Install | Options |
|---|---|
| 神のラプソディ | `--game rhapsody --game-root DIR` |

- **From source:** the conventional install is `games/rhapsody/` beside the repository, so `--game-root
  ../games/rhapsody` from `age-reimpl/`. The port is `.\run-godot.cmd -Game rhapsody`, with `-Mod PATH` for a mod.
  The driver is `py -3.11 -X utf8 tools/drive.py --game rhapsody port start --mod PATH`. Its points for the game
  include `title.start` (Game Start on the title screen), `start.begin` (ゲーム開始 on the 初期設定 page that Game
  Start opens), `adv.next`, and `menu.save` and `menu.load`, the データセーブ and データロード buttons of the ring a
  page's right click opens (the driver's [神のラプソディ points](../../../tools/drive/rhapsody.toml)).
- A new game passes the 初期設定 page (difficulty and play style), then the opening scene starts on its narration.
- Native AGE shows Japanese dialogs, so `dialogs` and `answer` use Japanese labels. コメント編集 on a saved slot opens
  the game's own comment dialog on native AGE and the port's on the port; both keep a comment to 310 pixels at 14 for
  a full-width character and 7 for a half-width one, narrower than La DEA's.
- The menu bar, the fullscreen strip, the 終了 dialog and 設定 are the port's own.
- `use rhapsody.globals` names the cells by [the global reference](../../global-reference-rhapsody.md); a cell it does
  not name is written by its address (`G[0x45fe]`), as the decompiled scripts print it.

## First mod values

The values for [your first mod](../first-mod.md), on the opening scene:

| Step | Value |
|---|---|
| Page | The opening scene's first page (`悠久に近しき刻の彼方`). |
| Site | `0xe16` |
| Fingerprint | `sha256:572f1d8b48acf54aa513bdcbdcf5f91da18374dd9e0bdcd89d0ae1220ac4dd2b` |

A page of this game starts at the instruction that turns the tick presentation off, before it resets the text
layouts and sets `G[0x45fe]` (the page has text). That instruction is the site to insert a page before:

```text
oms 1
patch "SC0000.BIN" fingerprint "sha256:572f1d8b48acf54aa513bdcbdcf5f91da18374dd9e0bdcd89d0ae1220ac4dd2b"
use rhapsody.adv

before site 0xe16 {
    "[MOD] Hello from my first mod."
}
```

The finished mod is [example.rhapsody-prologue-line](../../../oms/examples/mods/example.rhapsody-prologue-line/). Its
line is the first page on both targets (native AGE on the exported `SC0000.BIN`, and the port with `--mod`), at
`SC0000@0xe57`; the game's own first page follows it, at `SC0000@0xfe2`. The two targets' shots of both pages are the
same pixels but the wait indicator's, which turns (the driver's
[prologue line](../../../tools/drive/scenarios/rhapsody-prologue-line.steps) scenario, 2026-11-28).

## Dialogue lines

The prelude's template is `line(text, speaker = none, face = none, voice = none, form = 0x0)`:

```text
"ラウルバーシュ大陸、クヴァルナ大平原" (voice: 0x81)
エルバラード "「ごめん、寝てた。すぐに開けるよ」" (face: 0xa8)
ラヴィリエ "「えっ！？　ちょっと、何やってるのよ！」" (voice: 0xae, form: 0x1)
ラヴィリエ "「貴方ねぇ自分がどんな格好をしているのかよく見てみなさいよ？　そんな格好で外に出るつもり？」" (voice: 0xb5)
```

- A **speaker** is a name of the prelude's `speaker` enum, the index into the names CNINIT writes: a row of four name
  forms for each character. The enum names the 45 speakers the scenes set; a name that is not an identifier carries
  its id, with the name in a comment: `speaker_0xf` (グ・ランディオ) and `speaker_0x2e` (ゲネラル＝パウゼ). The table's
  ids 4 to 7 are all ニック, and the scenes set only 5, the enum's `ニック`. カーリアン (`0x3d`) is the first append's. A
  line without a speaker is narration.
- `form` picks the name form the name plate shows, 0 (the default) to 3: ラヴィリエ's form 1 is `赤い髪の女性`, her
  name before the scene introduces her, and ミストリア's forms 1 and 2 are `ゲネラル＝パウゼ` and `白い髪の女性`. Any
  other value shows `？？？？`; the scenes' 170 pages in form -1 stay core statements.
- `face` is the face picture the message window shows, a picture's resource id; a line without one shows none. In the
  scenes almost only エルバラード's lines carry one. Before the face is shown the face hooks (`cainit_chain_script_ids`)
  run in turn, and the first append's CAINIT swaps some faces for its own pictures while エルバラード wears his 裸鎧
  form; the second append's changes none.
  Copy a face from a line of the character you want, in the decompiled scene (`OME-Tool oms-decompile --level
  idiomatic --script SC0000.BIN --profile <profile>`).
- `voice` is the voice clip, played on the first of the game's three voice channels. The template mutes it as the
  game does: while skipping, and for a character whose voice the player turned off (`voice_mute_switches`).
  Narration can carry one too: the opening's narration is voiced.

The scene library is 天秤のLa DEA。's, and the subs the two games share take that game's names. The scene header
lays its buttons out anew, and adds a voice replay button (`voice_replay_button_click`, which runs REPLAYVOICE) and a
menu button (`menu_button_click`, which runs MENU); `shake_vertical_20_steps`, which shakes the screen under the
message window, is this game's own. Pages that carry furigana, span more than one `show_text` call or use name form
-1 stay core statements in a decompiled scene, as in the other games. The prelude lifts 19,083 of the scenes' 20,892
pages; this game's scenes have more furigana than La DEA's.

## Text and language packages

`omp text extract` writes a catalog for every script that draws text (172 files and about 27,000 entries for this
install). The game's text uses private-use characters (`U+E000`, `U+E001`, `U+E003` and `U+E010`), which it draws
with its own font, `AGE Extend`: the opening's first page's source is `悠久に近しき刻の彼方`, `U+E001` and `U+E003`, and
its page joins the two into one long dash. They do not show in most editors, so copy a `source` from the extracted catalog
instead of typing it; `omp text check` warns of an entry that matches nothing. A translation leaves them out or keeps
them as it likes. The names on the name plates are strings the boot tables store: an entry of `_global.toml`
translates one wherever it is drawn (`source = "エルバラード"`, `text = "Elbarado"`).

A language package with the opening scene's first three lines and the name エルバラード was checked and run in the
port (2026-11-28, `--mod …` and the options panel's language `en`): the scene's first three pages read in English,
and エルバラード's first line, the scene's 32nd page, shows `Elbarado` on its name plate. Nothing larger has been tried
on this game.

## Data edits

A data file ([data files](../data-files.md)) changes the game's record tables with no Lua and no script.
`rhapsody-base` accepts the kind `rhapsody.tables`. It applies each file's boot tables at `rhapsody.data.layered`,
after the base and both appends have written them and before INIT2's own work reads them. A stage's part comes each time
the game has written the stage's map and deployment (`rhapsody.stage.loaded`): when FIELD opens the battle, when BRIEF
shows its briefing, and on a load in a scene that plays over the stage. This one renames the name plate ラヴィリエ
shows before the opening scene names her, her name form 1; the comment gives the game's own value:

```toml
# data/names.toml; the manifest names it with [[data]] kind = "rhapsody.tables", file = "names.toml"
[character.2.name_forms]
1 = "[MOD] 赤髪の剣士"                  # 赤い髪の女性
```

In the port the plate shows the whole name, which is four half-width characters longer than the game's own form.

A fragment can read and write the same tables (`use rhapsody.globals`). The tables a file edits, by what they hold
(the generated page lists them with their fields):

| Kind | Tables |
|---|---|
| Characters | `character`, `voice_setting`, `profile`, `fate`, `glossary` |
| Skills and boards | `skill`, `character_board`, `board` |
| Battle | `routine`, `battle_animation`; `battle_map_cell` and `deployment_slot` through the scope `battle` (below) |
| The world | `world_place`, `town_site`, `quest`, `stage`, `land`, `object_kind` |
| Registries and screens | `scene`, `cg_gallery_entry`, `replay`, `music`, `extra`, `room_guide`, `battle_info`, `tutorial` |

```text
use rhapsody.globals

skill[901].name = "[MOD] 薙ぎ払い"
```

- **Tables and fields** are those of [the global reference](../../global-reference-rhapsody.md), "Tables", by the
  names in its `field` column. Every table's layout, and what each of its fields holds, is in
  [神のラプソディ's data tables](../../rhapsody-data-tables.md). A field of several cells without names takes its
  columns by number: `character.2.name_forms.1` is name form 1.
- **Skills are one id space**, 11 to 3902: weapons from 11, special attacks from 511, magic from 1011, shields from
  1501, triggered skills from 1601, supports from 1911, passives from 2001, field actions from 2501, healing items from
  2701 and the enemies' skills from 3001. The party holds skills as stocks (`skill_stocks`), and a skill with
  `skill.unique` set is held once. A skill whose `skill.character` names a character with a link
  (`character.link_kind`) has that character join when it is given: the summons and 竜化.
- **No field is saved.** Every table lies above the saved prefix. The game keeps what a save holds in cells of its
  own, which a data file does not reach: a skill's stock and obtained flag (`skill_stocks`, `skill_obtained_flags`), a
  character's level and flags (`character_levels`, `character_flags`), a stage's clear (`stage_cleared`), a quest's
  state and progress (`quest_states`, `quest_progress`) and the scenes played (`scene_played_flags`). Change them from
  Lua.
- **Tables a file does not edit:** the ones the game fills for one unit, one board, one shop or one animation when it
  needs it: SETUN's battle units (`battle_unit`), ERINIT's board cells, GRINIT's growth rows, SHINIT's offers and
  BTANINIT's effects. The kind has no event at those loaders; a fragment or a Lua hook at the loader's script reaches
  them.
- **The shape.** `rhapsody-base` ships the kind's shape, `shapes/tables.schema.json` ([data files](../data-files.md),
  "Shapes"), so the link, `omp check` and `omp build` refuse a table, field or column the reference does not name, a
  saved field, an id or a column out of range and a value of the wrong kind, with the file's line. `omp lua-stubs
  --game rhapsody` writes a copy and prints the `#:schema` line for an editor.
- **A stage's map and deployment** are named through the stage: `battle.11.cell.45.land` is the land of the cell at row
  2, column 1 of stage 11's map (a cell is 22 × row + column, rows and columns from 1 to the map's size), and
  `battle.11.deployment.1.character` the character of its deployment's first slot (stages 11 to 512; slots 1 to 49).
  MPINIT writes every cell of the map's rectangle and USINIT its deployment, for the map and deployment set STINIT gives
  the stage, and the part is applied after each walk. A battle copies the map's size and layers into saved cells and
  places its units when it starts, so a battle a save has already started keeps them; a new battle on the stage has the
  part.
- **Saves.** No boot table is in a save: boot rebuilds every one at each start and each load, so a changed value is
  there on an old save too, where the game reads it from the table. What the game copies out of a table into saved
  state, so that a change does not reach it, is listed in [the data tables](../../rhapsody-data-tables.md) under each
  part's "What is saved": among it a character's base level and innate skills at the first join, and the element,
  aptitudes, stats, skills and pictures SETUN copies into the unit roster each time it builds a unit.
- A fragment's write to a table is not saved, and it lasts until the game builds the tables again, at its next start
  at the latest. A data file's edit is made again at each boot and each load, while its mod is enabled.
- **Run in the game:** the example's boot edit (the
  [rhapsody-speaker-name](../../../tools/drive/scenarios/port/rhapsody-speaker-name.steps) scenario) and a stage's
  part (`example.rhapsody-battlefield-land`, in the
  [rhapsody-debug-stage](../../../tools/drive/scenarios/port/rhapsody-debug-stage.steps) scenario, at the briefing
  and in the battle), in the port. No edit was run on native AGE (data files are port-only).

## Patch points and events

The named points ([the patch point reference](../../patch-point-reference-rhapsody.md) gives each one's description
and fingerprint) sit after the loaders the appends' layers run as well, so a fragment or a Lua hook there sees every
layer's work:

| Point | Script | Where |
|---|---|---|
| `rhapsody.boot.data_layered` | `INIT2.BIN` | after the base tables and the appends' (op `0x143` runs `$1$AUTORUN`, then `$2$AUTORUN`) |
| `rhapsody.boot.data_ready` | `INIT2.BIN` | INIT2's exit, after its own work on the tables |
| `rhapsody.stage.after_map_loaders_field` | `FIELD.BIN` | after the MPINIT and USINIT chains, as FIELD opens a stage outside a scene over the map |
| `rhapsody.stage.after_map_loaders_briefing` | `BRIEF.BIN` | after the same chains, for the briefing's preview |
| `rhapsody.stage.after_map_loaders_restore` | `INIT2.BIN` | after the same chains, on a load in a scene that plays over the stage |
| `rhapsody.stage.before_contracts` | `RESULT.BIN` | a finished stage's results, after a first victory marks it cleared and before CHECKCONTRACT |

The three map points sit on the `ret` after each script's walk of the chains, so a script that skips its walk skips
its point too: FIELD walks them only while no scene plays over the map (`scene_over_map`).

`rhapsody-base` declares four game events ([the Lua guide](../lua.md), "Game events"):

| Event | Fields |
|---|---|
| `rhapsody.data.layered`, `rhapsody.data.ready` | none |
| `rhapsody.stage.loaded` | `stage` (`current_stage`), `map` (`field_map`), `deployment` (`deployment_set`) |
| `rhapsody.stage.close` | `stage` (`current_stage`), `result` (`battle_result`: 1 won, 2 lost, 3 the player left by 戦場から撤退, which a cleared stage offers, and some stages before), `turn` (`battle_turn`) |

The game has no experience: a character's level comes from its boards, so there is no award event.

Its helper changes the game through its own script, as the game's own gifts do, and puts back the cells it used:

- `give_skill(skill, count)` (skill 1 to 3999; count 1 to 99, 1 by default) runs `ADDMEDAL`. It adds the count to the
  skill's stock, kept at 99, or at 1 for a unique skill. It marks the skill obtained and shown in the skill book (in
  the save and in the shared profile), and a skill that names a linked character has that character join the party,
  the first time at the higher of its base level and its linked character's level. It returns the skill's new stock.

Every event has been raised in a run of the port: the boot events, the helper and the data file's boot and stage
parts by `ModLuaLinkTests` (the stage part on a load in a scene over stage 11), and the boot events, the helper,
`rhapsody.stage.loaded` at a briefing and at its battle, and `rhapsody.stage.close` by the
[rhapsody-debug-stage](../../../tools/drive/scenarios/port/rhapsody-debug-stage.steps) scenario: the debug menu's
全体マップ (below) opens the world map, トール街道西部 (stage 41) its briefing, 戦闘開始 the battle, and 戦場から撤退
ends it on turn 1 with result 3. A won or a lost battle has not been played to its end.

## The debug menu

The title builds the developers' デバッグメニュー right after its Quit calls QUIT, which ends the game
(`TITLE@0x4c4`), so no retail run reaches it.
[example.rhapsody-debug-menu](../../../oms/examples/mods/example.rhapsody-debug-menu/) deletes that call, so Quit
opens the menu. Each entry that starts a mode sets it (`G[0x0]`) and leaves the title through its common exit, as Game
Start does, so the mode takes effect. It targets `native`: `omp export` gives a `TITLE.BIN` that opens the same menu on
native AGE.

| Entry | Point | What it runs |
|---|---|---|
| 通常ＡＤＶ, ＭＡＰ会話 | 640 197, 640 267 | a scene picker (`SC????.BIN`), AGERC's dialog on native AGE; ＭＡＰ会話 plays the scene over the map (`scene_over_map`) |
| ＡＤＶデバッグ１（ＰＧ用） | 640 337 | `DEBUGADV`, which only exits |
| ＡＤＶデバッグ２（スクリプタ用） | 640 407 | `DEBUGADV2`, which has no code |
| ＭＡＰデバッグ１ | 640 477 | `INITGAME`, then `DEBUGFIELD`: the characters joined (through UNITECH), and the field of stage 999, which STINIT does not have, so its map is 0 and the field empty |
| ＭＡＰデバッグ２ | 640 547 | `INITGAME`, then `DEBUGFIELD2`: the field of stage 998, empty as well |
| 全体マップ | 640 617 | `INITGAME`, then `DEBUGAM`: the characters joined, 100 board points of each kind for each (at most 999), three skills (`ADDMEDAL`, 2201 to 2203: ニック's summons), the world's places opened, and the world map (ALLMAP) |
| キャンセル | 640 687 | back to the title |

- Run on both targets: the menu and ＭＡＰデバッグ１. In the port, ＭＡＰデバッグ２ too (it raises
  `rhapsody.stage.loaded` with stage 998 and map 0), and the [rhapsody-debug-stage](../../../tools/drive/scenarios/port/rhapsody-debug-stage.steps)
  scenario plays a stage from 全体マップ with the event log and a stage's data part.
- The scene pickers need AGERC's dialog, which the port does not have: there op `0x140` picks nothing.

## Catalogs, scenes and saves

- **Selectors.** The install ships two append catalogs (`APPEND01.AAI` and `APPEND02.AAI`, selectors 1 and 2), so a
  first mod's catalog normally gets selector 3.
- **Untested.** No 神のラプソディ mod that adds a scene or a script has been tested, on either target. Start from one of
  the game's own append scenes, and test saving on native AGE as well as in the port.

## Examples

| Path | What it shows |
|---|---|
| [example.rhapsody-prologue-line](../../../oms/examples/mods/example.rhapsody-prologue-line/) | a line inserted before the opening scene's first page |
| [example.rhapsody-debug-menu](../../../oms/examples/mods/example.rhapsody-debug-menu/) | a script mod that opens the title's debug menu from Quit |
| [example.rhapsody-speaker-name](../../../oms/examples/mods/example.rhapsody-speaker-name/) | a data file that renames a name form |
| [example.rhapsody-battlefield-land](../../../oms/examples/mods/example.rhapsody-battlefield-land/) | a data file with a stage's part: a cell of stage 41's map |
| [example.rhapsody-event-log](../../../oms/examples/mods/example.rhapsody-event-log/) | a Lua mod that logs every event of `rhapsody-base` and gives a skill through its helper |
