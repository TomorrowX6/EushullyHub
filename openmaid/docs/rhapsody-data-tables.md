# 神のラプソディ data tables (`*INIT`)

Canonical home for how 神のラプソディ (rhapsody, SYS4446, AGE 4.46E) stores its static game data: which `*INIT`
scripts exist, how they are layered, where each table lives in the global bank, and what is known of its fields.
Names for the fields that are understood live in [the rhapsody globals registry](../vm-map/globals-rhapsody.toml)
(generated → [its global reference](global-reference-rhapsody.md)). Its engine, AGE 4.46E, comes after La DEA's
4.45D, and its boot has La DEA's shape (hook chains walked slot by slot), with two appends; the other games' tables
are in [La DEA's](ladea-data-tables.md), [魔導巧殻's](koukaku-data-tables.md), [Arterial's](arterial-data-tables.md),
[Verita's](verita-data-tables.md), [戦女神ZERO's](bg0-data-tables.md) and [Kamidori's](kamidori-data-tables.md). A
reading here rests on rhapsody's own data or consumers, never on a likeness alone.

The game is a strategy RPG on a hex map. Its screens are the world map (ALLMAP), the stage (FIELD), the town (TOWN)
and the town's facilities (DEAL); the scenes come between them.

## How the data gets into memory

Like the other games, rhapsody has no data files. Every table is a script of constant writes into the flat global
bank: `mov` for integers, `set-string` for text, `copy-inline-int-array` for a few bulk arrays. Runtime code reads
the bank with `lookup-array` (`base + id`) and `lookup-array-2d` (`base + row * stride + column`).

**One array per field.** A table is a set of parallel arrays. A record's field is the cell
`base + cells_per_id * id + column`: one cell per id for a scalar, several for a short list. Each array is allocated
for the table's *capacity* whether or not an id is used, and the arrays of a table lie back to back. Ids are sparse
and mostly start at 1.

**Boot order.** `INIT2.BIN` calls 27 initializers in this order (`INIT2@0x0`..`0x4e`): SCINIT, CNINIT, SKINIT,
CCINIT, BOINIT, RTINIT, AFINIT, AMINIT, ZOINIT, SIINIT, QUINIT, LAINIT, OBINIT, STINIT, CGINIT, SPINIT, MUINIT, CVINIT,
BIINIT, VIINIT, CIINIT, CFINIT, FTINIT, TUINIT, EUINIT, EXINIT, BTANINIT2. Op `0x143` then runs each mounted append
catalog's AUTORUN, in selector order (`INIT2@0x26d`): `$1$AUTORUN` and `$2$AUTORUN`, which call their own
`$1$<TABLE>.BIN` and `$2$<TABLE>.BIN` for all 27 tables, in the same order and at the same offsets (`@0x0`..`0x4e`).
The install has two appends, so a table's runtime image is the **base, then `$1$`, then `$2$`**, later writes winning.
Of the 54 fragments, 26 write nothing at boot: 10 of `$1$`'s (RTINIT, AFINIT, AMINIT, SIINIT, MUINIT, BIINIT, VIINIT,
TUINIT, EUINIT, EXINIT) and 16 of `$2$`'s (CCINIT, BOINIT, AFINIT, AMINIT, SIINIT, LAINIT, SPINIT, MUINIT, CVINIT,
BIINIT, VIINIT, CIINIT, CFINIT, FTINIT, TUINIT, EUINIT). The other 17 of `$1$` write 2,822 integer cells and 392
strings, the other 11 of `$2$` (SCINIT, CNINIT, SKINIT, RTINIT, ZOINIT, QUINIT, OBINIT, STINIT, CGINIT, EXINIT,
BTANINIT2) 672 and 94, and every one is a cell the layers before it left unwritten (the boot image, compared cell by
cell): the fragments add records, or fields to records the base made. No fragment is behind a test.

**On demand.** Ten scripts are not run by INIT2, so they are not in the boot image: SCJUMP and nine `*INIT` tables,
CSINIT, CAINIT, ERINIT, GRINIT, SHINIT, MPINIT, USINIT, AIINIT and BTANINIT. INIT2 puts each in slot 0 of a hook chain,
and each append its fragment in its own slot ("Hook chains" below); the screen that uses the table walks the chain.

## Which files are authored data

`games/rhapsody/` holds the archives `DATA1`–`7.ALF` and the two appends `APPEND01.ALF` (with its `APPEND01.AAI` index,
selector 1, 1173 entries) and `APPEND02.ALF` (`APPEND02.AAI`, selector 2, 307 entries: 48 scripts, 109 pictures, 145
voices and 5 sounds), the engine (`AGE.EXE`, `AGERC.DLL`), four uninstallers and a readme, and 66 loose game files in
its root: `SYS4INI.BIN`, 60 scripts (seven of them `$1$` records: `$1$CIINIT`, `$1$CNINIT`, `$1$READYWORLD`,
`$1$SC6000`, `$1$SCJUMP`, `$1$STINIT` and `$1$USINIT`) and 5 sounds (`$1$BTSE367`, `BTSE366`, `C1401`, `C9001`,
`C9002`). Native AGE reads a loose file before the archive, and the data tooling reads the install the same way
(`tools/paths.py`'s `scripts()`), so every count below includes them. Twelve tables have a loose copy, AIINIT, CIINIT,
CNINIT, MPINIT, OBINIT, QUINIT, RTINIT, SCINIT, SHINIT, SKINIT, STINIT and USINIT, and four fragments, `$1$CIINIT`,
`$1$CNINIT`, `$1$STINIT` and `$1$USINIT`; so do the drivers INIT2, SCJUMP and `$1$SCJUMP`. The script catalog is
`S4IC446`, with 479 scripts (378 base, 101 append: 53 `$1$` and 48 `$2$`). No loose file is a `$2$` record. The
install's version is not established here (TITLE reads it with `get-game-version`, `TITLE@0x835`), nor where the loose
files come from.

## Tooling

All commands run from `age-reimpl/` with `py -3.11 -X utf8` and `--game rhapsody`
([the tools reference](tools-reference.md)):

1. Extract the archives once with the local `bin/BinExtractALF.exe` into `../extracted-rhapsody/`: `DATA1/` to `DATA7/`,
   and each append's records flat in `APPEND01/` and `APPEND02/`.
2. `parse_sys4ini.py` → the asset index and call-script names.
3. `extract_phase2.py` → `build/games/rhapsody/disasm/*.asm` and the text corpora.
4. `init_image.py` → `build/games/rhapsody/init-image.json`, the **executed** boot image: the port's VM runs the boot
   order above and records what each of the 81 scripts wrote (27 tables and 27 fragments of each append).
5. `init_layout.py` → each table's layout, inferred from the write order and the image, with 神のラプソディ's
   leaders (`RHAPSODY` in the tool). `init_layout.py <TABLE>` prints a table's arrays column by column, `--markdown`
   the layout tables below, and `--write` saves them as `build/games/rhapsody/data/<TABLE>.layout.json`.
6. `global_map.py` → `build/games/rhapsody/global-var-map.{json,md}`, the access shape of every global, and
   `story_flags.py` → `build/games/rhapsody/story-flags-candidates.json`, the globals the scripts branch on.

`init_layout.py` is given the array each record writes first (the *leader*) and the table's capacity, takes a
record's id from the leader cell, and finds every other field as the `(stride, base)` on which the most records
agree. Where that cannot work, the leader declares the array (`arrays=` in the tool), and a declared array keeps its
base: BOINIT writes id 0's caps before board 1's leader, so they count for board 1, and their keys, one stride below
the declared array, once pulled its base two cells low ("BOINIT" below). Tables with no single leader, AFINIT and
AMINIT, are shown by the arrays the scripts index (`lookup-array` operands), which is a weaker view: an array no
script indexes with a variable is not seen, its cells are counted in the array before it, and the base shown is the
indexed array's, not always the field's. The tool does not lay out the on-demand tables, which are not in the boot
image; their sections are read from their listings.

**The grid, and `†`.** A table's arrays lie back to back, each a whole number of capacities long, so their bases
agree modulo the capacity. The tool marks an array whose base does not: `†` in the layouts below. Such an array
either has another table's cells between it and the rest, or is not indexed by the record's id at all, and then
the base and the ids in its row are wrong. Each `†` row says which.

**The saved prefix.** A save keeps the integer globals below `0xb3e48` (736,840) and the string globals below `0x35a`
(858), and the first float global alone, the profile's `persistence.bankDimensions` ([the format notes](sys4-format-notes.md));
the banks hold 3,653,545 integers, 30 floats and 122,312 strings. Every boot table's arrays lie above the prefix (the
lowest cell a boot table writes is `G[0xb9066]`, the lowest string `GS[0x515]`), so a save carries none of them, and
INIT2 writes them on every boot and every load ("The boot order" below): a change to a table reaches a saved game
too. A table's section says where the game copies a field into a cell below the prefix, which a save then keeps.

## Table inventory

"boot" means INIT2 runs the table and then `$1$AUTORUN` and `$2$AUTORUN` run its layers ("Boot" below; 26 of the 54
layers are empty). "On demand" tables sit in slot 0 of a hook chain and their layers in slots 1 and 2; the scripts that
walk the chain are in brackets.

| table | holds | runs |
|---|---|---|
| SCINIT | scenes, by scene number 0 to 6107 (605, 43 from `$1$SCINIT`, 8 from `$2$SCINIT`): the script each plays, the SCJUMP context that offers it, whether it plays over the map, up to three featured characters, its title | boot |
| CGINIT | the CG gallery, entries 1 to 1224 (34 from `$1$CGINIT`, 19 from `$2$CGINIT`): the CG, its thumbnail and save picture, the tab, page and place, the view offset of a large CG, a second picture that unlocks it | boot |
| SPINIT | scene replays, 6 × page + slot (45; pages 0 to 6, 10 and 30): the replay script or movie, and which of the two it is | boot |
| MUINIT | the music room, tracks 1 to 37: the resource that unlocks a track, its BGM number, its title | boot |
| EXINIT | the extras, two (id 1, and id 2 from `$2$EXINIT`): script and thumbnail, and an unread cell | boot |
| EUINIT | the extras room's guides, 1 to 3: character, chance, and for each of six pages a picture, a voice and three lines | boot |
| BIINIT | the information screen's battle topics, 1 to 34: sort key, name, page picture | boot |
| TUINIT | tutorials, 1 to 27: kind (the option bit that turns it off), full-screen picture, and up to three animated parts (picture, frame size, sheet columns, frames, loop time, position) | boot |
| CNINIT | characters keyed by character id, 1 to 3352 (story and named people 1..108, monsters from 200 in families of a hundred): base character, unit-book flag, sort key, sex, faith, race, element, link kind and linked character, owner, large-unit flag, base level, six terrain aptitudes, ten stats, slot kind counts, nine innate skills, routine, hex points, defeat medal, four kill rewards, field and other pictures, battle voices by situation, name forms, names, full names, description. 352 records, 22 from `$1$CNINIT`, 4 from `$2$CNINIT` | boot |
| CVINIT | voice settings 0..43: the default name colour, the 設定 voice page's order, labels (name, epithet before heard, voice actor), sample voice and pictures, the setting's character; and each character's voice setting. 44 records, 1 from `$1$CVINIT` | boot |
| VIINIT | the glossary's entries 1..205: order, title with its 【用語】/【神名】/【種族】/【地名】/【情報】 category, ten lines, three scene-seen conditions per line. 76 records; `$1$VIINIT` is empty | boot |
| CIINIT | the 人物 book's profiles, keyed by character id 1..61: order, name, eight lines (race, faith, an empty line, five of description), three scene-seen conditions per line, a character per line whose heard flag opens the profile. 45 records, 1 from `$1$CIINIT` | boot |
| CFINIT | the characters' forms in the 人物 book, 20 columns a character id (1..13 used): name, three scene-seen conditions, costume number, picture, up to 25 gallery pictures, backdrop. 50 characters, 137 forms, 3 from `$1$CFINIT` | boot |
| FTINIT | fates (運命), 1 to 542: order, text, chapter, three required and three forbidding story flags, and four condition arrays for the state's bits 1 and 2 that no record writes. 97 records, 9 from `$1$FTINIT` | boot |
| SKINIT | skills keyed by skill id, 11 to 3902, one id space for weapons, special attacks, magic, shields, triggered skills, supports, passives, field actions, healing items, enemy skills and two system commands: name, two description lines, book flag and number, enemy flag, kind, subkind, action, form, exclusive character, unique flag, rarity, named character, race, required terrain element, equip cost, uses a battle, divine power cost, ranges and height reach, moving melee, knockback, area kind and mode, element, ZOC pattern, terrain adaptations, ten stat modifiers, shield sides and reduction, heal amount, HP and evasion regeneration, voice kind, battle animation, icon, weapon model and texture, cut-in pictures, place and voice, a form's four picture sets. 857 records, 38 from `$1$SKINIT`, 10 from `$2$SKINIT` | boot |
| CCINIT | a character's boards, 30 × character + board: the character and board ERINIT loads, the HP a completed row or column adds, the skills the two diagonals give. 324 records for 27 characters, 38 from `$1$CCINIT` (board 12, and character 61) | boot |
| BOINIT | boards 1..12: the picture, the three locks' QUINIT quests, the training caps a completed board adds; id 0 the starting caps. 12 records, board 12 from `$1$BOINIT` | boot |
| AFINIT | the battle's lists: element names and the attack-by-defence affinity matrix, god names, race names, the ZOC patterns' texts and pictures | boot |
| AMINIT | the world map: an 18 × 32 grid of ZOINIT zone ids | boot |
| ZOINIT | world places, ids 1..731: zones (kind 1: 1..31, 40..42, 51) and their hexes (kind 2: 121..731); name, pictures, opening flags | boot |
| SIINIT | the town's sites, ids 1..12, 21, 22: picture, position, name | boot |
| QUINIT | quests, ids 1..642 (310): hex, stage, opening flags, kind, target, count, achieve flags, reward skill, title | boot |
| LAINIT | lands, ids 0..91 (23): minimap colour, class, effect, name | boot |
| OBINIT | object kinds, ids 1..917 (259): picture sheet, sounds, frames, class, passable, blocks attacks, skill, info panel | boot |
| STINIT | stages, ids 11..512 (123): zone, map, characters, music, start cell, facing, prerequisites and flags, level, conditions, turn limit, overlays, weather, first-clear bonuses | boot |
| RTINIT | the computer's battle routines: 75 routines of up to 50 steps, a rule script and its arguments a step | boot |
| BTANINIT2 | battle animations: nine effect slots an animation, each with its start time, the length and the attacker's two frame times | boot |
| BTANINIT | the effects an animation's slots play: picture, frame sheet, offsets, scale, mirroring and sound, one effect at a time | on demand: `btaninit_chain_script_ids` (FIELD) |
| AIINIT | a stage's briefing: its condition lines, the advisor's picture and advice | on demand: `aiinit_chain_script_ids` (BRIEF, FIELD) |
| CSINIT | no table: a substitution of a scene's character picture by the character's costume. The base lists 1,278 CS, CSS and CSB pictures of 41 characters and writes nothing; `$1$CSINIT` swaps 457 of them for its own pictures while `character_form_skills` holds a 裸鎧 form; `$2$CSINIT` is empty | on demand: `csinit_chain_script_ids` (159 scripts: the scenes, the replays, EX0001 and `$2$EX0002`; layers 2 to 10 only) |
| CAINIT | no table: the same substitution for the speaker's face beside the text. The base lists 150 CA pictures of 18 characters; `$1$CAINIT` swaps 97, and `$2$CAINIT` is empty | on demand: `cainit_chain_script_ids` (171 scripts, the scenes, EX0001 and `$2$EX0002` among them) |
| ERINIT | a board's 5 × 5 grid, keyed by cell: cell kind (attack, magic, hit, evasion) and lock. 324 boards, 38 from `$1$ERINIT` (board 12 and character 61's boards); `$2$ERINIT` is empty | on demand: `erinit_chain_script_ids` (SETUN, UNITECH, ENROLL) |
| GRINIT | growth rows keyed by level for eight characters that level with their owner (ニック 5 to 7, 81 to 85): terrain aptitude and stat gains, skills taught. `$1$GRINIT` and `$2$GRINIT` empty | on demand: `grinit_chain_script_ids` (SETUN) |
| SHINIT | the shop's offers keyed by item: offered, price, stock by world place; the shop's background, keeper picture, keeper, three voices and two messages. Two shops, 59 and 39 offers. `$1$SHINIT` and `$2$SHINIT` empty | on demand: `shinit_chain_script_ids` (SHOP) |
| MPINIT | the battle map keyed by cell 22 × row + column: size, land, tile texture, height, object kind and object number, and the tile pictures. 120 maps, 13 from `$1$MPINIT`, 2 from `$2$MPINIT` | on demand: `mpinit_chain_script_ids` (FIELD, BRIEF, INIT2) |
| USINIT | the battle's deployment keyed by slot 1 to 49: start point, cover object, side, facing, character, extra skill, routine, spared sides, leader, absent modes, pass kind, required and barring flags, arrival and its turn and flags, name. 123 deployments on 120 maps, 13 from `$1$USINIT`, 2 from `$2$USINIT` | on demand: `usinit_chain_script_ids` (FIELD, BRIEF, INIT2), with MPINIT's slot by slot |
| SCJUMP | the scene dispatch: rules by context, 1 to 12, that offer a scene (turn rules), fill the town's visit slots (context 4) or the visit list SELSTAGE offers (context 3) | on demand: `scjump_chain_script_ids` (TOWN, ALLMAP, FIELD, SELSTAGE) |

## Boot

### The boot order (SYSTEM4)

SYSTEM4 runs these steps on each root run:

1. It stops the voices and centres their pans (`SYSTEM4@0x4`..`0xd`, `label_6c3`), and sets up the text layouts and
   their object ranges (`SYSTEM4@0x2f`..`0x1e3`).
2. It loads `options_stored` `G[0x5]` from the shared profile (`SYSTEM4@0x1ea`). If the cell is set, it runs
   LOADCONFIG (`@0x1f4`); if not, it runs INITCONFIG (`@0x1fa`), then sets `G[0x5]` to 1 and stores it
   (`@0x1fd`..`0x202`). Then it runs CHECKCONFIG (`@0x205`), which falls back to the default fonts when a saved one is
   not installed and sets the text's effect colour for the speaker (`CHECKCONFIG@0x43`..`0x116`, INITCONFIG below).
3. It copies the inline array 0, 4, 5, 7 into `sound_channels` `G[0xb3e62]` (`SYSTEM4@0x208`): the channels the
   scenes and the extras release sound on (`sfx-release (global-int 0xb3e62)`, in 173 scenes, `EXTRA`, `HMODE`,
   `SYSTEM4@0x4e0`).
4. It sets the input actions (`SYSTEM4@0x20d`..`0x242`), copies 0, 3, 2, 1, 4, 5, 6, 7 into `joystick_buttons`
   `G[0x4f47]` (`@0x247`) and maps the eight buttons from it (`@0x24c`..`0x26f`). Only SYSTEM4 reads the cells, and
   no option page or profile store touches them, so they are the same on every run.
5. It sets three pictures as textures 0xf to 0x11 (`SYSTEM4@0x282`..`0x2a5`).
6. It runs INIT2 (`SYSTEM4@0x2ac`), then sets up the message font (`@0x2af`..`0x2eb`): size 32, the effect colour,
   render mode and offset CHECKCONFIG chose (`G[0xb3ecc]`, `G[0xb3ecd]`, `G[0xb3ece]`), the font `message_font_name`
   `GS[0x34b]`, once per run (`G[0x45fc]` = 2).
7. It reaches op `0xae continue-save-load-stack-restore` (`SYSTEM4@0x2f0`). On a numbered load, the engine zeroes
   every bank, copies the saved prefix back, and runs each restored frame from its entry up to `0xae` ([the engine
   notes](engine-re.md), "A load zeroes each bank in full"). So INIT2 runs on every boot and on every load, and on a
   load it runs with the saved cells already in place.
8. On the first root run only, it runs LOGO (`SYSTEM4@0x2fb`). Then, on every root run, it runs INIT (`@0x2fe`, below)
   and TITLE (`@0x301`).
9. It loops on the mode `system_mode` `G[0x0]` (`SYSTEM4@0x304`..`0x6be`): 1 a scene, run from
   `current_scene_script_id` `G[0xecf]` (`SYSTEM4@0x4d0`; "Scenes and extras" below), 2 FIELD, the stage (`@0x673`),
   3 ALLMAP, the world map (`@0x687`), 4 TOWN (`@0x69b`) and 5 DEAL, the town's facilities (`@0x6af`); any other value
   shows 不正な実行モード and asks to exit (`@0x6b5`..`0x6bd`).

### INITCONFIG (the options)

INITCONFIG only runs its five parts, INITCONFIG1 to INITCONFIG5 (`INITCONFIG@0x0`..`0xc`). Each part sets its cells and
stores each in the shared profile; LOADCONFIG loads the same cells back (`LOADCONFIG@0x0`..`0x64`), and the CONFIG
screen's five pages, CONFIG1 to CONFIG5, change them. The pages draw their labels as pictures, so a cell's meaning
below comes from its other readers. Every cell lies below the saved prefix too, so a save keeps them as well.
INITCONFIG1 sets the eight cells from `autosave_off` to `G[0x4f55]` (`INITCONFIG1@0x0`..`0x38`); the other parts are
named on their rows.

| cell | default | read by | holds |
|---|---|---|---|
| `GS[0x34b]` `message_font_name` | ＭＳ 明朝 | `SYSTEM4@0x2af`.., CONFIG2 | The message font (INITCONFIG2); CHECKCONFIG puts the default back when it is not installed. |
| `GS[0x34c]` `ui_font_name` | ＭＳ ゴシック | the screens (`ROOM@0x81a`), CHECKCONFIG | The screens' font (INITCONFIG2). |
| `G[0x4f54]` `autosave_off` | 0 | `ALLMAP@0x4ea` | ALLMAP autosaves (its comment オートセーブ実行, `ALLMAP@0x4ff`) only while it is 0 (INITCONFIG1). |
| `G[0x4f53]` | 1 | BUNKI, SBUNKI | While bit 0 is set, a choice menu starts with its cursor on its first row (`set-cursor-virtual`, `BUNKI@0x225`..`0x242`; `SBUNKI@0x1d3`). Not decoded further. |
| `G[0xb24c4]` | 0 | ENROLL, EDUCATE | Tested by `ENROLL@0x1ce1`, `@0x2f02` and `EDUCATE@0x1077`, `@0x19af`. Not decoded. |
| `G[0x4f46]` `tutorial_kinds_off` | 0 | `TUTORIAL@0x49` | A bit per tutorial kind: TUTORIAL shows nothing when bit kind − 1 is set (TUINIT below). CONFIG1 sets 0 or 7, all on or all off. |
| `G[0x4f51]` `confirm_save_load` | 3 | SAVE | Bit 1 asks ロードしますか？ (`SAVE@0xa94`), bit 0 セーブしますか？ (`SAVE@0xb78`); above 0, 削除しますか？ (`SAVE@0xee0`, `@0x137b`). |
| `G[0x4f52]` `confirm_commands` | 7 | MENU, CONFIG2, FIELD | Bit 0 asks タイトル画面に戻りますか？ (`MENU@0x664`, `CONFIG2@0xedc`), bit 1 探索を終了しますか？ (`FIELD@0x1a25`), bit 2 帰還しますか？ (`FIELD@0xbf1d`). |
| `G[0x4f56]` | 15 | FIELD | Switches by bit, 0 to 4 (`FIELD@0x43f7`, `@0x41ed`, `@0x10f49`, `@0x3c7c`, `@0xc806`). Not decoded. |
| `G[0x4f55]` | 0 | ALLMAP, ENROLL, EQUIP, FIELD, GETMEDAL, SETMAPTEX, TOWN | Switches by bit, 0 to 3 (`ALLMAP@0xd15`, `@0x20e7`, `ENROLL@0xb8c`). Not decoded. |
| `G[0x4f5b]` `speaker_text_colour_mode` | 1 | CHECKCONFIG, every scene, ROOM | 1: the text's effect colour is the speaker's (`voice_name_colors`, by the speaker's voice setting, or by sex 2 → 2 and otherwise 1, into `G[0x18a853]`; `CHECKCONFIG@0x43`..`0x116`, `ROOM@0x830`..`0x8be`); −1: white text with render mode 1 and offset 0; any other value keeps the default `0x3a3a3a` (INITCONFIG2). |
| `G[0x4f59]` `message_window_colour` | 0 | `SYSTEM4@0x7ae`, the scenes | The message window's colour (INITCONFIG2). |
| `G[0x4f5a]` `voice_continues_past_page` | 1 | SYSTEM4, every scene, EXTRA | While it is 0, a page's end stops voices 0 and 1 (`SYSTEM4@0xaec`, `EXTRA@0x1764`..`0x1775`) (INITCONFIG3). |
| `G[0x4f57]` | 0 | INITREGSOUND, CALLBACK_LOAD, GAMECLEAR | A background voice switch (`INITREGSOUND@0x58`, `GAMECLEAR@0x58`). Not decoded (INITCONFIG3). |
| `G[0x4f58]` | 0 | INITREGSOUND, CALLBACK_LOAD | While it is set, channel 9 is released instead of playing the page's sound `G[0x46d6]` (`INITREGSOUND@0x34`, `CALLBACK_LOAD@0xe0`) (INITCONFIG3). |
| `G[0x365c]` … +3999 `voice_mute_switches` | 0 | every scene, ROOM | 4000 cells, cleared at once and stored (INITCONFIG4@0x0..). A page reads it by the speaker's voice setting: ROOM plays a guide's voice only while its cell is 0 (`ROOM@0x68b`..`0x6b1`). |
| `G[0x4f5c]` … +3999 `voice_name_colors` | CVINIT's | CHECKCONFIG, ROOM, every scene | 4000 colours, one per CVINIT setting: CVINIT's `G[0x1898b3 + i]`, or −1 where that is 0, each stored (`INITCONFIG4@0x0`..`0x68`); INIT2 fills a −1 again when CVINIT has a colour (below). |
| `G[0xb3287]` | 0 | 186 scripts | Switches by bit (INITCONFIG5): bit 2 leaves out the scene's button at (1176, 5) (`SC0000@0x14e`; `SYSTEM4@0xa07` erases it), bit 0 is tested by `FELLOW@0x2d7`, bit 1 by `CGVIEWER@0x348`, `@0x1855`; CONFIG5 toggles them (`CONFIG5@0x5c8`..`0x64a`). Not decoded further. |
| `G[0xb3288]` | 0 | FIELD, SELDRCT2 | Tested by `FIELD@0x137d`, `@0x1392`, `@0x13e6`, `@0x1423` and `SELDRCT2@0x380`. Not decoded (INITCONFIG5). |

INITREGMES and INITREGSOUND set the engine's own settings, not globals: INITREGMES a glyph delay of 30, auto-advance
times of 1500 and 2500, a pitch of 150, option 0 and a window alpha of 6 (`INITREGMES@0x0`..`0x1f`); INITREGSOUND the
volumes (10000, 5000, 5000, 10000), the voice routes 1 to 3, the loop sound on channel 9 and the background voice
(`INITREGSOUND@0x0`..`0x58`). The boot does not run them. Each CONFIG page runs INITCONFIG, INITREGMES and
INITREGSOUND to reset everything (`CONFIG1@0xc35`..`0xc3b`, `CONFIG2@0x1086`, `CONFIG3@0xd86`, `CONFIG4@0x11bc`,
`CONFIG5@0x8d8`), and its own part to reset the page (`CONFIG1@0x6b8` INITCONFIG1, `CONFIG2@0x84b` INITCONFIG2 and
INITREGMES, `CONFIG3@0x812` INITCONFIG3 and INITREGSOUND, `CONFIG4@0xb54`, `CONFIG5@0x5b4`).

### INIT and INITGAME (the new game's cells)

INIT runs on every root run, before TITLE (`SYSTEM4@0x2fe`), and sets cells below the prefix (`INIT@0x0`..`0x14`):

| cell | value | read by | holds |
|---|---|---|---|
| `G[0x4604]` … `G[0x460a]` | 1 each | MENU (`@0x42`); TOWN, ALLMAP and FIELD set their own (`TOWN@0x23`, `ALLMAP@0x1b`, `FIELD@0x1a`) | Not decoded. |
| `G[0x4f40]` `game_difficulty` | 1 | INFOFT, GAMESTART, RTN_M011 | 0 簡単, 1 普通, 2 難しい (`INFOFT@0x9ff`..`0xa41`); GAMESTART sets it on its first page (`GAMESTART@0x43d`). |
| `G[0xa323d]` | 3 | EQUIP | Carried over by GAMECLEAR ("What is saved"). Not decoded. |
| `G[0x66ff]` | 3 | FIELD | 0 to 6 (`FIELD@0x15fe`..`0x162e`). Not decoded. |
| `G[0x6700]` | 1 | FIELD | Taken modulo 5 (`FIELD@0x1add`). Not decoded. |

INITGAME is GAMESTART's (`GAMESTART@0xf44`) and the debug entries' (`TITLE@0x697`, `@0x6aa`, `@0x6bd`, before
DEBUGAM, DEBUGFIELD and DEBUGFIELD2): it sets `G[0xa4a13]` to 0 and `G[0x1915b4]` to 1 and runs UNITECH
(`INITGAME@0x0`..`0xa`). `G[0xa4a13]` is one of the cells SCJUMP's rules test most (below); CLOSE sets it to 1.

### INIT2 (the boot driver)

INIT2 calls the 27 base tables in the order above (`INIT2@0x0`..`0x4e`), fills slot 0 of the hook chains
(`INIT2@0x51`..`0xd3`, below), writes its constants, and then runs op `0x143 run-mounted-append-autoruns`
(`INIT2@0x26d`). Its last steps follow. The inline arrays' values come from the loose `INIT2.BIN`, where
`copy-inline-int-array` reads a block with a count before it at the code offset.

| offset | write | what it is |
|---|---|---|
| `INIT2@0xd8`..`0xe7` | `town_screen_script_ids` `G[0x373d6a]` … `G[0x373d6d]` = ENROLL, EDUCATE, EQUIP, SHOP | The town's facility screens by kind, 1 to 4: DEAL runs `G[0x373d69 + G[0x66f1]]` until the cell it reads is 0 (`DEAL@0x10a`..`0x122`), and TOWN offers kinds 0 to 9 that have a script (`TOWN@0x73a`). |
| `INIT2@0xec`..`0xf6` | `town_site_mark_pictures` `G[0x372d01]` … `G[0x372d03]` = SO022A, SO022B, SO022C | The town's visit marks by mark, 1 to 3; `$1$AUTORUN@0xb0` adds `$1$SO022D` as mark 4. SETTOWNTEX loads the picture of each mark a visit slot holds as texture 500 + n (`SETTOWNTEX@0x1ec`..`0x253`), and TOWN draws it on the slot (`TOWN@0xc1e`..`0xc62`) (Scenes below). |
| `INIT2@0xfb`..`0x132` | `cg_tab_sheets` `G[0xd0b4e]` … `G[0xd0b59]` = SO050A … SO050L | The CG gallery's tab pictures, tabs 0 to 11 (CGINIT below). |
| `INIT2@0x137`..`0x15a` | `replay_page_sheets` `G[0xdcc9b]` … `G[0xdcca1]` = SO051A … SO051G, and `G[0xdccb9]` = SO051Z | The replay room's page pictures, pages 0 to 6 and 30 (SPINIT below). |
| `INIT2@0x15f`..`0x169` | `GS[0x1ddc4]` … `GS[0x1ddc6]` = 男, 女, 無 | Three sex names. No script reads them by a base. |
| `INIT2@0x16e`..`0x1a5` | `scene_graphic_element_numbers` `G[0xb3e76]` … `G[0xb3e81]` = 221000, 221020, 221100, …, 221260, 222000 | The graphic element numbers of a scene's layers: the scenes draw and erase through them (177 scripts). |
| `INIT2@0x1aa`..`0x1eb` | `GF[0x11]` … `GF[0x1c]`; `G[0xb8d05]` … +3 = 255, `G[0xb8d09]` … +3 = `0xffffff` | A quad's vertices: z, u and v, and four alphas and colours. 217 scripts draw through them (`create-polygon …`, `SYSTEM4@0x3be`, `CGMODE@0x972`), with their own x and y in `GF[0x9]` and `GF[0xd]`. A save keeps no float but the first. |
| `INIT2@0x1f0`..`0x227` | `G[0x37a4d5]` … `G[0x37a4e0]` | A board's twelve line masks, the five rows, the five columns and the two diagonals, read by `ENROLL@0xb46`, SETUN and UNITECH ("CCINIT" below). |
| `INIT2@0x22c` | `G[0x37a508]` … = 1, 3, 3 | The divisors of the three training values, which SETUN divides the training points by (`SETUN@0xc0f`) and EDUCATE reads (`EDUCATE@0x794`; "CNINIT" below). |
| `INIT2@0x231`, `0x236` | `equip_ring_x` `G[0x37a536]` … +8, `equip_ring_y` `G[0x37a53f]` … +8 | Nine positions, a centre and eight on a ring of radius 170: DRAWEQUIP and EQUIP place the equipment slots by them (`DRAWEQUIP@0x5b`, `@0x70`). |
| `INIT2@0x23b` | `G[0x37a4e2]` … = 1, 3, 4, 5, 2, 6 | Read from `G[0x37a4e1]` by `EQUIP@0x1217`, INFOSK and SHOP: likely an order of six kinds. Not decoded. |
| `INIT2@0x240`..`0x24f` | `hex_neighbour_dx` `G[0x376299 + 6 × parity + direction]` = −1, −1, −1, 0, 1, 0 / 0, −1, 0, 1, 1, 1; `hex_neighbour_dy` `G[0x3762a5 + …]` = 1, 0, −1, −1, 0, 1 for both | The six neighbours of a hex, by the column's parity: MVSEEK steps through them (`MVSEEK@0x399`..`0x3d0`), and 29 scripts read them. |
| `INIT2@0x254` | `hex_direction_angles` `G[0x376293]` … +5 = 0, 306, 234, 180, 126, 54 | An angle per direction, read by `BRIEF@0x8f4` and by `FIELD@0xe97b` with the direction `G[0x95047]`. |
| `INIT2@0x259`, `0x25e` | `G[0x37a437]` … +9 = 0, 0, 0, 1, 0, 0, 0, 0, 0, 0; `G[0x37a441]` … +9 = 9, 9, 9, 999, 999, 40, 999, 999, 40, 40 | Ten lower and upper bounds, read by `INFOUN@0x11f4` and SETUN. Not decoded. |
| `INIT2@0x263`, `0x268` | `briefing_advisors` `G[0x377784]` … = 1, 2, 3; `briefing_advisor_count` `G[0x3777e8]` = 3 | The briefing's advisors, which BRIEF picks from ("AIINIT" below). |
| `INIT2@0x26e`..`0x2d2` | for each of the 4000 colours: if `G[0x4f5c + i]` < 0 and CVINIT's `G[0x1898b3 + i]` > 0, copy it and store it | A colour the shared profile left unset (INITCONFIG4's −1) takes CVINIT's once a table gives it one, the append's settings included. |
| `INIT2@0x2d5`..`0x302` | if `scene_over_map` `G[0x46d7]`: on the stage (`G[0x66fc]`, which FIELD sets to 1 and ALLMAP to 0, `FIELD@0x32`, `ALLMAP@0xdb`), rebuild the stage (`label_396`, `INIT2@0x396`..`0x46d`: clear the stage's arrays and walk the MPINIT and USINIT chains), run SETMAPTEX and SETHEX and set bit 0x10 of `G[0x988c4]`; otherwise, unless in the town (`G[0x66d2]`, which TOWN sets, `TOWN@0x74`), run SETWORLDTEX | On a load inside a scene played over the stage or the world map, INIT2 rebuilds what lies under it from the saved state. On a cold boot the cells are 0. |
| `INIT2@0x305`..`0x38c` | for ids 0 to 99: if bit 1 of `G[0xa2183 + id]` is set, `G[0xa6cd8 + id]` is 0 and CNINIT's `G[0x197375 + id]` is 0, reset bits 0 and 1 and clear `G[0xa4a14 + id]` | A unit's state is cleared on every boot and load when its table no longer allows it (the units' group, saved cells). |
| `INIT2@0x38f` | `G[0xb3e49]` = 1 | Set at the end of every boot and load, above the prefix. No script reads it. |

### The appends' drivers (`$1$AUTORUN`, `$2$AUTORUN`)

Op `0x143` runs the AUTORUN of each mounted append, in selector order. rhapsody's install has two, selector 1
(`APPEND01`) and selector 2 (`APPEND02`), so it runs `$1$AUTORUN` and then `$2$AUTORUN`. Each:

1. Calls its 27 fragments in INIT2's order (`@0x0`..`0x4e`), with no test before any of them.
2. Puts its own scripts and pictures in its slot of the hook chains (`$1$AUTORUN@0x51`..`0xbf`,
   `$2$AUTORUN@0x51`..`0xb0`, below).
3. Sets its bit of `installed_appends_mask` `G[0x37bd42]` (`bit-set (global-int 0x37bd42) 0x1`, `$1$AUTORUN@0xc4`;
   `0x2`, `$2$AUTORUN@0xb5`).

The second append is a BugBug magazine tie-in. Its records are a zone, ＢｕｇＢｕｇ編集部, with two stages and their
quests, the magazine issues that fight there, their skills, the office's map objects, the scenes played on those
stages (`$2$SC6100`), a second extra (`$2$EX0002`) and their CGs (the sections below).

`installed_appends_mask` records which appends are mounted. GAMESTART loads the shared profile's copy and compares
the two for the 32 appends; when one the profile had is missing, it clears `carry_over_saved` `G[0x4f43]`
(`GAMESTART@0x12`..`0x7b`). A scene's quick save (slot 999, `SC0010@0x31b`) stores the mask in the shared profile as
`G[0xb3e46]` (`SC0010@0x320`..`0x325`), and GAMECLEAR stores it with the carry-over (`GAMECLEAR@0x357`). The cell lies
above the saved prefix, so the drivers set it again on every boot and load.

### Hook chains

INIT2 and the appends fill arrays of 32 slots, one slot per layer: slot 0 is the base game's entry and slot n append
n's. A walker goes through the slots and runs (or, for a picture chain, loads) every nonzero one, so the order
is **base, `$1$`, `$2$`**. A chain of one script is `int[32]`, and the walkers index it with `G[0xb3ed2]`, `G[0xb3e6c]`
or a local. Four chains hold several scripts a slot, as `[32][k]` arrays read with `lookup-array-2d` (slot, stride k,
which script): the slot's scripts lie side by side, so `$1$READY` is at `G[0x37bd64 + 8]` and `$2$READY` at
`G[0x37bd64 + 16]`. The fragments' names in slots 1 and 2 are the call-script names of the ids the drivers write
(`$1$SCJUMP` is `0x1000207`, and so on to `$1$BTANINIT`, `0x1000210`; `$2$SCJUMP` is `0x200001c`, and so on to
`$2$BTANINIT`, `0x2000025`); a slot an append leaves empty stays 0. Seven of slot 1's scripts are empty stubs:
`$1$GRINIT`, `$1$SHINIT`, `$1$READY`, `$1$READYTOWN`, `$1$READYFIELD`, `$1$CLOSE` and `$1$START`. Twelve of slot 2's
are: `$2$CSINIT`, `$2$CAINIT`, `$2$ERINIT`, `$2$GRINIT`, `$2$SHINIT`, `$2$READY`, `$2$READYTOWN`, `$2$READYFIELD`,
`$2$CLOSE`, `$2$OPEN`, `$2$START` and `$2$STANDFIELD`. `$2$READYWORLD` sets cell 8138 of `scene_played_flags`
(`G[0x2eb0]`) when cell 8001 (`G[0x2e27]`) is set (`$2$READYWORLD@0x0`..`0xe`). Cell 8138 is story flag 8139, the flag
the second append's zone 51 requires (ZOINIT below), so the world map's ready hook opens the BugBug zone. GAMESTART sets
cell 8001 in a new game while bit 0 of `G[0x4f45]` is set (`GAMESTART@0x791`..`0x79f`), and SCJUMP and `$1$SCJUMP` test
it.

| chain | slot 0 (`INIT2`) | slot 1 (`$1$AUTORUN`) | slot 2 (`$2$AUTORUN`) | walked by |
|---|---|---|---|---|
| `scjump_chain_script_ids` `G[0x37be64]` `int[32]` | SCJUMP | `$1$SCJUMP` | `$2$SCJUMP` | ALLMAP, FIELD, SELSTAGE and TOWN, with the index `G[0xb3ed2]` (`TOWN@0x152`, `ALLMAP@0x1c3`, `FIELD@0x8c`, `SELSTAGE@0x718`; "SCJUMP" below) |
| `csinit_chain_script_ids` `G[0x37be84]` `int[32]` | CSINIT | `$1$CSINIT` | `$2$CSINIT` (empty) | 159 scripts, the scenes, the replays, `EX0001` and `$2$EX0002`, with the index `G[0xb3e6c]` (`SC0000@0xd7e`) |
| `cainit_chain_script_ids` `G[0x37bea4]` `int[32]` | CAINIT | `$1$CAINIT` | `$2$CAINIT` (empty) | 171 scripts, the scenes among them (`SC0000@0x42bf`) |
| `erinit_chain_script_ids` `G[0x37bec4]` `int[32]` | ERINIT | `$1$ERINIT` | `$2$ERINIT` (empty) | `ENROLL@0x136b`, `SETUN@0x29b`, `UNITECH@0xde` |
| `grinit_chain_script_ids` `G[0x37bee4]` `int[32]` | GRINIT | `$1$GRINIT` (empty) | `$2$GRINIT` (empty) | `SETUN@0x5e4` |
| `shinit_chain_script_ids` `G[0x37bf04]` `int[32]` | SHINIT | `$1$SHINIT` (empty) | `$2$SHINIT` (empty) | `SHOP@0x112` |
| `mpinit_chain_script_ids` `G[0x37bf24]` `int[32]` | MPINIT | `$1$MPINIT` | `$2$MPINIT` | `BRIEF@0xd5f`, `FIELD@0x158ef`, `INIT2@0x43a` |
| `usinit_chain_script_ids` `G[0x37bf44]` `int[32]` | USINIT | `$1$USINIT` | `$2$USINIT` | `BRIEF@0xd77`, `FIELD@0x15907`, `INIT2@0x452` |
| `aiinit_chain_script_ids` `G[0x37bf64]` `int[32]` | AIINIT | `$1$AIINIT` | `$2$AIINIT` | `BRIEF@0x4ce`, `FIELD@0x1aa` |
| `btaninit_chain_script_ids` `G[0x37bf84]` `int[32]` | BTANINIT | `$1$BTANINIT` | `$2$BTANINIT` | `FIELD@0x126d9` |
| `ready_chain_script_ids` `G[0x37bd64]` `[32][8]` | READY, READYWORLD, READYTOWN, READYFIELD, CLOSE, OPEN, START, STANDFIELD (`INIT2@0x83`..`0xa6`) | `$1$READY` … `$1$STANDFIELD` (`$1$AUTORUN@0x83`..`0xa6`) | `$2$READY` … `$2$STANDFIELD` (`$2$AUTORUN@0x83`..`0xa6`) | by column: 0 READY `TOWN@0xd6`, `ALLMAP@0x147`, `FIELD@0x82f`; 1 READYWORLD `ALLMAP@0x107`; 2 READYTOWN `TOWN@0x96`; 3 READYFIELD `FIELD@0x7ef`; 4 CLOSE `TOWN@0x4c` (on a stage's end, `G[0x66fc]` set and `G[0x66fe]` 0), `ALLMAP@0xb8`; 5 OPEN `FIELD@0x7af`; 6 START, no walker (`START.BIN` is a comment ▼START通過 and `exit`); 7 STANDFIELD `FIELD@0xc901` |
| `skact_chain_script_ids` `G[0x37a314]` `[32][2]` | SKACTCHECK, SKACT (`INIT2@0xab`..`0xb0`) | none | none | column 0 `CHECKACT@0x102`, column 1 `FIELD@0xa3d0` |
| `checkss_chain_script_ids` `G[0x37a354]` `[32][4]` | CHECKSS1 … CHECKSS4 (`INIT2@0xb5`..`0xc4`) | none | none | `CALCDAMAGE@0x23f` |
| `setss_chain_script_ids` `G[0x37a3d4]` `[32][3]` | SETSSBONUS, SETSSDAMAGE, SETSSABSORB (`INIT2@0xc9`..`0xd3`) | none | none | `CALCDAMAGE@0x282` (column 0), `@0x8ba` (1), `@0x96b` (2) |
| `title_picture_chain` `G[0x37bd44]` `int[32]` | none | `$1$SO024.AGF` (`$1$AUTORUN@0xab`) | `$2$SO024.AGF` (`$2$AUTORUN@0xab`) | `TITLE@0x8d3`, `@0xc06`: each set slot's picture as texture 0x34 + slot, drawn on the title |
| `cg_tab_sheets` `G[0xd0b4e]` | SO050A … SO050L (tabs 0 to 11) | `$1$SO050A` at `G[0xd0b62]` (tab 20, `$1$AUTORUN@0xb5`) | `$2$SO050A` at `G[0xd0b63]` (tab 21, `$2$AUTORUN@0xb0`) | `CGMODE@0xba7`, `@0xd18` (CGINIT below) |
| `replay_page_sheets` `G[0xdcc9b]` | SO051A … SO051G (pages 0 to 6), SO051Z (page 30) | `$1$SO051A` at `G[0xdcca5]` (page 10, `$1$AUTORUN@0xba`) | none | `HMODE@0xa2a`, `@0x13d4` (SPINIT below) |
| `town_site_mark_pictures` `G[0x372d00]` | SO022A … SO022C (marks 1 to 3) | `$1$SO022D` at `G[0x372d04]` (mark 4, `$1$AUTORUN@0xb0`) | none | `SETTOWNTEX@0x230`, `TOWN@0xc38` |

Two more cells take the first append's pictures without a chain: `G[0x37bd43]` = `$1$SO053.AGF` (`$1$AUTORUN@0xbf`),
which SETMAPTEX loads as texture 0x58 when it is set (`SETMAPTEX@0x11d`..`0x12b`) and FIELD reads (`FIELD@0x1164b`); and
the town's screens (`town_screen_script_ids`, INIT2 above) are a list by facility kind, which DEAL runs as
`G[0x373d69 + kind]`, rather than a chain.

### What is saved

- **Saved:** the options above (the shared profile keeps them too), `options_stored`, `joystick_buttons` (rewritten
  on every root run), INIT's cells and INITGAME's, all below the prefix.
- **Kept in the shared profile, outside the options** (stored with `store-shared-profile-int`, so they outlive a
  playthrough): `options_stored`; `scene_seen_flags` and `speaker_heard_flags` (Scenes below); `G[0xac520]` and
  `G[0xab580]` (ADDMEDAL, FIELD; loaded by INFO) and `G[0xad4c0]` (`ALLMAP@0x109a`; `INFO@0x1eb`), not decoded; the
  save slots' captions `GS[0x0 + slot]`, `GS[0xd2 + slot]`, `GS[0x1a4 + slot]`, `GS[0x276 + slot]` and their cells
  `G[0xc54 + slot]`, `G[0xd26 + slot]`, `G[0xdf8 + slot]`, `G[0x6 + …]`, `G[0x420 + …]`, `G[0x83a + …]`
  (`SAVE@0x856`.., `ALLMAP@0x5b9`..); `G[0xeca]` … `G[0xecc]` (`SAVE@0x5`..`0xb`, `ALLMAP@0x52d`); `current_scene_script_id`
  `G[0xecf]` for the debug scene jump (`TITLE@0x63f`..`0x64b`); `G[0xa7eec]` (`SC3300@0x2494`), not decoded; the
  quick save's append mask `G[0xb3e46]`; and the carry-over.
- **The carry-over.** GAMECLEAR asks 現在のパラメータを引継プレイ用データに設定しますか？ and stores a playthrough's
  cells in the shared profile (`GAMECLEAR@0x18e`..`0x3c3`); GAMESTART loads them back for a new game
  (`GAMESTART@0x57c`..`0x7d6`). They are the 100-id unit arrays `G[0xa4a14]`, `G[0xa6cd8]`, `G[0xa6d3c]`, `G[0xa6ecc]`,
  `G[0xa4a78]` (4 a unit), `G[0xa4c08]` (30), `G[0xa57c0]` (9), `G[0xa5b44]` (45) and `G[0xa6da0]` (3); the 4000-id
  `G[0xa21e7]` and `G[0xa6f30]`; `G[0xa3187]` (30); `G[0xa49ae]`, `G[0xa323b]` … `G[0xa323d]`; `G[0x6701 + 100 × i + k]`
  (1000 × 22); `G[0xa211f + i]`, i 1 to 99; and `installed_appends_mask`. Each lies below the prefix, so a save keeps
  it too. GAMECLEAR adds 1 to `clear_count` `G[0x4f42]` (SAVE shows it, `SAVE@0xe91`;
  ALLMAP copies it into a slot, `ALLMAP@0x61b`) and sets `carry_over_saved` `G[0x4f43]` to 1, which GAMESTART tests
  before it offers the carry-over (`GAMESTART@0xec`, `@0x46d`, `@0x53e`, `@0x9e6`; `INFOFT@0xa84`); bit 0 of `G[0x4f41]`
  is cleared with it (`GAMESTART@0x10e`, `@0x4cc`, `@0xa16`; `INFOFT@0xaf1`), not decoded.
- **Rebuilt at boot:** the hook chains, `town_screen_script_ids`, `town_site_mark_pictures`, the sheets,
  `installed_appends_mask`, `sound_channels`, `scene_graphic_element_numbers`, the quad, the hex tables, the equipment
  ring, the sex names and INIT2's other constants, `G[0xb3e49]`, all above the prefix.

## Scenes and extras

The game alternates between scenes and its four play screens: SYSTEM4 loops on `system_mode` `G[0x0]` and plays a scene
for 1. The scenes are SCINIT's; the screens offer them through the SCJUMP chain. The title's extras room shows the CG
gallery (CGINIT), the scene replays (SPINIT), the music room (MUINIT) and the extras (EXINIT), with EUINIT's guide; the
information screen shows BIINIT's battle topics, and the scenes show TUINIT's tutorials. Every table here is built at
boot (SCINIT `INIT2@0x0`; CGINIT, SPINIT and MUINIT `@0x2a`..`0x30`; BIINIT `@0x36`; TUINIT, EUINIT and EXINIT
`@0x45`..`0x4b`; their `$1$` and `$2$` layers in `$1$AUTORUN` and `$2$AUTORUN`); SCJUMP is the only one that runs on
demand.

### The mode loop and the scene pass (SYSTEM4)

`SYSTEM4` loops on `system_mode` (`SYSTEM4@0x304`..`0x6be`): 1 a scene, 2 `FIELD`, the stage (`@0x673`), 3 `ALLMAP`,
the world map (`@0x687`), 4 `TOWN` (`@0x69b`), 5 `DEAL` (`@0x6af`). A screen hands a scene over with the same writes
(`TOWN@0x6af`..`0x6e4`): `system_base_mode` `G[0x2]` = the mode, unless it is 1; `system_mode` 1; `system_next_mode`
`G[0x1]` and `G[0x3]` cleared; `current_scene_id` `G[0x4602]` the scene; and `scjump_context_id` `G[0x4603]` the scene's
`scene_offer_contexts` cell. `system_next_mode` is the mode after the scene: after a scene played over the map, 3 from
ALLMAP (`ALLMAP@0x2ea6`), 2 from FIELD (`FIELD@0x156c3`) and 4 from TOWN (`TOWN@0x1088`); the three copy the scene's
`scene_on_map_flags` cell into `scene_over_map` `G[0x46d7]` (`ALLMAP@0x2eab`, `FIELD@0x156c8`, `TOWN@0x108d`).

A scene pass (`SYSTEM4@0x30b`..`0x665`):

1. Unless `scene_run_mode` `G[0x37bfa4]` is set, `current_scene_script_id` `G[0xecf]` =
   `scene_script_ids[current_scene_id]` (`@0x319`..`0x32e`), `SC0000` (0x7e) where that is 0 (`@0x333`..`0x341`).
2. With `scene_over_map` set it erases only the ADV range `0x35f48`..`0x493e0` (`@0x373`..); otherwise it clears the
   retained objects.
3. It sets `G[0xed4]` to 1 (`@0x3f9`) and calls the script (`@0x4d0`).
4. Back from it, unless `scene_run_mode`, `debug_play_active` `G[0x37bfa6]`, `G[0x37bfa5]` or `extras_room_active`
   `G[0xb3e5c]` is set, it sets `scene_seen_flags[current_scene_id]` for a number 0 to 9999 and stores it in the
   shared profile (`@0x5e8`..`0x64f`).
5. It calls `SETFATE` (`@0x653`), then `system_mode` takes `system_next_mode` if that is set (`@0x656`..`0x65d`).

`G[0x37bfa5]` is never written. The run switches:

| cell | name | set by | what it changes |
|---|---|---|---|
| `G[0x37bfa4]` | `scene_run_mode` | 1 `TITLE@0x630`, the debug scene jump (script from the shared profile, `@0x63f`..`0x64b`); −1 `TITLE@0x65b`, `@0x679` for DEBUGADV and DEBUGADV2; −1 `HMODE@0xbe1` and `EXTRA@0xbaf` for a replay's setup, 0 at `HMODE@0xd72` and `EXTRA@0xd40` for its call | 1 makes a scene script loop on a label it picks (`SC0000@0x8e8`, ループ開始, `@0x901`..`0x926`); GAMECLEAR exits at once while it is set (`GAMECLEAR@0x0`); while set the pass keeps `current_scene_script_id` and marks nothing seen |
| `G[0x37bfa6]` | `debug_play_active` | `DEBUGAM`, `DEBUGFIELD`, `DEBUGFIELD2` `@0x0` (TITLE runs them, `@0x69a`, `@0x6ad`, `@0x6c0`) | TOWN and ALLMAP skip the chain (`TOWN@0x127`, `ALLMAP@0x47`), nothing marked seen |
| `G[0xb3e5c]` | `extras_room_active` | `ROOM@0x0` 1 | nothing marked seen by the pass; the scenes test it too (`$1$SC6000@0x122`, `@0x280`) |

### SCINIT (scenes)

Leader `G[0xb9066]`, capacity 10000. 605 scene ids are set, 0 to 6107: 554 by the base table (56 in 0xxx, 229 in 1xxx,
48 in 2xxx, 102 in 3xxx, 95 in 4xxx, 24 in 5xxx), 43 by `$1$SCINIT` (6000 to 6013, 6020 to 6036, 6040 to 6047 and
6050 to 6053) and 8 by `$2$SCINIT` (6100 to 6107, the BugBug stages' scenes). Scene 0 is the prologue. One scene
script holds several numbers: the base table names 122 scripts, `$1$SCINIT` six (`$1$SC6000`, `$1$SC6010` …
`$1$SC6050`) and `$2$SCINIT` one, `$2$SC6100`, for all eight. No fragment writes an id of a layer before it.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0xb9066]` | 1 |  | 605 | 126..16777623 | `scene_script_ids`: the script that plays the scene, a packed script id (126 is `SC0000.BIN`; an append's scenes carry its selector in the top byte). The scene pass copies it into `current_scene_script_id` (`SYSTEM4@0x327`) |
| `G[0xbb776]` | 1 |  | 605 | 1..12, 12 distinct | `scene_offer_contexts`: the SCJUMP context whose rules offer the scene (below). 662 of the chain's 677 rules, 61 of `$1$SCJUMP`'s 62 and all 11 of `$2$SCJUMP`'s offer a scene in the context its cell gives. The handovers copy it into `scjump_context_id` (`TOWN@0x6dd`, `SELSTAGE@0x50f`) |
| `G[0xbde86]` | 1 |  | 0 |  | `scene_visit_ranks`: not written. The visit rules compare it, the scene in a slot against the new one (`SCJUMP@0x1ebf`, `$1$SCJUMP@0x147`): with every cell 0, a slot keeps the first scene a rule puts in it |
| `G[0xc0596]` | 1 |  | 254 | 1 | `scene_on_map_flags`: 1 on a scene played over the map (217 base, 29 `$1$`, all 8 of `$2$`). ALLMAP, FIELD and TOWN copy it into `scene_over_map` (above); SELSTAGE tests it (`SELSTAGE@0x1a4a`) |
| `G[0xc2ca6]` | 3 | 0..2 | 220 | 1..99 | `scene_characters`: up to three characters a scene features, CNINIT ids (220 scenes, 215 base and 5 `$1$`; column 0 in 220, 1 in 29, 2 in 9). SELSTAGE draws each one's icon, CNINIT's `G[0x1c80b5 + id]` (`SELSTAGE@0xf96`, `label_1401` `@0x1408`); TOWN copies the three into its site's `G[0x4715 + 3 × site]` when the scene takes a visit slot (`TOWN@0x8b6`..`0x8dd`), which SETTOWNTEX draws (`SETTOWNTEX@0x135`) |
| `GS[0x515]` | 1 |  | 605 | プロローグ / 初日終了、二日目開始 / 継授の譜 | `scene_titles`: the scene's title. SELSTAGE shows it in its list (`SELSTAGE@0xfba`) |

The arrays lie back to back, 10000 apart; the block ends right before CGINIT's first array, `G[0xca1d6]`, and
`scene_titles` ends right before MUINIT's titles, `GS[0x2c25]`.

SCINIT writes 754 cells into the 554 base script cells (143 scenes are written twice; 15 of them get a different offer
context the second time, and scene 2 a different title), 317 into 217 on-map cells and 291 into the character cells;
`$1$SCINIT` writes 63 into 43 (18 twice; scene 6020 gets a different context and title), 44 into 29 and 6 into 5;
`$2$SCINIT` writes 11 into 8 (6104, 6106 and 6107 twice, with the same values), 11 into 8 and none into the
character cells. The last write stands. Every scene has an offer cell, and every scene is offered by some rule.

The scene scripts' comments name each scene: a scene's branch has a comment `▼Gnnnn　<kind>　<title>`, 1280 of them in
the `SC` and `$1$SC` scripts and 10 more in `$2$SC6100`. All 605 SCINIT ids have one; the other 685 comments name a
number SCINIT does not list, each with an empty title (`$2$SC6100`'s 6108 and 6109 among them). The kinds line up with
the offer cell:

| context | comment kind | scenes |
|---|---|---|
| 1 | 週送りＡＤＶイベント, a week's turn | 47 |
| 2 | 週送りＭＡＰ会話イベント, a week's turn on the map | 10 |
| 3 | 訪問イベント, a visit (SELSTAGE's list) | 16 |
| 4 | 親睦イベント, a bond event (the town's visit slots) | 217 |
| 5 | ステージ開始イベント, a stage's start | 38 |
| 6 | ステージ終了ＭＡＰ会話イベント, a stage's end on the map | 13 |
| 7 | ステージ終了ＡＤＶイベント, a stage's end | 49 |
| 8 | ターン開始イベント, a turn's start | 71 |
| 9 | 戦闘前イベント, before a battle | 51 |
| 10 | 戦闘後イベント, after a battle | 61 |
| 11 | 配置物イベント, a placed object | 22 |
| 12 | 行動後イベント, after an action | 10 (7, two ステージ終了ＭＡＰ会話 and one 戦闘後) |

A chapter's opening sets `chapter_label` `GS[0x348]`, `chapter_title` `GS[0x349]` and `chapter_number` `G[0x46d8]`
(`SC0000@0xcd4`..`0xcde` 序章, 開かれた扉, 0; `SC0010@0xd1f`..`0xd29` 第一章, 集いし者, 1; and so on to `SC0450`, 11 writes in ten
scripts). `GAMESTART@0xf4c` sets the number to 0.

### SCJUMP (the scene dispatch)

`SCJUMP` is slot 0 of a 32-slot chain whose slot 1 is `$1$SCJUMP` (0x1000207) and slot 2 `$2$SCJUMP` (0x200001c).
TOWN, ALLMAP, FIELD and SELSTAGE walk
it with the index `G[0xb3ed2]`, each after setting `scjump_context_id`:

| context | set and walked by |
|---|---|
| 1 | `TOWN@0x107` / `@0x152`; `ALLMAP@0x178` / `@0x1c3` |
| 2 | `TOWN@0x289` / `@0x2d4`; `ALLMAP@0x3d7` / `@0x422` |
| 3 | `ALLMAP@0x123c` / `@0x1287`; `SELSTAGE@0x6cd` / `@0x718` |
| 4 | `TOWN@0x7fa` / `@0x845` |
| 5 | `FIELD@0x41` / `@0x8c` |
| 6 | `FIELD@0x15634` / `@0x1567f` |
| 7 | `ALLMAP@0x27` / `@0x72` |
| 8 | `FIELD@0x40b4` / `@0x40ff` |
| 9 | `FIELD@0x8eef` / `@0x8f3a`, `@0x93b9` / `@0x9404` |
| 10 | `FIELD@0x9034` / `@0x907f`, `@0x90d2` / `@0x911d`, `@0x96ba` / `@0x9705` |
| 11 | `FIELD@0xc5bc` / `@0xc607` |
| 12 | `FIELD@0xc924` / `@0xc96f` |

Before a walk the caller opens `scjump_chain_pending` `G[0xb8cf5]` (0x7fffffff), copies its mode into
`system_base_mode` and runs `SETADVFLAG` (`TOWN@0x1149`, `ALLMAP@0x2f6f`, `FIELD@0x15846`, `SELSTAGE@0x1ac8`), which
clears the visit list's count when the context is 3 (`SETADVFLAG@0x0`..`0x13`) and resets the town's visit slots to −1
and their marks to 0 when it is 4 (`@0x16`..`0x32`). TOWN skips the dispatch while `G[0x66fe]` is 2 (`TOWN@0xf9`).
`SCJUMP@0x0`..`0xa8` jumps on the context to its rule list, and the list ends at `label_12180`. The rules are of three
kinds:

- **A turn rule** (contexts 1, 2 and 5 to 12): `if (condition) { if (scjump_chain_pending > 0) { system_mode = 1;
  current_scene_id = N; scjump_chain_pending = 0 } }` (`SCJUMP@0xab`..`0xd1`), so the first rule whose condition holds
  wins and every later one, in this slot or the next, finds the dispatch closed.
- **A list rule** (context 3): the scene joins the visit list, `scjump_listed_scenes` `G[0xb3ed3 + n]`, with a sort key
  of 0 in `scjump_listed_scene_sort_keys` `G[0xb65e3 + n]`, and `scjump_listed_scene_count` `G[0xb8cf3]` grows by one
  (`SCJUMP@0x15e6`..`0x1644`). SELSTAGE sorts the list by the key and offers it (`SELSTAGE@0x733`..`0x76e`); the
  player's pick sets `current_scene_id` and `scjump_context_id` (`SELSTAGE@0x503`..`0x516`).
- **A visit rule** (context 4): the scene fills a town site's slot (a site of SIINIT's, the town's table),
  `town_site_scenes` `G[0x46d9 + site]` (sites 1 to 29), with a mark in `town_site_scene_marks` `G[0x46f7 + site]`: the slot takes the scene if it is below 0, else the new
  one when `scene_visit_ranks` of the old is higher (`SCJUMP@0x1e67`..`0x1ed9`). TOWN then marks each filled site with
  bit 1 of `G[0x66d3 + site]` and copies the scene's `scene_characters` into the site (`TOWN@0x8a1`..`0x8f0`), draws the
  mark's picture `town_site_mark_pictures[mark]` on it (`TOWN@0xc1e`..`0xc62`, `SETTOWNTEX@0x1ec`..`0x253`), and plays
  the slot's scene when the player picks the site (`TOWN@0x69a`..`0x6e4`).

The base chain has 677 rules: 446 turn rules, 20 list rules (17 scenes) and 211 visit rules (204 scenes), with 3076
tests. `$1$SCJUMP` has 62: 1 list rule (6020), 6 visit rules and 55 turn rules; it has no rule for contexts 1, 2, 6 and
12. `$2$SCJUMP` has 11 turn rules, all on the two BugBug stages (`current_stage` 511 or 512), for contexts 6 and 8 to
11; each rule's scene is one of 6100 to 6107, and each rule asks that the scene's played flag is not yet set.

| context | base rules (scenes) | `$1$SCJUMP` rules | `$2$SCJUMP` rules (scenes) |
|---|---|---|---|
| 1 | 55 (49) | 0 | 0 |
| 2 | 12 | 0 | 0 |
| 3 | 20 list rules (17) | 1 | 0 |
| 4 | 211 visit rules (204) | 6 | 0 |
| 5 | 27 | 4 | 0 |
| 6 | 11 | 0 | 2 |
| 7 | 82 (43) | 8 | 0 |
| 8 | 59 | 9 | 2 |
| 9 | 69 (43) | 14 | 2 (1) |
| 10 | 101 (50) | 16 | 4 (2) |
| 11 | 17 | 4 | 1 |
| 12 | 13 (10) | 0 | 0 |

Fifteen base rules and one of `$1$SCJUMP`'s offer a scene in another context than its cell: scenes 1601, 1602, 1650,
1653 and 1662 (rule context 1, cell 4), 1520 and 1521 (2, cell 4), 2055, 2202 and 2402 (3, cell 5), 4500 (8, cell 10) and
6020 (3, cell 8).

The visit marks are 1 to 4: 147 visit rules put mark 1 (the 親睦 scenes and the tutorials' scenes, `チュートリアル１３`
…), 39 mark 2, 25 mark 3 (`試練への誘導`, `イベントへの誘導`) and the 6 of `$1$SCJUMP` mark 4 (`ヘタレス出現`,
`特別試練のお知らせ`). The base rules fill sites 1 to 12; `$1$SCJUMP`'s sites 3 and 4.

What the rules test. SCJUMP's 677 rules make 3076 tests, 1897 of them on cells of `scene_played_flags`; `$1$SCJUMP`'s
62 make 212, 88 on played cells; `$2$SCJUMP`'s 11 make 33, 11 on played cells. The others are the screens' cells:

| cell | tests (base, `$1$`, `$2$`) | what the scripts show |
|---|---|---|
| `current_stage` `G[0x5efc]` | 379, 55, 11 | The stage ("STINIT" below). Written by SELSTAGE, by the stage scenes (`SC2050@0x1438f` 75, `SC2200@0x6ed3` 147) and by `DEBUGFIELD@0x44` (999), `DEBUGFIELD2@0xa` (998); 27 scripts read it |
| `G[0xa4a13]` | 205, 6, 0 | INITGAME sets 0, CLOSE sets 1 (`CLOSE@0xed` …); TOWN tests it (`TOWN@0x90b`) |
| `battle_side_in_turn` `G[0x9a1fa]` | 108, 28, 4 | The side whose turn it is (`FIELD@0x9e7`, `@0x371b`, `@0xd1d9`; "The battle units" below) |
| `battle_result` `G[0x96942]`, `battle_turn` `G[0x96943]`, `G[0x96949]` | 93, 54, 17; 8, 8, 4; 2, 2, 1 | FIELD's: `battle_result` 0 to 3 (`FIELD@0x3c`, `@0x1aa1`, `@0x28eb`), `battle_turn` the turn counter (`FIELD@0x3cda`; "STINIT" below) |
| `G[0x978eb]` … `G[0x978ed]` | 55, 3, 3; 8; 2 | Characters 1 to 3's cells of `battle_character_unit_counts`: how many of their units are on the field |
| `G[0x46d9]` … `G[0x46e5]` | 211 | the visit slots themselves (a rule asks that its site is free) |
| `G[0x0]` | 22 | `system_mode` |
| `current_world_place` `G[0x5f00]` | 20, 1 | The ZOINIT place the party is at; ALLMAP sets it (`ALLMAP@0x25a`, `@0x11f6`) |

### The played and seen flags

- `scene_played_flags` `G[0xee6 + number]`, int[10000], below the prefix: each scene's branch sets its cell as it starts
  (`SC0010@0xccf` sets `G[0xef0]` for scene 10, `SC1000@0xccf` `G[0x12ce]` for 1000). The numbers SCINIT has no scene
  for are the game's event flags: 1044 such numbers are written, spread over every thousand (3 to 9 after the prologue,
  54 to 59 …, 6108 and 6109 by `$2$SC6100`, 7001 to 7052 by the `CLOSE` hook, 226 numbers from 8137 to 8562 by
  `STANDFIELD` and `$1$STANDFIELD`, and 8138 by `$2$READYWORLD`), by scenes and by those hooks. SETFATE and
  CHECKCONTRACT take a flag from a table as number + 1 (`SETFATE@0xbe`..`0xe9` with `G[0x18457e]`, `@0x118`..`0x143`
  with `G[0x185136]`), and ALLMAP, FIELD and MVRTN read the bank by a base too. These are the game's story flags; SCJUMP
  tests them most (above).
- `scene_seen_flags` `G[0xa8e70 + number]`, int[10000], below the prefix and kept in the shared profile: set at a
  scene's end by the pass and by the scene script itself (`SC0010@0xbe5`..`0xc37`, under the same switches), and by
  EXTRA after an extra (`EXTRA@0xeb9`..`0xecc`). `INFO@0xde`..`0xe5` loads all of them; `INFOCH` and `INFOVO` unlock
  their entries by scene number + 1 (`INFOCH@0x1015`..`0x1038` with CFINIT `G[0xecbb5]`, `@0x15d0`..`0x15f3` with
  CIINIT `G[0xe6df5]`; `INFOVO@0xd83`..`0xda6` with VIINIT `G[0xdd59d]`).
- `speaker_heard_flags` `G[0xa7ed0 + speaker]`, int[4000], below the prefix and kept in the shared profile: the scenes
  set the cell of the page's speaker `G[0x45fd]` to 1 when it is 0 and `G[0x4600]` is 0, under the same switches as the
  seen flags, and store it (`SC0010@0x17fa0`..`0x17fd6`; 169 scripts). `INFO@0x41b` and `CONFIG4@0x12ff` load them.
  What reads them is not traced; the name is a reading of the writes.

### The extras room (ROOM)

`ROOM` sets `extras_room_active` (`ROOM@0x0`), picks a guide (EUINIT below), runs SETMEMOIR (`ROOM@0xf4`) and runs one
page a pass: 1 `CGMODE`, 2 `HMODE`, 3 `MMODE`, 4 `EXTRA`, 5 `INFO` (`ROOM@0x5a3`..`0x601`). `SETMEMOIR` (called by ROOM,
HMODE and EXTRA) builds the three rooms' lists from the tables below and the engine's record of what has been shown
(`is-catalog-resource-unlocked`): no flag bank holds a CG, a replay or a track.

### CGINIT (the CG gallery)

Leader `G[0xca1d6]`, capacity 3000, stride 3: an entry's first cell is its CG picture. 1224 entries, ids 1 to 1224:
1171 base, 34 from `$1$CGINIT` (1172 to 1205, tab 20: `cg_gallery_tabs` 21, the tab + 1) and 19 from `$2$CGINIT`
(1206 to 1224, tab 21: `cg_gallery_tabs` 22; the `$2$EV0950…` CGs, with thumbnails and no save picture).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0xca1d6]` | 3 | 0..2 | 1224 | `EV0001AAA.AGF`, `EVT0001AAA.AGF`, `EVM…` | `cg_gallery_pictures`: column 0 the CG (`EVnnnn`, 1224); column 1 its thumbnail (`EVTnnnn`, 1224), which CGVIEWER draws at 128 × 72 in its strip (`CGVIEWER@0x1c52`..`0x1c72`) beside column 0 at full size (`@0x104f`, `@0x1085`); column 2 (`EVMnnnn`, 600) the picture SAVE puts in a slot's thumbnail when that CG is on screen (`SAVE@0xc7d`..`0xcba`) |
| `G[0xcc4fe]` | 1 |  | 1224 | 1..12, 21, 22 | `cg_gallery_tabs`: the tab, 1 to 12, 21 for the first append and 22 for the second (77 to 132 entries in a base tab, 34 in 21, 19 in 22); SETMEMOIR files the entry in tab − 1 (`SETMEMOIR@0x5e`) |
| `G[0xcd0b6]` | 1 |  | 1224 | 1..12 | `cg_gallery_pages`: the page in the tab (`SETMEMOIR@0x6c`) |
| `G[0xcdc6e]` | 1 |  | 1224 | 1..27 | `cg_gallery_slots`: the place on the page (`SETMEMOIR@0x50`, `@0x81`); 146 pages hold 1 to 27 entries, no two in one place |
| `G[0xce826]` | 1 |  | 14 | 12..458, 12 distinct | `cg_view_offset_x`: for a CG larger than the screen, CGVIEWER places it at minus this x (`CGVIEWER@0x19ec`..`0x1a12`) |
| `G[0xcf3de]` | 1 |  | 14 | 4..648, 12 distinct | `cg_view_offset_y`: the same for y (`CGVIEWER@0x19ff`) |
| `G[0xcff96]` | 1 |  | 155 | `CI0043A.AGF` …, 31 distinct | `cg_gallery_alt_unlocks`: a second picture (a `CI` picture) that unlocks the entry when the CG itself has not been shown (`SETMEMOIR@0xaf`..`0xe9`) |

The arrays lie 3000 apart (9000 for the first); the block ends right before `cg_tab_sheets` `G[0xd0b4e]`, 40 cells,
and the lists SETMEMOIR fills follow it. SETMEMOIR goes through ids 1 to 2999 (`SETMEMOIR@0x33`..`0x162`): for an entry
with a place, it puts the id in `cg_gallery_grid` `G[0xd0b79 + 1200 × (tab − 1) + 100 × (page − 1) + place − 1]` when the
CG or its alternative has been shown and −1 when not, counts the shown ones in `cg_page_seen_counts`
`G[0xdc6f9 + 12 × (tab − 1) + page − 1]` and all in `cg_page_entry_counts` `G[0xdc8d9 + …]`, and the totals in
`cg_seen_count` `G[0xd0b77]` and `cg_entry_count` `G[0xd0b78]`, with `cg_seen_percent` `G[0xd0b76]` = seen × 100 /
total. CGMODE shows a tab for each sheet that is set (`CGMODE@0xba7`..`0xbc1`, tabs 0 to 39), a page of the tab for
each page with entries (`CGMODE@0xbfa`), opens a page only when one of its entries has been shown (`CGMODE@0x928`), and
draws the three counts (`CGMODE@0xee9`..`0xf18`).

### SPINIT (scene replays)

Leader `G[0xdcabb]`, capacity 240, group 6: an entry is `6 × page + slot`, 40 pages of 6 (`HMODE@0x907`, `SETMEMOIR@0x1a4`..`0x1c8`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0xdcabb]` | 1 |  | 45 | `SP0104.BIN` …, `OP.MPG`, `ED.MPG` | `replay_entries`: what the entry plays, a replay script or a movie |
| `G[0xdcbab]` | 1 |  | 45 | 1..2 (2 × 43, 1 × 2) | `replay_kinds`: 2 runs the entry as a scene (`call-script`, `HMODE@0xd77`..`0xd82`, with `scene_run_mode` −1 for the setup and 0 for the call), 1 plays it as a movie (`play-modal-movie-to-surface`, `HMODE@0xfe4`..`0xfef`) (`HMODE@0x930`..`0x94f`) |

The base table fills pages 0 to 6 (6 slots each) and page 30 (the two movies, slots 180 and 181); `$1$SPINIT` page 10
slot 0 (`$1$SP6012`). `$2$SPINIT` is empty: the second append adds no replay. SETMEMOIR sets `replay_seen_flags`
`G[0xdccc6 + entry]` for each entry the catalog marks seen and counts them in `replay_seen_count` `G[0xdccc4]`, all in
`replay_entry_count` `G[0xdccc5]`, and `replay_seen_percent` `G[0xdccc3]` (`SETMEMOIR@0x17a`..`0x22a`); HMODE offers a
slot only when its flag is set (`HMODE@0x907`..`0x92f`). `replay_page_sheets` `G[0xdcc9b + page]` holds the pages'
pictures: HMODE shows a page for each one set (`HMODE@0xa2a`..`0xa44`).

### MUINIT (the music room)

Leader `G[0xdcdb6]`, capacity 100. 37 tracks, ids 1 to 37; `$1$MUINIT` and `$2$MUINIT` write nothing.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0xdcdb6]` | 1 |  | 37 | 2..9311, 36 distinct | `music_unlock_resources`: what the catalog must mark seen for the track (`SETMEMOIR@0x262`..`0x277`): the track's `BGMnnn.OGG`, or the script that plays the song (`ED.BIN` for tracks 1 and 37, `OP.BIN` for 2) |
| `G[0xdce1a]` | 1 |  | 37 | 2..51, 37 distinct | `music_bgm_numbers`: the BGM number `play-bgm` plays (`MMODE@0x670`..`0x677`, `@0x718`, `@0x785`) |
| `GS[0x2c25]` | 1 |  | 37 | 『神託のConductor』 / 『神託のConductor』 Game size / 『導かれし者たちへの前奏曲』 | `music_titles`: the title. No script reads it by a base |

SETMEMOIR lists the unlocked tracks in `music_unlocked_tracks` `G[0xdce81 + k]` (the track id, or 0 for a locked one,
in id order) and counts them in `music_unlocked_count` `G[0xdce7f]`, all in `music_track_count` `G[0xdce80]`, and
`music_unlocked_percent` `G[0xdce7e]` (`SETMEMOIR@0x231`..`0x2ae`); MMODE plays from the list (`MMODE@0x669`).

### EXINIT (the extras)

Three arrays of capacity 100 after MUINIT's list, two entries: id 1 (`EXINIT@0x0`..`0xa`) and id 2, the second
append's (`$2$EXINIT@0x0`..`0xa`; `$1$EXINIT` is empty):

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0xdcee5]` | 1 |  | 2 | 10, 20 | Not read: no script reads it by a base |
| `G[0xdcf49]` | 1 |  | 2 | `EX0001.BIN`, `$2$EX0002.BIN` | `extra_scripts`: the extra's script; EXTRA lists every id with one (`EXTRA@0xa02`) and runs it with `scene_run_mode` 0 (`EXTRA@0xd40`..`0xd4c`) |
| `G[0xdcfad]` | 1 |  | 2 | `EXT0001.AGF`, `$2$EXT0002.AGF` | `extra_thumbnails`: the picture EXTRA shows for it (`EXTRA@0x1267`..`0x128a`) |

What unlocks an extra is not read: EXTRA tests no catalog entry or flag for it.

### EUINIT (the EU-ROOM's guide lines)

Capacity 10 guides, ids 1 to 3, and pages 1 to 6 for each (`ROOM@0x5`..`0xb4`, `label_60a`, `label_6e1`):

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0xdd011]` | 1 |  | 3 | 39, 40, 40 | `room_guide_character_ids`: the guide's character, whose voice setting gives the voice's mute switch and the text colour (`ROOM@0x61c`..`0x68b`, `@0x83e`..`0x8be`) |
| `G[0xdd01b]` | 1 |  | 3 | 50, 40, 10 | `room_guide_weights`: ROOM picks a guide at random by these weights (`random-modulo`, `ROOM@0x22`..`0xb4`) |
| `G[0xdd025]` | 10 | 1..6 | 3 | `CS0039AAA.AGF` …, 12 distinct | `room_guide_pictures`: the guide's picture on page k, 1 the greeting and 2 to 6 the five rooms (`ROOM@0x760`..`0x7a7`) |
| `G[0xdd089]` | 10 | 1..6 | 3 | `EUA0074.OGG` …, 12 distinct | `room_guide_voices`: the voice played on page k (`ROOM@0x60a`, `@0x6a6`..`0x6b1`) |
| `GS[0x2c89]` | 30 | 3..20 | 3 | ＥＵ－ＲＯＯＭへ / ……いらっしゃい。 / ……暑い。 | `room_guide_lines`: three lines a page, `GS[0x2c89 + 30 × guide + 3 × page + line]` (`ROOM@0x7b8`..`0x917`) |

Page k is the room page + 1: ROOM sets it to 1 on arrival and to 1 + the page the cursor is on (`ROOM@0xb7`, `@0x599`).
The block ends right before BIINIT's first array.

### BIINIT (the battle topics)

Capacity 100, 34 topics, ids 1 to 34; `$1$BIINIT` and `$2$BIINIT` write nothing.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0xdd0ed]` | 1 |  | 34 | 10, 20, 30 … (1..330, 34 distinct) | `battle_info_sort_keys`: INFOBA lists the topics in this order (`sort-indices-by-key-sum`, `INFOBA@0x9e0`) |
| `GS[0x2db5]` | 1 |  | 34 | ユニットの移動 / 近接攻撃 / クエスト報酬 | `battle_info_names`: the topic's name; a topic with a name is listed (`INFOBA@0xa12`..`0xa33`, `@0xd44`) |
| `G[0xdd151]` | 1 |  | 34 | `BI001.AGF` … `BI034.AGF` | `battle_info_pictures`: the page INFOBA shows for it (`INFOBA@0xdec`) |

INFO runs INFOBA (`INFO@0x66`). Every topic is listed; no flag gates one.

### TUINIT (tutorials)

Leader `G[0x188c33]`, capacity 100. 27 tutorials, ids 1 to 27; `$1$TUINIT` and `$2$TUINIT` write nothing.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x188c33]` | 1 |  | 27 | 1..3 (1 × 17, 2 × 7, 3 × 3) | `tutorial_kinds`: TUTORIAL shows nothing for kind 0, or when bit kind − 1 of `tutorial_kinds_off` is set (`TUTORIAL@0x26`..`0x50`) |
| `G[0x188c97]` | 1 |  | 27 | `TU001.AGF`, `TU002.AGF` … (one `TS001B.AGF`), 27 distinct | `tutorial_screens`: the full-screen picture (`TUTORIAL@0x5f`..`0x74`) |
| `G[0x188cfb]` | 3 | 0..1 | 18 | `TS001A.AGF` … `TS001D.AGF` | `tutorial_part_pictures`: up to three animated parts drawn over it (`TUTORIAL@0xbd`..`0xe8`) |
| `G[0x188e27]` | 3 |  | 0 |  | Not written: a part's colour (`gfx-draw-color`, `TUTORIAL@0x199`) |
| `G[0x188f53]` | 3 | 0..1 | 18 | 80, 100 | `tutorial_part_widths` (`TUTORIAL@0x104`, `@0x130`) |
| `G[0x18907f]` | 3 | 0..1 | 18 | 80, 100 | `tutorial_part_heights` (`TUTORIAL@0x10f`) |
| `G[0x1891ab]` | 3 | 0..1 | 18 | 1, 6 | `tutorial_part_columns`: the frames a row of the part's sheet (`animate-gfx-srcrect-loop`, `TUTORIAL@0x177`..`0x182`) |
| `G[0x1892d7]` | 3 | 0..1 | 18 | 1, 6 | Not read: no script reads it (by its values, the sheet's rows) |
| `G[0x189403]` | 3 | 0..1 | 18 | 6 | `tutorial_part_frames`: the frame count (`TUTORIAL@0x15a`, `@0x16c`) |
| `G[0x18952f]` | 3 | 0..1 | 18 | 480 | `tutorial_part_loop_times`: the loop's length in ms, divided by the frames for a frame's time (`TUTORIAL@0x14f`..`0x165`) |
| `G[0x18965b]` | 3 | 0..1 | 18 | 86..1184 | `tutorial_part_x` (`TUTORIAL@0x11a`) |
| `G[0x189787]` | 3 | 0..1 | 18 | 48..612 | `tutorial_part_y` (`TUTORIAL@0x125`) |

The stride-3 arrays lie 300 apart. Ten scenes call TUTORIAL with `tutorial_current` `G[0x188bce]` set to the id
(`SC0500@0xe7e`..`0xe84`; SC0500, SC0510, SC1300, SC1500, SC2010, SC3010, SC3500, SC3510, SC4500, SC5000; ids 1 to 7, 9 to
14 and 17 to 27 are named so). TUTORIAL marks nothing shown: a scene shows its tutorial when the scene plays. No title
array is written, and no screen lists the tutorials.

### What is saved

- **Saved:** the mode loop's cells `system_mode`, `system_next_mode`, `system_base_mode`; `current_scene_id`,
  `current_scene_script_id`, `scjump_context_id`, `scene_over_map`; the chapter's `chapter_number`, `chapter_label` and
  `chapter_title` (the two strings lie below `GS[0x35a]`); `town_site_scenes` and `town_site_scene_marks`, which context 4
  rebuilds; `scene_played_flags` with the event flags; `tutorial_current`; and `scene_seen_flags` and
  `speaker_heard_flags`, which are also kept in the shared profile, so they outlive a playthrough.
- **Not saved:** every table array (SCINIT, CGINIT, SPINIT, MUINIT, EXINIT, EUINIT, BIINIT, TUINIT, the sheets) and the
  lists SETMEMOIR builds, above both prefixes and rebuilt at every boot and load, so a change to them reaches old
  saves; `scjump_chain_pending` and the visit list (`scjump_listed_scenes`, its keys and count; context 3 rebuilds
  it); the run switches `scene_run_mode`, `debug_play_active`, `extras_room_active`. What the rooms show rests on the
  engine's record of shown resources, not on a global.

## Characters, voices, fates and the books

Six tables describe the people of the game and what its books show. INIT2 calls them in this order: CNINIT
`INIT2@0x3`, CVINIT `@0x33`, VIINIT `@0x39`, CIINIT `@0x3c`, CFINIT `@0x3f` and FTINIT `@0x42`. `$1$AUTORUN` and
`$2$AUTORUN` then call their fragments at the same offsets. `$1$VIINIT` is a bare `exit`, and of the second append's
only `$2$CNINIT` writes anything. Checked against the executed image, no fragment writes a cell a layer before it
writes:

- `$1$CNINIT`, `$1$CIINIT` and `$1$FTINIT` only add records, and so does `$2$CNINIT`: the four BugBug issues that
  fight on its stages, 2701 ＢｕｇＢｕｇ２５０号, 2702 ＢｕｇＢｕｇその他, 2703 ＢｕｇＢｕｇ創刊号 and 2704 ガラスの壁.
- `$1$CVINIT` adds setting 43 カーリアン and character 61's setting.
- `$1$CFINIT` adds character 61's two forms and a ninth form, タオル, to character 1, in a column the base leaves
  empty (`$1$CFINIT@0x0`).

| table | records | ids | capacity | leader | `$1$` adds | `$2$` adds |
|---|---|---|---|---|---|---|
| CNINIT (characters) | 352 (326 + 22 + 4) | 1..3352 | 4000 | `G[0x18a854]` | 22 ids: 61 カーリアン, 357..359, 511, 558..560, 755, 1153, 1450..1453, 1552, 1764, 2152, 3280..3283, 3352 | 4 ids: 2701..2704 |
| CVINIT (voice settings) | 44 (43 + 1) | 0..43 | 4000 | `G[0x1898b3]` | setting 43; character 61's setting | none |
| VIINIT (the glossary) | 76 | 1..205 | 1000 | `G[0xdd1b5]` | none | none |
| CIINIT (人物 profiles) | 45 (44 + 1) | 1..61 | 1000 | `G[0xe4acd]` | id 61 | none |
| CFINIT (character forms) | 50 characters, 137 forms (134 + 3) | 1..85 | 1000 | `GS[0x7c39]`, 20 per id | forms of 1 and 61 | none |
| FTINIT (fates, 運命) | 97 (88 + 9) | 1..542 | 1000 | `G[0x184196]` | 9 ids: 70, 71, 195, 196, 270, 271, 390..392 | none |

Every array of these tables lies above the saved prefix (`G[0xb3e48]`, `GS[0x35a]`), so none of it is saved: INIT2
writes them again after a load restores the save. What a character carries is kept in separate arrays below the
prefix, keyed by character id 0..99, listed in "What is saved" below.

The six tables share one block of each bank, one capacity after another:

- **Integers, capacity 1000.** VIINIT `G[0xdd1b5]` to `G[0xe4acc]`, CIINIT to `G[0xecbb4]`, CFINIT to `G[0x184194]`.
  Then one cell, `G[0x184195]`, that no script writes or reads. Then FTINIT from `G[0x184196]` to `G[0x188bcd]`.
  `G[0x188bce]` after it is TUTORIAL's argument (`SC0500@0xe7e`; `TUTORIAL@0x26`), then TUINIT's arrays ("Scenes and
  screens").
- **Integers, capacity 4000.** CVINIT's name colours `G[0x1898b3]`, one cell `G[0x18a853]`, CNINIT's leader
  `G[0x18a854]`, CVINIT's other five arrays `G[0x18b7f4]` to `G[0x1915b3]`, the argument cell `G[0x1915b4]`, and
  CNINIT's other arrays from `G[0x1915b5]` to `G[0x1f10f4]`. `G[0x1f10f5]` after them is GRINIT's argument
  (`SETUN@0x59e`).
- **Strings.** VIINIT `GS[0x2e19]`, CIINIT `GS[0x5911]`, CFINIT `GS[0x7c39]`, FTINIT `GS[0xca59]` and `GS[0xce41]`
  (capacity 1000). Then, at capacity 4000, CNINIT's name forms `GS[0xd229]`, CVINIT's labels `GS[0x110a9]`, and CNINIT's
  other strings to `GS[0x18da8]`. SKINIT's strings start at `GS[0x18db4]`.

Every base agrees with its neighbours modulo the capacity. The exception is FTINIT, which sits one cell past CFINIT
across `G[0x184195]` (653 against 654 modulo 1000).

With the trial leaders, VIINIT, CIINIT and FTINIT lay out with 0 cells outside their arrays. Three tables need
declared arrays:

- **CNINIT:** without one, the single-cell `G[0x1c80b5]` is left with its 49 cells outside every array.
- **CVINIT:** the character-keyed `G[0x18b7f4]` falls into two pieces off the grid.
- **CFINIT:** the form conditions `G[0xecbb5]` are left with their 9 cells outside, and the gallery `G[0x105255]` is
  read with stride 300. CFINIT's leader is its form names, 20 a character.

With `arrays=` (`people-leaders.txt`), every table lays out with 0 cells outside its arrays and no write ahead of a
record.

### CNINIT (characters)

Leader `G[0x18a854]`, capacity 4000. The record is the character id. `CNINIT@0x0` writes character 1's base character
`G[0x18a855] = 1` first. It then writes the name forms `GS[0xd22d]`, `GS[0xd22e]` (`@0x5`, `@0xa`), the full name
`GS[0x14f2a]` (`@0xf`), the name `GS[0x13f8a]` (`@0x14`), the sort key (`@0x19`) and the sex (`@0x1e`). The id ranges:

- **1..108:** the story characters and named people: 1 エルバラード, 2 ラヴィリエ, 3 ミストリア, 11 ネコル …, 61
  カーリアン, and 81..85 and 99..108.
- **200 and up:** the monsters, in families by the hundred: 200 野盗, 400 獣人, 1000 水精, 1001 ウンディーネ,
  2001 サンダードラゴン.

A story character met as an enemy has its own id and names the person in its base character (551 → 11). The tool
reports no write ahead of a record.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x18a854]` | 1 |  | 352 | 1..3352, 295 distinct | The base character: its own id for most. 57 point elsewhere: ニック 4, 6, 7 → 5; 81 ノエリア（竜化） → 22; enemy forms 551..555 → 11..19. The page reads the voice setting through it, `G[0x18b7f4][G[0x18a854][speaker]]` (`SC0000@0xec4`..`0xee7`; RESULT `@0xdf`). SETUN uses it for a character below 100: the unit's costume `G[0x99f70]` = the saved `G[0xa6ecc][base]` (`SETUN@0xabb`). 192 scripts read it. |
| `G[0x1915b5]` | 1 |  | 330 | 1 | Listed in the 図鑑's unit book. INFO counts these characters, and those of them the saved `G[0xac520]` marks as met (`INFO@0x108`..`0x148`). INFOUN lists them (`INFOUN@0xa56`). |
| `G[0x192555]` | 1 |  | 352 | 10..33510, 342 distinct | The sort key. DEAL (`@0xa`), INFOUN (`@0xa24`, sort-indices-by-key-sum over 4000), FELLOW (`@0xa42`) and ORGANIZE (`@0x1066`) sort by it. |
| `G[0x1934f5]` | 1 |  | 352 | 1×123, 2×116, 3×113 | The sex. A speaker with no voice setting speaks with setting 2 一般女性 when it is 2, else setting 1 一般男性 (`SC0000@0xeef`..`0xf0c`). DRAWUNPARAM draws a mark for 1 and 2 only (`DRAWUNPARAM@0x6ce`). 188 scripts read it. |
| `G[0x194495]` | 1 |  | 24 | 1..17 | The faith. On 24 story characters (2..53). Each value names AFINIT's god `GS[0x1bc94 + v − 1]` (バリハルト 1 … 神の戒土 17), and every one agrees with the profile's 「信仰：」 line, CIINIT line 1 (ラヴィリエ 1 バリハルト, ミストリア 5 ルク・クヴァルナ). No script reads it. |
| `G[0x195435]` | 1 |  | 345 | 1..15 | The race. AFINIT's names `GS[0x1bcf8 + race − 1]` agree: 人間 1 … 精霊 5, 魔族 7, 幻獣 9 … 一般 15 (ニック 9, ウンディーネ 5, ゲネラル＝パウゼ 7). DRAWUNPARAM draws its icon (`@0x662`). FIELD applies a kind-9 skill to a unit when SKINIT's `G[0x1fd63c][skill]` equals this race, or `G[0x1fc69c][skill]` equals the character (`FIELD@0x955c`). |
| `G[0x1963d5]` | 1 |  | 344 | 1×124, 2×64, 3×84, 4×72 | The element: AFINIT's names `GS[0x1bc89 + v]` are 無 0, 地 1, 水 2, 風 3, 火 4. SETUN copies it to the unit's `G[0x99480]` (`SETUN@0xe03`), and DRAWUNPARAM draws it (`@0x627`). CALCDAMAGE uses the attacker's when the skill has no element, SKINIT `G[0x20a15c]` (`CALCDAMAGE@0x701`). EDUCATE (`@0x101c`), FELLOW (`@0x1210`) and INFOUN (`@0x12d9`) read it too. |
| `G[0x197375]` | 1 |  | 9 | 1×8, 2×1 | A link to `G[0x198315]`'s character: ニック 5..7 (to 1), the shikigami and the 浸食者 82..85 (to 17 or 23), 81 ノエリア（竜化） (2, to 22) and 2352 (to 2351). With 1: UNITECH copies the linked one's level (`UNITECH@0x1ed`); FIELD credits the linked character with a kill (`FIELD@0xb18f`); GAMESTART takes the higher of the two levels (`GAMESTART@0x803`..`0x847`). With 2: a defeat also marks the linked character defeated (`DEFEATCH@0x3d1`..`0x3ed`). ORGANIZE reads it 13 times; ADDMEDAL, RETREATUN and INIT2 (`@0x34c`) read it too. |
| `G[0x198315]` | 1 |  | 9 | 1, 17, 22, 23, 2351 | The linked character. |
| `G[0x1992b5]` | 1 |  | 4 | 17, 23 | An owner, on 82..85: 17 ツムギ owns the shikigami 82 and 83, 23 メザルボ the 浸食者 84 and 85. When a character joins, UNITECH also joins a linked character this names as its owner, when a skill the joining character holds names it (`G[0x1fc69c]`, for skills in the saved `G[0xa6f30]`; `UNITECH@0x539`..`0x547`). |
| `G[0x19a255]` | 1 |  | 27 | 1 | A large unit, on 27 big monsters: the dragons, greater demons, ガリニスの守護樹, 魔神ウァピュラ. It also covers the six hexes around its own (FIELD `@0x213a` with the neighbour offsets `G[0x376299]`, `G[0x3762a5]` and the map `G[0x959c2]`; `CHECKSTAY@0x43`). FIELD reads it 48 times. |
| `G[0x19b1f5]` | 1 |  | 331 | 2..50, 42 distinct | The base level. UNITECH sets the saved level `G[0xa6cd8]` from it while that is 0 (`UNITECH@0x39`). SETUN sets the unit's level `G[0x98abc]` from it (`SETUN@0x159`); a named character's unit later takes the saved level (`SETUN@0x79d`). GAMESTART rejoins a carried-over character only when this is not 0 (`GAMESTART@0x7e7`). |
| `G[0x19c195]` | 6 | 0..5 | 331 | 1..2 | Six terrain aptitudes, copied to the unit's `G[0x98b52][6]` (`SETUN@0xd`) and clamped to 0..2 (`SETUN@0xd96`). MVSEEK reads the unit's at the terrain kind of the hex, `G[0x35c088][tile] − 1`: 0 blocks the step, otherwise the step costs 3 − aptitude (`MVSEEK@0x51d`..`0x586`); FIELD does the same for a defender (`FIELD@0x66d1`). DRAWUNPARAM draws six icons by value (`@0x757`). The columns are SKINIT's terrain adaptations' (0 空, 1 地上, 2 水, 3 雪, 4 溶岩, 5 荒地, `skill_terrain_adaptations`), which SETUN adds to the unit's column by column (`SETUN@0x88d`..`0x8ae`), as GRINIT's gains are (`SETUN@0x638`..`0x659`). |
| `G[0x1a1f55]` | 10 | 0..9 | 331 | 0..999, 125 distinct | Ten stats, copied to the unit's `G[0x98c7e][10]` (`SETUN@0x34`); columns below. Character 1's are {3, 2, 4, 30, 6, 1, 7, 2, 10, 0}; 3001's {3, 9, 2, 500, 30, 25, 45, 30, 40, 0}. |
| `G[0x1abb95]` | 3 | 0..2 | 27 | 1..4 | On the 27 party characters: the counts of skill slots of kinds 2, 3 and 4; slot 0 is always kind 1. UNITECH builds the slot kinds `G[0x37a52d][9]` from them (`UNITECH@0x29d`..`0x317`); EQUIP reads them (`@0xe97`). |
| `G[0x1aea75]` | 9 | 0..8 | 331 | SKINIT ids 11..3725, 554 distinct | The innate skills. SETUN packs them into the unit's `G[0x98e72][10]` (`SETUN@0x92`). At a join UNITECH puts them into the saved slots `G[0xa57c0][ch][9]` by the slot kind SKINIT gives, `G[0x1f499c]` (kind 5 fits any slot), and takes the costume `G[0xa6ecc]` from one with `G[0x1f787c] > 0` (`UNITECH@0x337`). It then runs ADDMEDAL on each, with `G[0x1f1aba]` = the skill and `G[0x1f1abb]` = 1 (`UNITECH@0x4a5`). INFOUN (`@0xc6d`) and ADDMEDAL (`@0x170`) read it too. |
| `G[0x1b7715]` | 1 |  | 296 | 1..80, 22 distinct | An enemy's battle routine, an RTINIT record (ids 200 and up). FIELD puts it into the unit's `G[0x99548]` unless the map object gives one, `G[0x360518]` (`FIELD@0x36c1`). MVRTN runs it as `G[0x239c1c]`, a row of `G[0x239c1e][routine][50]` (`MVRTN@0xc3`). |
| `G[0x1b86b5]` | 1 |  | 274 | 1..9 | Points an enemy leaves on its hex when defeated. FIELD adds them to the hex's cell `G[0x95ba6][y][x]` (`FIELD@0xb147`..`0xb15d`) and draws the cell's mark (`label_decb`). When a unit of side s is on the hex, FIELD adds the cell to the side's pool `G[0x9a200][s]`, at most `G[0x9a205][s]`, and empties it (`FIELD@0x8485`..`0x84df`, `@0x14044`..`0x140bc`). That the pool pays for actions is from stat column 9. |
| `G[0x1b9655]` | 1 |  | 47 | 1416..2571, 44 distinct | A medal, a SKINIT id, that an enemy (ids 356..3351) gives when defeated: FIELD adds it to the battle's drop list `L[0xc70b]` (`FIELD@0xb1a9`..`0xb1ca`) and later runs GETMEDAL on each, with `G[0x1f1aba]` = the medal and `G[0x1f1abb]` = 1 (`FIELD@0xb8ab`..`0xb8bc`). |
| `G[0x1ba5f5]` | 4 | 0..3 | 62 | 1..5 | Four amounts an enemy (ids 353..3352) gives its killer. FIELD adds them to the killer's saved `G[0xa4a78][ch][4]`, kept within 0..999 (`FIELD@0xb1ee`..`0xb27d`), then counts the kill in `G[0xa6d3c][ch]` (`FIELD@0xb285`). DRAWUNPARAM draws the saved four for a party character and these four for an enemy (`@0xea5`, `@0xeb8`). The four are board points by cell kind, attack, magic, hit and evasion (`character_board_points`). |
| `G[0x1be475]` | 3 | 0..2 | 345 | pictures | The field pictures, copied to the unit's `G[0x99fa2][3]` (`SETUN@0xe5`). FIELD draws column 0, the unit on the map (`FIELD@0x4608`; `SETMAPTEX@0x16b`), and column 1 on element 0x15e (`FIELD@0x1339c`). EQUIP (`@0x1d2b`), SETTOWNTEX (`@0x181`) and STACKMEDAL (`@0x7c5`) read column 2. |
| `G[0x1c1355]` | 7 | 0..6 | 341 | pictures | Seven more pictures, copied to the unit's `G[0x9a038][7]` (`SETUN@0x10c`). Their readers: column 0 FIELD (`@0x10f57`); 1 EDUCATE (`@0xf37`), ENROLL (`@0x1bb4`), EQUIP, FELLOW, STACKMEDAL; 2 SHOP (`@0x13f8`), FIELD (`@0x1231c`), ORGANIZE (`@0x1ef9`); 3 EQUIP, STACKMEDAL; 4 ENROLL (`@0x1d7e`); 5 DEFEATCH (`@0x0`), DEBUGAM, DEBUGFIELD; 6 FIELD (`@0x14a74`). |
| `G[0x1c80b5]` | 1 |  | 49 | pictures | A picture on ids 1..85, copied to the unit's `G[0x9a196]` (`SETUN@0x13a`); BRIEF (`@0x6da`) and SELSTAGE (`@0x1408`) draw it. |
| `G[0x1c9055]` | 1 |  | 27 | pictures | A picture of the 27 party characters, copied to the unit's `G[0x9a1c8]` (`SETUN@0x14d`). EDUCATE draws it on element 0x66 (`EDUCATE@0xfc5`). |
| `G[0x1c9ff5]` | 40 | 1..20 | 261 | voice clips, 1276 distinct | Battle voices by situation, the column in `G[0xb3e6c]`. FIELD plays column 4 (`FIELD@0x21df`) and RESULT 7 + `G[0x96942]` (`RESULT@0x39`). The voice setting is chosen as the ADV page chooses it, for the speaker `G[0xb8d00]` (`RESULT@0xc4`..). A voice is skipped when the unit's costume skill `G[0xb8d01]` has SKINIT's `G[0x1f881c]` set. FIELD reads it 16 times; DEFEATCH and ENROLL read it too. |
| `GS[0xd229]` | 4 | 0..3 | 123 | エルバラード / ラヴィリエ / 赤い髪の女性 | The speaker's name forms. Form 0 is the name; forms 1..3 are what the page calls the speaker before it knows the name (ラヴィリエ's form 1 is 「赤い髪の女性」). Many enemies hold notes such as 「※ボス用」. The page draws column `G[0x4600]` (`CONFIG@0x6ee`); HISTORY draws it too (`@0x13aa`). 171 scripts read it. |
| `GS[0x13f89]` | 1 |  | 352 | エルバラード / ラヴィリエ / ミストリア | The name, as the lists and screens draw it: DRAWUNPARAM (`@0xf36`), EQUIP (`@0x1dbd`), FELLOW (`@0x1267`), INFOUN (`@0x15a4`), ORGANIZE (`@0x20af`). |
| `GS[0x14f29]` | 1 |  | 352 | エルバラード / ラヴィリエ / ミストリア | The full name. It differs from the name on four ids, for example 40 「ブラックエウシュリーちゃん」 against 「Ｂエウシュリーちゃん」, or 81 「ノエリア（竜化）」. EDUCATE (`@0x1144`) and ENROLL (`@0x1e25`) draw it. |
| `GS[0x15ec9]` | 3 | 0..2 | 331 | 優れている / 集団で襲い掛かってくる / … | Three description lines (`DRAWUNPARAM@0xf74`). |

SETUN copies the stat columns to the unit's cells (`SETUN@0xe0f`..`0xee8`). DRAWUNPARAM draws the level, columns 3
and 5 as "current / max", then columns 8, 9, 6, 7, 4, 0, 1 and 2 (`DRAWUNPARAM@0xca2`..`0xe19`). No label beside them
names them, but they are the columns of SKINIT's `skill_stat_modifiers`, which the passives 2311..2401 name and SETUN
adds to the unit's ten column by column (`SETUN@0x828`..`0x86d`), as it does GRINIT's gains (`SETUN@0x672`..`0x6a1`):
0 move (移動), 1 jump (跳躍), 2 search (探索), 3 max HP, 4 hit (命中), 5 max evasion (回避), 6 attack, 7 magic, 8 divine
power capacity (神力容量), 9 sortie cost (出撃コスト). A completed board cell adds its gain to column 6, 7, 4 or 5 by its
kind 1 to 4 (`SETUN@0x354`..`0x42e`). Their consumers agree:

| column | unit copy | read by | reading |
|---|---|---|---|
| 0 | `G[0x993ea]` | MVSEEK, SETROUTE, RTN_M051..062 | Move: read by the route search. |
| 1 | `G[0x9941c]` | MVSEEK, SETROUTE | Jump: read by the route search too. |
| 2 | `G[0x9944e]` | SETPASS (`@0x2b`) | SETPASS writes 1 + it into the pass grid for a side-1 unit, 2 for others (`SETPASS@0x0`..`0x7b`). |
| 3 | max `G[0x9928c]`, current `G[0x9925a]` | SETSSDAMAGE, SETSSABSORB, SKACT, the RTN routines | HP, by its readers: the damage and absorb scripts and the routines read the current value. |
| 4 |  | CALCDAMAGE `@0x51e`, `@0x63b`; FELLOW, STATUS | Added to the skill's column 4 (`G[0x211e5c]`) and held against the defender's current gauge of column 5: hit against evasion. |
| 5 | max `G[0x992f0]`, current `G[0x992be]` | CALCDAMAGE, SETSSDAMAGE | Evasion, a gauge with a maximum and a current value. |
| 6 | `G[0x99322]` | CALCDAMAGE `@0x691`, FELLOW, STATUS | The damage stat for a skill of kind other than 3. |
| 7 | `G[0x99354]` | CALCDAMAGE `@0x675`, FELLOW, STATUS | The damage stat for a skill of kind 3 (`G[0x1f593c] == 3`). |
| 8 |  | SALLYUN `@0x2d`, RETREATUN `@0x216`, FIELD `@0x117de` | Added to the side's pool cap `G[0x9a205][side]`, at most 40, when the unit sallies (`SALLYUN@0x2d`..`0x69`). When a unit retreats, RETREATUN sums the cap again over the units left and clamps the pool to it (`RETREATUN@0x1bc`..`0x2a1`). |
| 9 | `G[0x99386]` | FIELD `@0x724`, `@0x20a6` | Taken off the side's pool `G[0x9a200][side]` when the unit acts: an action cost. |

At a sally SETUN adds the saved training points `G[0xa6da0][ch][3]`, divided by the divisors `G[0x37a508..0x37a50a]`
that INIT2 fills (`INIT2@0x22c`), to columns 3, 6 and 7 of a party member (`SETUN@0xc0f`..`0xc95`).

Readings of the record:

- **SETUN builds a unit from the record on every call.** It copies the element, terrain aptitudes, stats, skills and
  pictures into the 50-slot unit roster at `G[0x988c8]`..`G[0x9a20f]`, which is saved. So a patch of those fields
  reaches a joined character's unit the next time SETUN rebuilds it.
- **The costume replaces the pictures.** When the unit's costume skill `G[0x99f70]` is set, SETUN takes the pictures
  from SKINIT's arrays `G[0x22a4fc][3]`, `G[0x22d3dc][7]`, `G[0x23413c]` and `G[0x2350dc]` instead
  (`SETUN@0xaf6`..`0xbe7`). EDUCATE and ENROLL do the same.
- **A join copies the start once.** UNITECH copies the base level and the innate skills into the saved state at a
  character's first join (`UNITECH@0x1`, `@0x39`, `@0x337`). A patch of those fields reaches only characters not yet
  joined.
- **INFOUN builds a scratch unit.** It builds one from the record as SETUN does (`INFOUN@0xdb3`..`0xf20`), and opens a
  book entry only once `G[0xac520][ch]` is set (`INFOUN@0x909`).
- **`G[0x1915b4]` is the character the party scripts act on.** It lies inside the table's block but is a work cell:
  SETUN, UNITECH, INFOUN, ENROLL, EQUIP, STACKMEDAL, EDUCATE and GAMESTART (`@0x7b2`) set or read it. The 0..99 loops
  over it (`lt G[0x1915b4] 0x64`) show that the saved per-character arrays hold ids 0..99.

### CVINIT (voice settings)

Leader `G[0x1898b3]`, capacity 4000. The record is the voice setting: 0 ナレーション, 1 一般男性, 2 一般女性, 3 エルバラード,
and so on to 43 カーリアン (`$1$CVINIT`). CVINIT writes setting 0's name colour first (`CVINIT@0x0`), then its order
(`@0x5`), its labels (`@0xa`, `@0xf`), sample voice (`@0x14`) and pictures (`@0x19`, `@0x1e`). From setting 3 it also
writes the setting's character and the character's setting (`CVINIT@0x82`, `@0x87`: setting 3 ↔ character 1). That
second array is keyed by character id, not by setting. It belongs to the character table; the leader declares it with
`arrays=`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x1898b3]` | 1 |  | 44 | 11135..13639969 | The default name colour: 0x3a3a3a for narration. INITCONFIG4 copies it into `G[0x4f5c]`, writing −1 where it is 0 (`INITCONFIG4@0x2c`..`0x65`). INIT2 fills a −1 again where CVINIT has a colour (`INIT2@0x28b`..`0x2cf`), so the first append's setting gets one. The 設定 voice page resets a setting to it (`CONFIG4@0xb8e`); CONFIG2 reads it (`@0x1a6b`). |
| `G[0x18b7f4]` | 1 |  | 41 | 3..43 | Keyed by character id 1..61: the character's voice setting, 0 for a character with none (see the page below). |
| `G[0x18c794]` | 1 |  | 41 | 1..61 | The setting's character. The 設定 voice page shows the row's name and picture once that character is heard, `G[0xa7ed0]`, and its column-1 label and picture before (`CONFIG4@0x12e3`..`0x1317`). |
| `G[0x18d734]` | 1 |  | 44 | 30..1000 | The voice page's order: 1000 narration, 980 and 990 the two generic voices, 30, 40 … the characters. CONFIG4 sorts by it (`CONFIG4@0x128c`). |
| `G[0x18e6d4]` | 1 |  | 44 | voice clips | The sample voice the 設定 voice page plays (`CONFIG4@0xd6a`). |
| `G[0x18f674]` | 2 | 0..1 | 44 | pictures | Two pictures, chosen as the labels are: column 0 once heard, column 1 before. The page lists only settings with a column-0 picture (`CONFIG4@0x12be`) and draws the one in play on element 0xc2 (`CONFIG4@0x1671`). |
| `GS[0x110a9]` | 3 | 0..2 | 44 | ナレーション / 一般男性 / エルバラード | Column 0 is the name, column 1 the epithet shown before the character is heard (「故郷を飛び出した研究者」, or ？？？？), and column 2 the voice actor (`CONFIG4@0x1894`, `@0x1b1a`, `@0x1b64`). |

Ids above 0xffffff carry an append's layer in the high byte: 0x1000000 is `$1$`, 0x2000000 `$2$`. CNINIT's and
CFINIT's picture and voice ids are written the same way.

### The ADV page's speaker cells

Each page of the ADV prelude works through these cells. The line template is at `SC0000@0xe13`..`0xf73`, and a spoken
line at `SC0000@0x45df`..`0x4640`:

1. **The page has text.** It sets `G[0x45fe] = 1` (`SC0000@0xe1f`, `@0x45df`).
2. **Speaker, name form and face.** It sets the speaker `G[0x45fd]` (`@0x45e8`), the name form `G[0x4600]`
   (`@0x45ed`) and the face to show `G[0xb3e59]` (`@0x45f2`). A narration line sets the speaker to −1 instead
   (`@0x22a9d`).
3. **The face is resolved.** The scene writes 0xa8 as the face. While it is still 0xa8, the page walks the CAINIT
   chain `G[0x37bea4]`, slot index `G[0xb3e6c]`, which resolves it ("Hook chains"; `@0x4606`..`0x463a`). It then
   shows the face on element 0xd, keeping it in `G[0x4601]`; −1 releases it (`@0x22c75`..`0x22c8f`, `@0x22a83`).
4. **The name.** CONFIG copies the name form `GS[0xd229][speaker][form]` into `GS[0x35a]`, the first string above the
   saved prefix, or ？？？？ when the form is outside 0..3. It sets `G[0x45ff]` to the name's half-width length
   (`CONFIG@0x6d2`..`0x706`) and shows it in text box 2.
5. **History and the heard flag.** The page writes the speaker and the name form into the text history as metadata 2
   and 3 (`@0x22c98`). A page in name form 0 sets the heard flag `G[0xa7ed0][speaker]` and stores it in the shared
   profile, unless a debug flag `G[0x37bfa4..0x37bfa6]` is set (`@0x22ca2`..`0x22d02`).
6. **The voice setting.** It chooses the voice setting into `G[0x18a853]` (`SC0000@0xeae`..`0xf0c`; `CONFIG@0x614`..`0x672`
   and `SC0000@0x22f28` choose it the same way):
   - 0 for narration;
   - else `G[0x18b7f4][G[0x18a854][speaker]]`;
   - else 2 when the character's sex is 2;
   - else 1.

   The page copies it into `G[0xb3ed0]` (`@0xf11`) and sets the voice `G[0xb3e5a]` (`@0xf16`). Both go into the text
   history as metadata 4 and 7 (`@0xf22`, `@0xf2e`).
7. **The voice plays or is muted.** The voice is muted and cleared when the setting's switch `G[0x365c][setting]` is
   not 0, or under skip `G[0xb3e4d]` or read skip `G[0xb3e4e]` (`SC0000@0xf33`..`0xf67`). Otherwise it plays
   (`@0xf73`).

A background voice keeps playing on channel 2 across pages. A scene sets its speaker `G[0x46d4]` and its clip
`G[0x46d5]`, and plays the clip with `schedule-voice-playback-n` unless the setting's switch is set (`$1$SP6012@0xa4f7`
for example). While `G[0x46d5]` is set, a page does not stop channel 2 (`SC0000@0xe56`, `@0x22a6f`). The page clears
both (`SC0000@0xae2`). CALLBACK_LOAD and CONFIG4 choose its setting from `G[0x46d4]` as the page does
(`CALLBACK_LOAD@0x2cf`; `CONFIG4@0xdcf`).

The options:

- **Mute switches.** INITCONFIG4 zeroes `G[0x365c]` and stores the switches in the shared profile (`INITCONFIG4@0x0`,
  `@0x22`).
- **Name colours.** While `G[0x4f5b] = 1`, the text's effect colour is `G[0x4f5c][setting]` when that is 0 or more
  (`CONFIG@0x606`..`0x693`). While it is −1, the effect is white (`CONFIG@0x69b`..`0x6ba`).
- **The voice past the page:** `voice_continues_past_page` `G[0x4f5a]`. While it is 0, a new page stops voice
  channels 0 and 1 (and 2, when no background voice plays; `SC0000@0x22a5b`). While it is not 0, the voice runs on.
  The 設定 label it belongs to is not read.

### VIINIT (the glossary)

Leader `G[0xdd1b5]`, capacity 1000. The record is the entry. INFOVO (tab 4 of the INFO book) lists the entries and
shows one; INFO decides which are open. `VIINIT@0x0` writes entry 1's order `G[0xdd1b6] = 10` first, then its title
(`@0x5`), its first line condition (`@0xa`) and its lines.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0xdd1b5]` | 1 |  | 76 | 10..2050 | The order (`INFOVO@0x85a`, sort-indices-by-key-sum over 1000). |
| `G[0xdd59d]` | 30 | 0..27 | 76 | 1..3461, 32 distinct | Three conditions for each of the 10 lines at 3 × line + k. Each n is the scene-seen flag `G[0xa8e70][n − 1]` of the shared profile, which a scene sets for its number (`SC0000@0xc24`). A line shows when its first condition is 0 or any of its three is set (`INFOVO@0xd09`..`0xdb5`). Line 0's conditions open the entry (`INFO@0x257`..`0x2e6`). Every entry has one on line 0; lines 6..9 have them on 10 to 12 entries. |
| `GS[0x2e19]` | 1 |  | 76 | 【用語】二つの回廊の終わり / 【用語】三神戦争 / 【神名】… | The title, which carries its category in brackets: 【用語】 31, 【神名】 18, 【種族】 14, 【地名】 8, 【情報】 5. The glossary lists an entry that has one (`INFO@0x242`; `INFOVO@0x88c`); a closed entry shows ？？？？ (`INFOVO@0xc03`). |
| `GS[0x3201]` | 10 | 0..9 | 76 | 『ディル＝リフィーナ』 / 『三神戦争（さんじんせんそう）』 / … | The entry's ten lines; line 0 is the heading (`INFOVO@0xdca`). |

INFO rebuilds the open entries into `G[0x37b572]` each time it runs (`INFO@0x220`..`0x31f`), and INFOVO lists from it
(`INFOVO@0xba8`). The debug flag `G[0x37bfa6]` opens every entry and line (`INFO@0x2f0`; `INFOVO@0xcf5`).

### CIINIT (人物 profiles)

Leader `G[0xe4acd]`, capacity 1000. The record is the character id: profile 1 is エルバラード・ハイオン, the same character
as CNINIT's 1. INFOCH (tab 5 of the book) lists the profiles, and INFO decides which are open. `CIINIT@0x0` writes
profile 1's order `G[0xe4ace] = 10` first, then its name (`@0x5`) and, per line, the line's character and the line
(`@0xa`, `@0xf`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0xe4acd]` | 1 |  | 45 | 10..440 | The book's order (`INFOCH@0xd30`). |
| `G[0xe4eb5]` | 8 | 0..7 | 41 | 1..61 | A character per line, the profile's own id in all eight, except profile 4 ニック (5, its base character). Only column 0 is read: the profile opens only once that character is heard, `G[0xa7ed0]` (`INFO@0x3f2`..`0x433`). |
| `G[0xe6df5]` | 24 | 0..22 | 10 | 1..3203 | Three conditions per line at 3 × line + k, scene-seen flags `G[0xa8e70][n − 1]` as for the glossary. A line shows when its first is 0 or any of the three is set (`INFOCH@0x1551`..`0x1602`). Line 0's conditions decide whether the profile opens at all (`INFO@0x359`..`0x3ef`). 4 profiles have conditions on lines 0..3, 8 to 10 on lines 4..7. |
| `GS[0x5911]` | 1 |  | 45 | エルバラード・ハイオン / ラヴィリエ・インタルーデ / ミストリア | The name. The book lists a profile that has one (`INFO@0x344`; `INFOCH@0xd62`). |
| `GS[0x5cf9]` | 8 | 0, 1, 3..7 | 45 | 種族：人間 / 信仰：バリハルト / … | The eight lines (`INFOCH@0x1609`): line 0 is the race 「種族：…」, line 1 the faith 「信仰：…」, line 2 empty, lines 3..7 the description. |

INFO rebuilds the open profiles into `G[0x37b95a]` each time it runs (`INFO@0x322`..`0x469`), and INFOCH lists from it
(`INFOCH@0xbdc`). `G[0x37bfa6]` set opens every profile, form and line.

### CFINIT (character forms)

Leader `GS[0x7c39]`, twenty per id, capacity 1000. The record is the character id, as in CIINIT. Columns 1..19 are the
character's forms, and column 0 is unused. The book offers forms 1..13 (`INFOCH@0xf4a`..`0xf67`), a form whose name
is not empty (`INFOCH@0xf6e`). `CFINIT@0x0` writes character 1's form 1 name 「通常Ａ」 first, then its picture
(`@0x5`), its gallery (`@0xa`..`0x5f`) and its backdrop (`@0x64`). The tool reports no write ahead of a record.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x7c39]` | 20 | 1..13 | 50 | 通常Ａ / 通常Ｂ / 裸 | The form's name: 通常Ａ, 通常Ｂ, 通常, 裸, タオル … Characters 1..53, 61 and 81..85 have forms. |
| `G[0xecbb5]` | 60 | 6..14 | 1 | 1608, 1609, 1702 | Three conditions per form at 3 × form + k, scene-seen flags `G[0xa8e70][n − 1]`. A form shows when its first is 0 or any is set (`INFOCH@0xf96`..`0x1047`). Only character 12 フォルニスゲイン's forms 2..4 have any. |
| `G[0xfb615]` | 20 | 1..4, 9, 12 | 24 | 1, 2, 14 | The costume the form shows: FELLOW draws the form whose costume equals SKINIT's `G[0x1f787c]` of the character's saved costume skill `G[0xa6ecc]`, else form 1 (`FELLOW@0xde7`..`0xe43`). 14 on most. |
| `G[0x100435]` | 20 | 1..13 | 50 | pictures | The form's picture. INFOCH draws it on element 0xc4, centred on x 1000 and standing on y 720 (`INFOCH@0x169d`); FELLOW draws the chosen form's (`FELLOW@0xe4b`). |
| `G[0x105255]` | 500 | 25..341 | 18 | pictures, 54..13288 | Up to 25 pictures per form at 25 × form + k. The book counts them from the form's first (`INFOCH@0x10a4`..`0x10d7`), steps through them with its buttons (`INFOCH@0x1137`..`0x119b`), and draws the one in view on element 0xc6, centred on x 714 and standing on y 640 (`INFOCH@0x1952`). |
| `G[0x17f375]` | 20 | 1..13 | 50 | pictures, 75..16777251 | A backdrop per form: a 1280 × 720 picture drawn on element 0xc3 at (552, 146), scaled to 57% (`INFOCH@0x1628`..`0x1682`). |

### FTINIT (fates)

Leader `G[0x184196]`, capacity 1000. The record is the fate (運命), one of the events the fate book INFOFT (tab 6)
lists. `FTINIT@0x0` writes fate 1's sort key `G[0x184197] = 10` first, then its text (`@0x5`), chapter (`@0xa`) and
required flag (`@0xf`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x184196]` | 1 |  | 97 | 10..5420 | The book's order (`INFOFT@0x7af`). The book lists from the highest key down (`INFOFT@0x7b8`). |
| `G[0x18457e]` | 3 | 0..1 | 97 | 1..7103, 89 distinct | Up to three story flags n, each requiring `G[0xee6][n − 1] == 1` (`SETFATE@0xbe`..`0xf7`). |
| `G[0x185136]` | 3 | 0 | 3 | 4251, 7103 | Up to three flags n, any of them set keeping the fate unreached (`SETFATE@0x118`..`0x151`). |
| `GS[0xca59]` | 1 |  | 97 | 神の戒土の後継者候補となった / 継授の譜を授かった / … | The fate's text. SETFATE works only on fates with one (`SETFATE@0x1d`), and INFOFT lists and draws it (`INFOFT@0x7f6`, `@0xca4`). |
| `GS[0xce41]` | 1 |  | 97 | 序章 / 一章 / 親睦 | The chapter: 序章 … 九章, 終章, 親睦 (28), ＥＸ, ＡＰ１ (`INFOFT@0xc5e`). |

Four more arrays of three conditions follow in the block. No record writes them:

- `G[0x185cee]` and `G[0x1868a6]` are bit 2's required and forbidding flags (`SETFATE@0x25b`, `@0x2ba`);
- `G[0x18745e]` and `G[0x188016]` are bit 1's (`SETFATE@0x184`, `@0x1e3`).

SETFATE keeps the saved `G[0x4770][fate]`:

- **Bit 0.** While bits 1 and 2 are clear, SETFATE recomputes bit 0 (`SETFATE@0x32`..`0x4e`, `label_95`). It is set
  when every required flag holds and no forbidding flag does.
- **Bits 1 and 2.** While bit 0 is the only bit set, SETFATE sets bit 1, or bit 2, when that bit's conditions exist
  and hold (`label_162`, `label_239`). With no conditions written in this version, neither bit can be set.
- **The book.** INFOFT lists the fates with bit 0 (`INFOFT@0x7e1`..`0x80b`) and greys those with bit 1 or 2
  (`INFOFT@0xc43`..`0xc5b`).

SYSTEM4 runs SETFATE (`SYSTEM4@0x653`), and so does INFO in a game, when `G[0x0]` is not 0 (`INFO@0x20`). A patch of a
fate's flags therefore takes effect the next time either runs, on saves already made too.

### What is saved

None of the six tables is saved. These arrays below the prefix hold what a character carries, keyed by character id
0..99:

| array | holds | written by |
|---|---|---|
| `G[0xa211f]` | Recruited: 1 once the character has joined. GAMECLEAR stores it in the shared profile, and GAMESTART rejoins those characters in a new game while option bit `G[0x4f45] & 2` is set (`GAMESTART@0x7a4`..`0x876`). | UNITECH (`@0x42e`), GAMECLEAR (`@0x3a0`) |
| `G[0xa2183]` | Flags: bit 0 joined once, bit 1 in the party, bit 2 away (LEAVECH sets it; EDUCATE, ENROLL, EQUIP and ORGANIZE test it), bit 16 active, bit 17 cleared on join. A member in play is `flags & 0x10007` (ALLMAP, FIELD, SELSTAGE); SETUN adds the training points for bit 1. INIT2 clears bits 0 and 1 of a character with bit 1, level 0 and no link, on every load (`INIT2@0x322`..`0x387`). | UNITECH (`@0x4d2`..`0x61f`), ADDMEDAL, LEAVECH, GAMESTART (`@0x858`, `@0x871`) |
| `G[0xa4a14]` | The character's state in the battle in play: FIELD clears all 100 at a map's start (`FIELD@0x310`). Bit 0 is in this battle's roster (ORGANIZE lists those, `ORGANIZE@0xdcf`); bit 1 placed on the map (`FIELD@0x35cd`); bit 3 defeated (`DEFEATCH@0x33d`..`0x3ed`, for the base character's other ids and a link-2 character too); bit 17 set for a linked character (`ORGANIZE@0x1467`); RETREATUN tests bit 16 (`@0xa4`). | FIELD, ORGANIZE, DEFEATCH, SKACT |
| `G[0xa4a78][4]` | `character_board_points`: the board points by cell kind, gained from kills, each 0..999 (`FIELD@0xb1ee`), and from a stage's first clear (`RESULT@0xbae`); DRAWUNPARAM draws them. | FIELD, RESULT |
| `G[0xa4c08][30]` | Class bits, read with CCINIT's `G[0x23607c]` and `G[0x236c34]`. | the class scripts |
| `G[0xa57c0][9]` | The skill slots, SKINIT ids. | UNITECH (`@0x337`), EQUIP, STACKMEDAL (`@0x42d`) |
| `G[0xa5b44][45]` | Five saved sets of the nine slots, at 9 × set + slot: STACKMEDAL stores the slots into a set (`@0x366`..`0x38d`) and loads one back (`@0x40f`..`0x438`). | STACKMEDAL |
| `G[0xa6cd8]` | The level. | UNITECH (`@0x39`, `@0x1d2`), ADDMEDAL (`@0x14e`), GAMESTART (`@0x84c`) |
| `G[0xa6d3c]` | The kill count (`FIELD@0xb285`). DRAWUNPARAM draws it (`@0xfc9`); SETUN derives skills 0x97a..0x97c from it, divided by 8 and by 25 (`SETUN@0x97f`). | FIELD |
| `G[0xa6da0][3]` | Training points, which SETUN adds to stat columns 3, 6 and 7 divided by `G[0x37a508..0x37a50a]` (`SETUN@0xc0f`). | EDUCATE (`@0x75c`..`0x872`) |
| `G[0xa6ecc]` | The costume, a skill id. SETUN takes the unit's costume `G[0x99f70]` from it through the base character (`SETUN@0xabb`); FELLOW picks the form by it. | UNITECH (`@0x337`), EQUIP (`@0x16b5`), STACKMEDAL (`@0x63c`) |

At a clear GAMECLEAR stores the battle state, level, kill count, costume, points, class bits, slots, slot sets and
training points of all 100 in the shared profile (`GAMECLEAR@0x18e`..`0x28b`). A new game loads them back while
option bit `G[0x4f44] & 1` is set (`GAMESTART@0x54a`..`0x672`).

These cells are saved too:

- the fate states `G[0x4770][fate]`;
- the ADV cells `G[0x45fd]`..`G[0x4601]`, and the background voice `G[0x46d4]`, `G[0x46d5]`;
- the voice options `G[0x365c]` and `G[0x4f5c]`, which INITCONFIG4 also keeps in the shared profile, and `G[0x4f5a]`,
  `G[0x4f5b]`;
- the unit roster `G[0x988c8]`..`G[0x9a20f]`, 50 slots of `0x32` cells a field, which SETUN fills from CNINIT ("Skills,
  conditions and battle"): the unit's character `G[0x98aee]`, level `G[0x98abc]`, terrain aptitudes `G[0x98b52][6]`,
  stats `G[0x98c7e][10]`, skills `G[0x98e72][10]`, gauges `G[0x9925a]`..`G[0x9944e]`, element `G[0x99480]`, routine
  `G[0x99548]`, costume `G[0x99f70]` and pictures `G[0x99fa2][3]`, `G[0x9a038][7]`, `G[0x9a196]`, `G[0x9a1c8]`.

These cells lie above the prefix and are not saved: `G[0x18a853]`, `G[0xb3e59]`, `G[0xb3e5a]`, `G[0xb3ed0]`, the
string `GS[0x35a]`, the open lists `G[0x37b572]` and `G[0x37b95a]`, which INFO rebuilds before every use, and the
argument cell `G[0x1915b4]`.

These flags are kept in the shared profile, which outlives a save:

- the speaker heard, `G[0xa7ed0][character]` (4000), which the 設定 voice page and the 人物 book require;
- the scene seen, `G[0xa8e70][scene]` (10000; "Scenes and extras"), which the profile lines, the forms and the
  glossary lines require;
- the character met, `G[0xac520][character]` (4000), which UNITECH sets at a join unless a debug flag is set
  (`UNITECH@0x472`..`0x485`) and the unit book requires (`INFOUN@0x909`; `INFO@0x116`).

## Skills, boards and the battle lists

Five boot tables hold the game's skills and what a character earns them with. INIT2 calls SKINIT `INIT2@0x6`,
CCINIT `@0x9`, BOINIT `@0xc`, AFINIT `@0x12` and AMINIT `@0x15` ("Boot"). `$1$AUTORUN` and `$2$AUTORUN` then call
their `$1$` and `$2$` fragments; of the second append's only `$2$SKINIT` writes anything.
- SKINIT holds the skills. This game has one id space for weapons, special attacks, magic, shields, passives, support
  skills, field actions, healing items, enemy skills and two system commands.
- CCINIT and BOINIT hold the boards: a character's 5 × 5 grids, which raise its level and stats and give skills.
  The cells of each grid come from ERINIT, an on-demand table on the chain `G[0x37bec4]`.
- AFINIT holds the battle's lists: elements and their affinity matrix, gods, races, and the ZOC patterns.
- AMINIT holds the world map's grid of zones.

| table | records | ids | capacity | leader | `$1$` adds | `$2$` adds |
|---|---|---|---|---|---|---|
| SKINIT (skills) | 857 (809 + 38 + 10) | 11..3902 | 4000 | `GS[0x18da9]` | 38: weapons 421, 422; special attacks 801..804; passives 2441, 2442; nine 裸鎧 forms 2450..2464; enemy skills 3701..3721 | 10, the BugBug issues': the shield 1526 強化ガラス; the passive 2443 ＢｕｇＢｕｇ２５０号; enemy special attacks 3641..3644 (葉書乱舞, 一枚一閃, ディスク乱射, 本の角) and basic attacks 3722..3725 (鋭角体当たり, 角体当たり, 柔角体当たり, 光り輝いている) |
| CCINIT (a character's boards) | 324 (286 + 38) | 30 × character + board: 27 characters 1..61, boards 1..12 | 3000, 30 a character | `G[0x23607c]` | board 12 of the 26 base characters, and all 12 boards of character 61 | empty fragment |
| BOINIT (boards) | 12 (11 + 1), and id 0's caps | 1..12 | 30 | `G[0x239b49]` | board 12 | empty fragment |
| AFINIT (elements, gods, races, ZOC patterns) | lists, not records | | 10 to 300 a list | none | empty fragment | empty fragment |
| AMINIT (the world map's zones) | a grid, 18 rows of 32 | | 576 cells | none | empty fragment | empty fragment |

Every array of these tables lies above the saved prefix (`G[0xb3e48]`, `GS[0x35a]`), so none of them is saved. A
boot after a load writes them again. What a character keeps lies in the character and skill cells below the prefix
("What is saved").

The layouts below come from `init_layout.py` with these tables' leaders. Two of them need a hand:
- SKINIT's `G[0x1f881c]` (one record) and `G[0x21ba9c]` (fifteen) are declared, else their cells fall outside.
- BOINIT writes id 0's three cap cells `G[0x239bc1..3]` (`BOINIT@0x0`..`@0xa`) ahead of the first leader. They are
  counted for board 1, and their keys once pulled the declared array `G[0x239bc1]` two cells low, to `G[0x239bbf]`,
  in the tool's join step; the scripts index `G[0x239bc1]` (`SETUN@0x208`, `@0x50f`). The join now leaves a declared
  array's base alone (Tooling).

### SKINIT (skills)

Leader `GS[0x18da9]`, the name, capacity 4000. Every record writes its name first. The record is the skill id, which
every screen and the battle share: the selector `current_skill` `G[0x1f1aba]` holds the skill in work (ATSEEK,
CALCDAMAGE, CHECKACT, DRAWSKTIP, ADDMEDAL and the others). `skill_count_change` `G[0x1f1abb]` holds a count beside
it (ADDMEDAL). The ids fall in
blocks:

| ids | kind | holds |
|---|---|---|
| 11..422 | 1 | the named weapons, a character's basic attack (ディー＝フラシュエット); the 改 variant at the next id |
| 511..943 | 5 | special attacks (疾風三連撃, 薙ぎ払い) |
| 1011..1465 | 5 | magic (マグナブレイク); 1401.. healing magic (癒しの息吹Ⅰ) |
| 1501..1526 | 4 | shields (バックラー); 1523..1526 the enemies' (1526 強化ガラス from `$2$SKINIT`) |
| 1601..1727 | 4 | triggered skills (反撃, 奇襲, 野生の勘) |
| 1911..2092 | 3, 4 | support (援護) by character from 1911 (エルバラード援護), by race from 1981 (人間援護), then passives |
| 2101..2464 | 3 | passives: traits (位置伝達), the summons 2201..2222, terrain adaptations from 2301, stat changes from 2311, the 裸鎧 forms 2450..2464, and `$2$SKINIT`'s ＢｕｇＢｕｇ２５０号 2443 |
| 2501..2676 | 2 | field actions: chests (木箱解錠), 竜化 from 2651 |
| 2701..2724 | 2 | healing items (治癒の水・小) |
| 2901..2909 | 2 | enemy actions (緑粘体分裂) |
| 3001..3725 | 1, 5 | enemy skills: basic attacks 3001..3351 and 3701..3725, special attacks 3501..3644 |
| 3901, 3902 | 7 | the system commands 情報確認 and 移動確認 |

The arrays lie back to back. All are ≡ 2460 modulo 4000, from `G[0x1f1abc]` to CCINIT's first array
`G[0x23607c]`. The strings run from `GS[0x18da9]` to AFINIT's first list `GS[0x1bc89]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x1f1abc]` | 1 |  | 855 | 1 | 1 when the skill has an entry in the skill book: all but 3901 and 3902. INFOSK lists only these (`INFOSK@0xb26`, `@0xdf6`, `@0x10a7`). For each of them INFO loads the book flag `G[0xab580 + skill]` from the shared profile, and sets them all while `G[0x37bfa6]` is set (`INFO@0x16f`..`@0x195`). |
| `G[0x1f2a5c]` | 1 |  | 855 | 1..345 | The book number within its group. INFOSK sorts by 10 × 1000 + number for an enemy skill, else by `G[0x37a4e1 + kind]` × 1000 + number (`INFOSK@0xa9c`), and draws it (`@0x19c1`). EQUIP (`@0x1225`) and SHOP (`@0x10d2`) sort by it too. |
| `G[0x1f39fc]` | 1 |  | 345 | 1 | 1 on an enemy skill: 3001.., 1523..1526, the race supports, 2901... INFOSK shows it on tab 15 and the others on tabs 9..14 (`INFOSK@0xb42`..`@0xd86`), with another frame (`@0x18fe`). |
| `G[0x1f499c]` | 1 |  | 857 | 1×326, 2×45, 3×117, 4×88, 5×279, 7×2 | The kind: 1 basic attack (the weapons), 2 an item or field action, 3 a passive that is always on, 4 a triggered skill (shields, counters, support), 5 a special attack or magic, 7 a system command. CHECKACT lets a kind 7 act at once (`CHECKACT@0x5`); ATSEEK (`@0x4c`), DRAWSKTIP (`@0x707`: 1, 2 and 5 show a range), INFOSK's tabs and EQUIP's slots test it. UNITECH fills a new character's slots by it (`UNITECH@0x384`). |
| `G[0x1f593c]` | 1 |  | 857 | 1×322, 2×155, 3×118, 4×14, 5×8, 6×28, 7×101, 8×57, 9×44 | The subkind: 1 basic attack, 2 a technique (疾風三連撃), 3 magic, 4 a healing item, 5 a trigger on attack (貫通, 奇襲), 6 a shield, 7 a passive trait (ＺＯＣ無効), 8 other (根性), 9 support. CALCDAMAGE rolls no damage for 8 (`CALCDAMAGE@0x39`); 3 uses the magic stat (`CALCDAMAGE@0x655`, `DRAWSKTIP@0x1e8`); FIELD finds a unit's support skill by 9 (`FIELD@0x9539`). |
| `G[0x1f68dc]` | 1 |  | 650 | 1×572, 2×30, 3×25, 4×7, 5×5, 6×1, 7×2 | The action: 1 attack, 2 heal, 3 on the user's own cell (休息), 4 open a field object (木箱解錠; ATSEEK checks the object's kind `G[0x35fbea + obj]`, `ATSEEK@0x545`), 5 an empty cell (a summon or a split, `ATSEEK@0x61c`), 6 support (支援突風), 7 a transfer (転送). 0 is a passive: SETUN adds its stat columns to the unit (`SETUN@0x813`). CALCDAMAGE heals for 2, 3, 6 and 7 (`CALCDAMAGE@0x56`). |
| `G[0x1f787c]` | 1 |  | 12 | 1×1, 2×2, 14×9 | The form the skill gives its holder: 1 on 幻蟹貝の真珠 (121), 2 on its two later pearls, 14 on the nine 裸鎧 records. SETUN makes a party unit's first equipped skill with a form its form skill `G[0x99f70 + unit]` (`SETUN@0xa96`). EQUIP (`@0x16a0`) and STACKMEDAL (`@0x627`) keep the character's in `G[0xa6ecc + char]`. FELLOW compares it with the character's `G[0xfb615 + 20 × char + k]` (`FELLOW@0xdf3`). |
| `G[0x1f881c]` | 1 |  | 1 | 1 | 1 on 121 only. A unit whose form skill has it plays none of its character's voices `G[0x1c9ff5 + 40 × char + k]`: FIELD (eight places), DEFEATCH (`@0xb8`), ENROLL (`@0xf48`) and RESULT (`@0xa8`) test it before each play-voice. |
| `G[0x1f97bc]` | 1 |  | 258 | 1..85, 35 distinct | The one character who may hold the skill. EQUIP refuses it to another (`EQUIP@0x134d`); ORGANIZE compares it with `G[0x198315 + char]` (`ORGANIZE@0x1511`); SHOP (`@0x118a`). SKACT (`@0xab`) and RTN_M038 (`@0x7d`) test it for character 13. |
| `G[0x1fa75c]` | 1 |  | 249 | 1 | 1 when a character holds at most one: ADDMEDAL caps the stock at 1, else at 99 (`ADDMEDAL@0x16`). |
| `G[0x1fb6fc]` | 1 |  | 855 | 1×582, 2×173, 3×100 | The rarity, one to three stars. INFOSK (`@0x1c1b`) and EQUIP (`@0x2614`) draw the stars; GETMEDAL plays another effect from 2 (`GETMEDAL@0x4ae`); EQUIP and SHOP sort by it in mode 3. |
| `G[0x1fc69c]` | 1 |  | 38 | 1..85, 36 distinct | A character the skill names: the partner of a character's support (1911..1952), the summoned character (2201..2203 ニック 5..7, 2211 and 2212 characters 82 and 83, 2221 and 2222 characters 84 and 85), 竜化 2651 character 81 and 竜化解除 2652 character 22. Obtaining it makes the character join when its `character_link_kinds` `G[0x197375 + char]` is set: ADDMEDAL sets its level, skills, flags `G[0xa2183]`, `G[0xa211f]` and the profile's `G[0xac520]` (`ADDMEDAL@0xd6`). EQUIP (`@0x1378`) and SHOP (`@0x11b5`) refuse the skill to that character. FIELD matches it for support (`FIELD@0x9547`). |
| `G[0x1fd63c]` | 1 |  | 15 | 1..15 | The race a race support stands by, an AFINIT race (1981..1996: 人間援護 1 … 一般 15). FIELD compares it with the ally's race `G[0x195435 + char]` (`FIELD@0x9555`). |
| `G[0x1fe5dc]` | 1 |  | 8 | 1..4, two each | The element the unit's cell must have, an AFINIT element (1462..1465, 2033..2036). CHECKACT refuses the skill elsewhere: LAINIT's `G[0x35c0ec + terrain]` of the cell `G[0x9504e + 22y + x]` (`CHECKACT@0x68`). FIELD's regeneration checks it the same way (`FIELD@0x38c7`). |
| `G[0x1ff57c]` | 1 |  | 441 | 1..20, 14 distinct | The equip cost. EQUIP sums a character's nine slots into `G[0x37a548]` (`EQUIP@0xf2a`) and refuses a total above its level `G[0xa6cd8 + char]` (`EQUIP@0x1401`). SHOP, DRAWEQUIP and DRAWUNPARAM draw it. |
| `G[0x20051c]` | 1 |  | 95 | 1..9 | The uses a battle. DRAWSKTIP shows it less the uses made `G[0x37a4c4]` (`DRAWSKTIP@0x5ba`). SKACT (`@0xb9`), RTN_M038 (`@0x8b`) and FIELD (`@0x4988`, `@0x957f`) compare it with the unit's count `G[0x99066 + 10 × unit + slot]`. For a shield it is the number of blocks. |
| `G[0x2014bc]` | 1 |  | 273 | 1..30 | The divine power (神力) cost. CHECKACT takes the unit's reduction `G[0xb001c + unit]` from it and checks the side's pool `G[0x9a200 + G[0x9a1fa]]` (`CHECKACT@0x36`); FIELD the same (`@0x85f9`, `@0x116fb`). DRAWSKTIP (`@0x46d`) and GETMEDAL (`@0x78d`) draw it. |
| `G[0x20245c]` | 1 |  | 599 | 1×503, 2×88, 3×8 | The minimum range (`ATSEEK@0x61`; `DRAWSKTIP@0x818`). |
| `G[0x2033fc]` | 1 |  | 599 | 1..8 | The maximum range (`ATSEEK@0x145`, `@0x9a3`; `DRAWSKTIP@0x843`). |
| `G[0x20439c]` | 1 |  | 643 | 2..9 | How far above the user a target may stand. ATSEEK keeps a target when −down ≤ its height − the user's `G[0x95416]` ≤ up (`ATSEEK@0xc24`..`@0xc40`); FIELD (`@0x6c46`), RTN_M031 (`@0x21d`) and DRAWSKTIP (`@0x8cb`) read it too. |
| `G[0x20533c]` | 1 |  | 643 | 2..9 | How far below the user a target may stand: the down of the same test. |
| `G[0x2062dc]` | 1 |  | 358 | 1 | 1 on a moving melee attack (『突剣』による移動近接攻撃): ATSEEK works out the cells the unit can move to first (`ATSEEK@0x51f`); DRAWSKTIP draws its mark (`@0x77d`). |
| `G[0x20727c]` | 1 |  | 57 | 1 | 1 when the attack pushes its targets back (塵旋風, 薙ぎ払い, 津波). After the attack FIELD moves each hit unit one cell away from the attacker (`FIELD@0x12417`..`@0x124a9`, `@0x143ff`). It does not move a unit whose kind `G[0x19a255]` resists or that holds 2081 不動, nor into a higher cell, an occupied cell, a blocking object or a terrain the unit has no adaptation for. |
| `G[0x20821c]` | 1 |  | 159 | 1×58, 2×14, 3×43, 4×7, 5×25, 6×12 | The area kind. 1 and 2 are bursts of that radius: BOMBSEEK marks the target cell and one or two rings of its neighbours (`BOMBSEEK@0x55`..`@0x382`), and ATSEEK widens the range by the radius on both sides (`ATSEEK@0x9f`..`@0xea`). 3..6 are other shapes, which BOMBSEEK works out (not read in detail). DRAWSKTIP marks an area skill (`@0x746`). An attack that is neither an area nor a melee attack takes the terrain's hit modifiers (`CALCDAMAGE@0x56a`..`@0x602`). |
| `G[0x2091bc]` | 1 |  | 158 | 1×38, 2×97, 3×19, 4×4 | How the area marks its neighbour cells (BOMBSEEK only). 1 marks a cell 1, 3 and 4 mark it 2 plus a direction that turns with the facing `G[0x95047]` (`BOMBSEEK@0x109`..`@0x1ba`), and 2 marks it 2. What the marks do is not read. |
| `G[0x20a15c]` | 1 |  | 210 | 1×41, 2×48, 3×67, 4×54 | The attack element, an AFINIT element (地 水 風 火). CALCDAMAGE uses it, or the unit's element `G[0x99480 + unit]` where it is 0, as the row of the affinity matrix (`CALCDAMAGE@0x6e4`). |
| `G[0x20b0fc]` | 1 |  | 291 | 1..11 | The ZOC pattern the skill gives its holder, an AFINIT pattern. SETUN sets the unit's `G[0x994b2 + unit]` from it (`SETUN@0x8fc`); the description names it (ディー＝フラシュエット 1 『周囲』, 幻蟹貝の強化真珠 6 『防衛』). INFOUN reads it. |
| `G[0x20c09c]` | 6 | 0..5 | 8 | −1..2 | Adds to the unit's terrain adaptations `G[0x98b52 + 6 × unit + k]`, clamped to 0..2 (`SETUN@0x88d`, `@0xd8f`). The columns are named by 2301..2306: 0 空, 1 地上, 2 水, 3 雪, 4 溶岩, 5 荒地 (空適応 [2, 0, 0, 0, 0, 0]; 飛行能力 [2, 0, 2, 0, 0, 1]; 気だるい −1 on five). |
| `G[0x211e5c]` | 10 | 0..9 | 330 | −99..100 | The stat modifiers, by column: 0 move (移動), 1 jump (跳躍), 2 search (探索), 3 max HP, 4 hit (命中), 5 max evasion (回避), 6 attack, 7 magic, 8 divine power capacity (神力容量), 9 sortie cost (出撃コスト). The passives 2311..2401 name the columns. SETUN adds a passive's to the unit (`SETUN@0x845`). On an attack, column 4 adds to the hit (`CALCDAMAGE@0x529`) and columns 6 and 7 to the damage (`CALCDAMAGE@0x66a`, `@0x686`; DRAWSKTIP). バックラー's column 5 is −99. |
| `G[0x21ba9c]` | 1 |  | 15 | 3×2, 6×13 | The sides a shield leaves open, bit 0 front, bit 1 side, bit 2 back: 6 guards the front only, 3 (漆黒の傘) the back only. The shield blocks when the attack's side `G[0x3783c4]` has its bit clear, and then the hit is result 3 and the damage less the reduction (`CALCDAMAGE@0x820`..`@0x854`). |
| `G[0x21ca3c]` | 1 |  | 38 | 5..999 | The heal amount. CALCDAMAGE negates it; for magic it also takes away the user's magic `G[0x99354]` (`CALCDAMAGE@0xaf`). |
| `G[0x21d9dc]` | 1 |  | 25 | 3..999 | A shield's damage reduction (バックラー 3). SETUN makes the first equipped skill with it the unit's shield `G[0x993b8 + unit]` (`SETUN@0x8c6`). |
| `G[0x21e97c]` | 1 |  | 6 | 10×5, 50×1 | HP regained each turn (ＨＰ再生 10). FIELD sums it over the unit's skills whose element condition holds (`FIELD@0x38f8`). |
| `G[0x21f91c]` | 1 |  | 2 | 10, 20 | Evasion regained each turn (集中 10, 極集中 20; `FIELD@0x390b`). |
| `G[0x2208bc]` | 1 |  | 683 | 1..9 | The kind of voice the user says. FIELD plays the character's voice column 11 + it, `G[0x1c9ff5 + 40 × char + 11 + kind]` (`FIELD@0x139c7`, `@0x13ad7`). |
| `G[0x22185c]` | 1 |  | 650 | 1..1523, 239 distinct | The battle animation, a BTANINIT2 id. FIELD puts it in `G[0x2e4c10]` (`FIELD@0x1258d`), which indexes BTANINIT2's nine-cell rows `G[0x2e4c13]` and `G[0x2e9263]` (`FIELD@0x12685`, `@0x12702`). |
| `G[0x2227fc]` | 1 |  | 857 | SK####.AGF | The icon. INFOSK, EQUIP, SHOP, DRAWSKTIP and FIELD draw it. |
| `G[0x22379c]` | 1 |  | 56 | WP####.X | The weapon's 3D model. EDUCATE and ENROLL show it. |
| `G[0x22473c]` | 1 |  | 56 | AR####.AGF | The weapon model's texture, beside it. |
| `G[0x2256dc]` | 2 | 0..1 | 51 | CI####.AGF | The two cut-in pictures (`FIELD@0x145c7`, `@0x146b2`, `@0x1498c`). |
| `G[0x22761c]` | 1 |  | 51 | 360..1030 | The cut-in's x (set-gfx-geom3, `FIELD@0x149be`). |
| `G[0x2285bc]` | 1 |  | 51 | 137..410 | The cut-in's y. |
| `G[0x22955c]` | 1 |  | 49 | ELD0035.OGG … | The cut-in's voice (play-voice, `FIELD@0x146a4`). A unit's form skill's cut-in comes before the skill's own (`FIELD@0x145d9`). |
| `G[0x22a4fc]` | 3 | 0..2 | 12 | CP####AA..AC.AGF | A form's CP pictures. SETUN copies them to the unit's `G[0x99fa2 + 3 × unit]` in place of the character's `G[0x1be475]` (`SETUN@0xb2d`). SETMAPTEX sets the unit's column 0 as a texture (`SETMAPTEX@0x16b`): the map picture, by the script's name. |
| `G[0x22d3dc]` | 7 | 0..6 | 12 | CB####AA..AG.AGF | A form's CB pictures, copied to the unit's `G[0x9a038 + 7 × unit]` in place of the character's `G[0x1c1355]`. ORGANIZE, DEFEATCH and FIELD draw them. |
| `G[0x23413c]` | 1 |  | 12 | CF####A.AGF | A form's CF picture, copied to `G[0x9a196 + unit]` in place of the character's `G[0x1c80b5]`. |
| `G[0x2350dc]` | 1 |  | 12 | CS####AAA.AGF | A form's CS picture, copied to `G[0x9a1c8 + unit]` in place of the character's `G[0x1c9055]` (`SETUN@0xbe7`). |
| `GS[0x18da9]` | 1 |  | 857 | ディー＝フラシュエット / ロゼ＝キャヴァリエル改 / 疾風三連撃 | The name. INFOSK, EQUIP, SHOP, DRAWSKTIP, ENROLL and FIELD draw it. |
| `GS[0x19d49]` | 2 | 0..1 | 857 | 『突剣』による移動近接攻撃 … | Two description lines (`DRAWSKTIP@0x170`). The second often names the ZOC the skill gives. |

**Special ids.** SETUN tests some skills by id. 2061 神力軽減 adds 1 to the unit's divine power reduction
`G[0xb001c + unit]` (`SETUN@0x92b`). 2426 天賦, 2427 覚醒 and 2428 英雄 add (`G[0xa6d3c + char]` − 1) / 8 + 1 to max HP,
and / 25 + 1 to attack and to magic (`SETUN@0x971`..`@0xa45`). `G[0xa6d3c + char]` is `character_kill_counts`, the
character's kills, which FIELD counts (`FIELD@0xb285`) and DRAWUNPARAM draws.

**Obtaining a skill.** ADDMEDAL takes the skill in `current_skill` and a count in `skill_count_change`. It adds the
count to the stock `G[0xa21e7 + skill]`, capped at 1 or 99 (`ADDMEDAL@0x16`). The rest it skips while
`skill_grant_stock_only` `G[0x37a4eb]` is set, which ENROLL and GAMESTART's carry-over set while they run
(`ADDMEDAL@0x52`). It sets the obtained flag `G[0xa6f30 + skill]`. It also sets the book flag `G[0xab580 + skill]`
and stores it in the shared profile, unless one of `G[0x37bfa4]`, `G[0x37bfa5]`, `G[0x37bfa6]` or `G[0xb3e5c]` is
set. A skill that names a linked character makes that character join, the first time at the higher of its base
level and its linked character's level (`ADDMEDAL@0xd6`). GETMEDAL shows the skill obtained and calls ADDMEDAL (`GETMEDAL@0xc12`).

**In battle.** SETUN builds a party unit from its character:
- It copies the nine equipped slots `G[0xa57c0 + 9 × char + slot]` into the unit's skills `G[0x98e72 + 10 × unit]`
  (`SETUN@0x19a`..`@0x1fe`).
- For each passive (action 0) it adds the stat columns, the adaptations and the ZOC pattern.
- It takes the first shield, the first form skill and the special ids above.
The battle reads the skill's fields again through `G[0x1f1aba]` for each action: CHECKACT, ATSEEK, BOMBSEEK,
CALCDAMAGE and FIELD.

### CCINIT (a character's boards)

Leader `G[0x23607c]`, capacity 3000, 30 slots a row. The record is 30 × character + board, with boards 1..12.
`CCINIT@0x0` writes character 1's board 1 first. Its four arrays lie back to back, all ≡ 2460 modulo 3000, from
`G[0x23607c]` to `G[0x239b14]`. The base writes boards 1..11 for 26 characters (1..3, 11..30, 32, 39, 40).
`$1$CCINIT` adds board 12 for each of them and all twelve boards of character 61.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x23607c]` | 1 |  | 324 | 1..61, 27 distinct | The character whose board cells ERINIT loads, put in `G[0x239b14]` (`SETUN@0x246`, `UNITECH@0x89`, `ENROLL@0x1316`). On every record it is the row's own character. A character has boards when its board 1 record is written: SETUN (`@0x173`), RESULT (`@0xbf2`) and UNITECH (`@0x45`) test `G[0x23607c + 30 × char + 1]`. |
| `G[0x236c34]` | 1 |  | 324 | 1..12 | The board ERINIT loads, put in `G[0x239b15]` (`SETUN@0x256`). On every record it is the record's own board. |
| `G[0x2377ec]` | 1 |  | 324 | 2×12, 3×4, 4×55, 5×166, 6×65, 7×22 | The max HP each completed row or column of the board adds. SETUN adds it to the unit's stat 3 (`SETUN@0x49b`..`@0x4bc`); ENROLL shows it as ＬＶＵＰ（ＨＰ＋n）(`ENROLL@0x2466`). |
| `G[0x2383a4]` | 2 | 0..1 | 147 | 12..2572, 173 distinct | The two skills the board's diagonals give, at `G[0x2383a4 + 60 × char + 2 × board + d]`. Diagonal 0 is the mask `G[0x37a4df]` (cells 4, 8, 12, 16, 20), diagonal 1 `G[0x37a4e0]` (cells 0, 6, 12, 18, 24). When a diagonal is completed, ENROLL gives its skill through GETMEDAL (`ENROLL@0x1016`..`@0x107b`) and draws the names (`ENROLL@0x2447`). Character 1's board 1 gives 疾風三連撃 on diagonal 1. |

**The board.** ERINIT, on the chain `G[0x37bec4]`, writes two 5 × 5 grids for the pair (`G[0x239b14]`,
`G[0x239b15]`). ERINIT has 286 base blocks of ten `copy-inline-int-array` rows.
- The first grid, `G[0x239b16 + 5 × row + column]`, gives each cell's kind: 0 no cell, 1 attack, 2 magic, 3 hit,
  4 evasion.
- The second grid, `G[0x239b2f]`, gives a lock, 1..3, on some cells. UNITECH opens the cells whose lock is negative
  when it sets a character up (`UNITECH@0x138`..`@0x175`). No shipped block has a negative lock.

ENROLL is the board screen. A click on a cell of kind k opens it when all of these hold:
- the cell exists;
- it is not open yet;
- its lock is open;
- the character has a point of the kind, `G[0xa4a78 + 4 × char + k − 1]`, which ENROLL spends.
ENROLL then sets bit 5 × row + column of the saved `G[0xa4c08 + 30 × char + board]` (`ENROLL@0x960`..`@0xa94`).

INIT2 writes twelve line masks into `G[0x37a4d5..0x37a4e0]` (`INIT2@0x1f0`..`@0x227`): the five rows, the five
columns and the two diagonals. A line counts when all five of its cells exist and are open.

SETUN rebuilds a unit from the boards on every set-up (`SETUN@0x214`..`@0x532`). For each board 1..29 with a picture,
it counts:
- each open cell: +1 to the unit's attack, magic, hit or evasion (stat 6, 7, 4, 5) by the cell's kind;
- each completed row or column: one level, and the record's HP;
- a board with every cell open: its BOINIT cap gains, added to `G[0x37a50b..d]`, and `G[0x37a50e + board]` = 1.
The level is the character's base level `G[0x19b1f5 + char]` plus the completed lines (`SETUN@0x160`). SETUN writes
it into the saved level `G[0xa6cd8 + char]` for a joined character, bit 1 (value 2) of `G[0xa2183 + char]`
(`SETUN@0x79d`). A character without that bit counts the cells whose lock is negative instead of the saved bits (`SETUN@0x33b`).

### BOINIT (boards)

Leader `G[0x239b49]`, the picture, capacity 30. The record is the board id. The scripts walk ids 1..29 and skip
those without a picture (SETUN `@0x231`, UNITECH `@0x74`, DEAL `@0xbb`). `BOINIT@0x0` first writes id 0's three
cells of `G[0x239bc1]`, the starting caps, ahead of board 1's picture. The arrays are ≡ 23 modulo 30.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x239b49]` | 1 |  | 12 | BK001.AGF..BK011.AGF; board 12 the first append's A1:542 | The board's picture (ENROLL `@0x1c54`). DEAL lists the boards with a picture whose saved `G[0xa3187 + board]` is 1 into `G[0x37b553]` (`DEAL@0xbb`..`@0xf1`); the board in work is `G[0x239b48]`. |
| `G[0x239b67]` | 3 | 0..2 | 8 | 22..481, 20 distinct | The QUINIT quest that opens each of the board's three locks. ENROLL marks lock k as known (bit 0 of the saved `G[0xa31a5 + 5 × board + k]`). It marks the lock open (bit 1) once the quest's saved `G[0xa323e + quest]` has bit 2 (`ENROLL@0x165a`..`@0x16f3`). A lock with no quest opens at once. A locked cell is refused while its lock is known but not open (`ENROLL@0x9b7`..`@0xa1f`). SELSTAGE (`@0xa60`) and ALLMAP (`@0x232a`) find the quest's zone through QUINIT's `G[0x2f3d24 + quest]`. Boards 1..8 have locks. |
| `G[0x239bc1]` | 3 | 0..2 | 13 | (30, 10, 10) id 0; (10, 2, 2) boards 1..8 and 12; (20, 4, 4) boards 9..11 | The caps on the three training values `G[0xa6da0 + 3 × char + k]` (HP, attack, magic). Id 0 holds the starting caps: SETUN copies them into `G[0x37a50b..d]` (`SETUN@0x208`), and adds a board's three once it is complete (`SETUN@0x50f`). EDUCATE stops training value k at `G[0x37a508 + k]` × `G[0x37a50b + k]` (`EDUCATE@0x83b`) and draws the cap (`EDUCATE@0x1588`). SETUN adds each value divided by its step `G[0x37a508 + k]` to max HP, attack and magic (`SETUN@0xc0f`..`@0xc95`). |

### AFINIT (elements, gods, races, ZOC patterns)

AFINIT writes lists, not records. Only the base layer has data: `$1$AFINIT` is a bare `exit`. The affinity rows come
from `copy-inline-int-array` (`AFINIT@0x195`..`@0x1a4`), and the rest from one `mov` or `set-string` a cell. The lists lie back to
back, so each one's capacity is the distance to the next. The string lists start at `GS[0x1bc89]`, where SKINIT's
descriptions end, and end at ZOINIT's `GS[0x1bdbf]`.

| array | shape | ids written | holds |
|---|---|---|---|
| `GS[0x1bc89]` | `[10]` | 0..4 | The element names: 無 0, 地 1, 水 2, 風 3, 火 4. A skill's attack element, a terrain's element (LAINIT's `G[0x35c0ec]`) and a unit's `G[0x99480]` are these ids. No script reads the names. |
| `GS[0x1bc93]` | `[100]` | 1..17 | The god names: バリハルト, マーズテリア, アーライナ … デルシナス (1..16), and 神の戒土 (17). No script reads them. |
| `GS[0x1bcf7]` | `[100]` | 1..15 | The race names: 人間, 亜人, 鬼族 … 魔神, 一般. The race supports 1981..1996 match them in order. No script reads the names. |
| `GS[0x1bd5b]` | `[100]` | 1..11 | The ZOC patterns' texts (周囲1周分6マスにＺＯＣ発生 for pattern 1). No script reads them. |
| `G[0x2e4a7e]` | `[100][3]` | patterns 1..11 | Each ZOC pattern's three pictures, ZO###A..C.AGF (`G[0x2e4a7e + 3 × pattern + k]`). DRAWUNPARAM draws them (`@0x4e3`, `@0x4fc`). |
| `G[0x2e4baa]` | `[10][10]` | rows 1..4, columns 0..9 | The damage percent by attack element (row) and defence element (column): 120 for 地 on 水, 水 on 風, 風 on 火 and 火 on 地; 100 for the other elements; 0 for 無 and past 火. Row 4's copy writes an eleventh cell, row 5's column 0, as 0. CALCDAMAGE reads the row of the skill's element (or the attacker's) at the defender's element `G[0x99480 + unit]` (`CALCDAMAGE@0x719`). A 0 counts as 100, and so does every cell while `G[0x379b47]` is set. A defender standing on a cell of its own element takes 20 less (`CALCDAMAGE@0x754`..`@0x780`). The whole step is skipped while bit 1 of `G[0x3783c3]` is set. |

### AMINIT (the world map's zones)

AMINIT writes 18 rows of 32 with `copy-inline-int-array`: `G[0x2f004a + 32 × row + column]`, rows 0..17.
`$1$AMINIT` and `$2$AMINIT` are bare `exit`s: the base grid already holds the second append's zone 51 and its hexes
690 and 731. Each cell holds a ZOINIT zone id, or 0. 444 cells hold zones, each zone once, 1..736.
- Zones 1..52 take a 2 × 2 block. The zone sits in the block's top left cell, with 0 in the other three.
- From 101 a zone's id is 101 + 20 × column + row.
ZOINIT's first array, `G[0x2f028b]`, starts just after the grid.

ALLMAP walks the grid (`ALLMAP@0x14c9`..`@0x1617`, again at `@0x1e87`):
- It skips a zone whose saved state `G[0x5f01 + zone]` lacks bit 0.
- It builds its own map of the zones, 34 wide. When ZOINIT's `G[0x2f028b + zone]` is 1, it puts the zone in four
  cells. Otherwise it puts ZOINIT's `G[0x2f0673 + zone]` in one cell.
- It keeps each zone's column and row in `G[0x37252f + zone]` and `G[0x372917 + zone]`.

### What is saved

None of these tables' arrays lies below the prefix. A save keeps the cells their consumers write, the skill and
character cells below `G[0xb3e48]`. Most of them also outlive a cleared game:
- GAMECLEAR stores them in the shared profile (`GAMECLEAR@0x28b`, `@0x2f0` and the loops beside them).
- GAMESTART loads them back into a new game when the profile's `G[0x4f43]` is set (`GAMESTART@0x53e`).
The table's last column marks these cells.

| cells | holds | written by | read by | carried over |
|---|---|---|---|---|
| `G[0xa21e7 + skill]` (4000) | The stock of each skill | ADDMEDAL (`@0x16`); ENROLL takes back the skills a session gave (`@0x10ea`) | EQUIP, SHOP, STACKMEDAL, FIELD | yes |
| `G[0xa6f30 + skill]` (4000) | 1 once the skill has been obtained | ADDMEDAL | EQUIP, SHOP, GETMEDAL, FIELD, UNITECH | yes |
| `G[0xab580 + skill]` (4000) | The skill book flag. ADDMEDAL stores it in the shared profile at once | ADDMEDAL | INFO (`@0x16f`), INFOSK | in the profile |
| `G[0xa57c0 + 9 × char + slot]` | A character's nine equipped skills | EQUIP; UNITECH fills a new character's by kind (`UNITECH@0x3b5`) | SETUN (`@0x1d1`) | yes |
| `G[0xa6ecc + char]` | The character's form skill | EQUIP (`@0x16a0`), STACKMEDAL (`@0x627`) | SETUN (`@0xa96`), FELLOW | yes |
| `G[0xa6cd8 + char]` | The level: the base level plus the completed board lines | SETUN (`@0x79d`); UNITECH (`@0x32`, `@0x1d2`); ADDMEDAL on joining | EQUIP's cost limit (`@0x1401`) | yes |
| `G[0xa4c08 + 30 × char + board]` | The board's open cells, bit 5 × row + column | ENROLL (`@0xa7d`); UNITECH (`@0x16a`) | SETUN, UNITECH, ENROLL | yes |
| `G[0xa4a78 + 4 × char + kind]` | The character's points for opening cells of each kind | ENROLL spends them (`@0xa89`); DEBUGAM | ENROLL (`@0xa32`) | yes |
| `G[0xa31a5 + 5 × board + lock]` | A lock's state: bit 0 known, bit 1 open | ENROLL (`@0x1698`, `@0x16ee`) | ENROLL (`@0x9f7`, `@0x1616`) | no |
| `G[0xa3187 + board]` | 1 when the board is offered | the scenes, board by board: SC0000 board 1 (`SC0000@0x20da8`), SC0010 board 2 … `$1$SC6010` board 12 (`@0x104fb`); DEBUGAM all (`@0x289`) | DEAL (`@0xc9`) | yes |
| `G[0xa6da0 + 3 × char + k]` | The three training values (HP, attack, magic) | EDUCATE | SETUN (`@0xc0f`); EDUCATE | yes |
| `G[0xa2183 + char]` | The character's flags. Bit 0 is set up: UNITECH runs while it is clear (`UNITECH@0x1`). Bit 1 is joined: SETUN reads the saved board bits and writes the level only then. ADDMEDAL (`@0x281`..`@0x2b8`) and UNITECH's end (`@0x4d2`..`@0x4fd`) set bits 0, 1 and 16 and clear 2 and 17 | ADDMEDAL, UNITECH | SETUN, UNITECH, RESULT | no |

The battle units' arrays SETUN fills from SKINIT also lie below the prefix:
- each unit's skills `G[0x98e72 + 10 × unit]`, uses `G[0x99066]`, adaptations `G[0x98b52]` and stats `G[0x98c7e]`;
- its shield `G[0x993b8]`, ZOC `G[0x994b2]`, element `G[0x99480]` and form skill `G[0x99f70]`;
- its pictures `G[0x99fa2]`, `G[0x9a038]`, `G[0x9a196]` and `G[0x9a1c8]`;
- its divine power reduction `G[0xb001c]` and level `G[0x98abc]`;
- the side's divine power pool `G[0x9a200 + side]`.
A save made in battle keeps them. FIELD also copies some of them aside and back (`FIELD@0xd55f`..`@0xd865`). SETUN
rebuilds them from the tables and the character cells at every set-up.

## The world: places, town sites, quests, lands, objects and stages

INIT2 builds these six tables at boot, in this order: ZOINIT, SIINIT, QUINIT, LAINIT, OBINIT, STINIT
(`INIT2@0x0`..`0x4e`); the appends' `$1$` and `$2$` fragments add records after the base's. The world map is AMINIT's 18
× 32 grid at `G[0x2f004a]` ("AMINIT" above), whose cells hold ZOINIT ids. A zone holds hexes; a hex holds quests; a
quest names the stage it is done in; a stage is played on an MPINIT map, whose cells hold LAINIT lands and OBINIT
objects. The screens: TOWN (the base, 終の御祠), ALLMAP (the world map), SELSTAGE (a zone's hexes and stages), BRIEF (the
briefing), FIELD (the hex battle), RESULT, GETMEDAL, CHECKCONTRACT, AIM and INFOQU.

A story flag is `G[0xee6 + flag − 1] == 1` throughout (CHECKCONTRACT@0x113, ALLMAP@0x17c2).

### ZOINIT (world places: zones and their hexes)

Leader `G[0x2f028b]` (the kind), capacity 1000; 345 records, ids 1..731: 319 in the base, 23 from `$1$`, 3 from `$2$`.
The first write is the kind (`G[0x2f028c]` = 1 for id 1). One id space holds both kinds: zones are kind 1 (ids
1..31, 40..42 from the first append: へタレスの迷宮, 美白扇, 神楼の源泉, and 51 from the second: ＢｕｇＢｕｇ編集部, with the required story
flag 8139), hexes kind 2 (ids 121..731; the second append's 690 and 731, both in zone 51). The grid runs from
`G[0x2f028b]` to `G[0x2f3552]`, 13 arrays of 1000; QUINIT's loop cell `G[0x2f3553]` follows.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x2f028b]` | 1 |  | 345 | 1×35, 2×310 | kind: 1 zone, 2 hex |
| `G[0x2f0673]` | 1 |  | 310 | 1..51, 35 distinct | a hex's zone (ZOINIT id) |
| `G[0x2f0a5b]` | 1 |  | 0 |  | never written, no reader |
| `G[0x2f0e43]` | 3 | 0 | 34 | 8103..8139 | required story flags |
| `G[0x2f19fb]` | 3 |  | 0 |  | forbidding story flags: never written, read at ALLMAP@0x16fe |
| `G[0x2f25b3]` | 1 |  | 0 |  | never written, no reader |
| `G[0x2f299b]` | 1 |  | 35 | ZI001.AGF … | a zone's world map picture |
| `G[0x2f2d83]` | 1 |  | 35 | ZN001.AGF … | a zone's name picture |
| `G[0x2f316b]` | 1 |  | 0 |  | never written, no reader |
| `GS[0x1bdbf]` | 1 |  | 56 | 終の御祠 / デナスの森 / ネリオス山岳地帯 | the name |

The names: all 35 zones, hex 281 (禮拜の御蔭) and the first append's 20 hexes (へタレスの迷宮, 温泉マップ01,
温泉マップ02); the second append's two hexes have none.
QUINIT's strings start at `GS[0x1c1a7]`, 1000 cells on.

How the scripts read it:

- **The world map's textures.** SETWORLDTEX@0xa2..0xcc loads the picture of each id 1..99 of kind 1 on texture
  0x12c + id. SETTOWNTEX@0x9c puts zone 1's name picture on texture 0x52; BRIEF@0x506 and SELSTAGE@0x8a4 draw the
  current zone's.
- **Opening a place.** ALLMAP label_1622 (`ALLMAP@0x1622`..`0x1747`) opens an id when it is a zone with a picture,
  or a hex whose zone is open, and every required flag is set and no forbidding flag is; it then sets bit 0 of
  `world_place_states` (`ALLMAP@0x173b`). ALLMAP label_111a keeps a copy of the states in its local 0x1a54.
- **The grid position.** ALLMAP clears `G[0x37252f]` and `G[0x372917]` (`ALLMAP@0x14ba`) and fills them from
  AMINIT's grid with each id's column and row (`ALLMAP@0x15dd`..`0x15f0`). The camera (`ALLMAP@0x26d`..`0x2ba`)
  and SELSTAGE (`SELSTAGE@0x63a`, `@0xaad`) place things 60 pixels a column and a row from them.
- **The current place.** TOWN@0x4 sets `G[0x5f00]` = 1 and copies its name into `GS[0x34a]` (TOWN@0x10).
  SELSTAGE lists the hexes of the zone `G[0x5f00]` (`SELSTAGE@0x612`..`0x6c2`, `@0xa7c`) and INFOLG@0x6f1 shows
  the name.

### SIINIT (the town's sites)

Leader `G[0x2f7ba5]` (the kind), capacity 30; 14 records, ids 1..12, 21, 22, all in the base (`$1$SIINIT` and
`$2$SIINIT` are empty). The four integer arrays are 30 apart (0x2f7ba5, 0x2f7bc3, 0x2f7be1, 0x2f7bff); SHINIT's cells
start at `G[0x2f7c1d]`, which closes the grid, and its shop lines at `GS[0x1c995]`, right after SIINIT's names.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x2f7ba5]` | 1 |  | 14 | 1×11, 2×1 (site 1), 3×2 (21, 22) | kind; no reader |
| `G[0x2f7bc3]` | 1 |  | 12 | TN001.AGF … TN012.AGF | the site's picture |
| `G[0x2f7be1]` | 1 |  | 12 | 220..950 | x on the town screen |
| `G[0x2f7bff]` | 1 |  | 12 | 200..585 | y on the town screen |
| `GS[0x1c977]` | 1 |  | 14 | 終の御祠を出る / 神の戒土の部屋 / 教室 | the name; no reader |

- SETTOWNTEX@0xfc loads each site's picture on texture 0x12c + site; TOWN label_99a places it at x, y
  (`TOWN@0x9ad`, `@0x9c0`).
- TOWN rebuilds the saved `G[0x66d3]` (bit 0 shown, bit 1 has an event): it clears it (`TOWN@0x86e`) and sets it
  for each site with a scene (`TOWN@0x8eb`, `@0x9a1`). Site 1 is added when `G[0x66d4] & 2`, `G[0xa4a13]` and
  `G[0xb004e]` are all 0 (`TOWN@0x8f6`..`0x92c`).
- The scene at a site is `town_site_scenes` `G[0x46d9][site]`, a SCINIT id or −1, which SCJUMP's visit rules fill ("SCJUMP" above). TOWN@0x8a1..0x8dd copies the scene's three
  characters `G[0xc2ca6][scene][0..2]` into `G[0x4715][site]`. A click on a site with bit 1 plays it: `G[0x0]` = 1,
  `G[0x4602]` = the scene, `G[0x4603]` = `G[0xbb776][scene]` (`TOWN@0x69a`..`0x6e4`); otherwise `G[0x0]` = 3.
- `town_site_scene_marks` `G[0x46f7][site]`, the scene's mark, is drawn at the site through `G[0x372d64]` and
  `town_site_mark_pictures` `G[0x372d00]` (`TOWN@0xc1e`).

### QUINIT (quests, posted on hexes and done in stages)

Leader `G[0x2f393c]` (the sort key), capacity 1000; 310 records, ids 1..642: 288 in the base, 20 from `$1$`, and 641
and 642 from `$2$`, the BugBug stages' 初回クリア quests on hexes 731 and 690 (rewards ＨＰ＋１００ and the
ＢｕｇＢｕｇ２５０号 medal). Each
record writes its sort key first and `G[0x2f3554]` = 1 last, so the grid starts at `G[0x2f3554]`; `G[0x2f3553]`,
just below it, is the loop cell CHECKCONTRACT, FIELD and GETMEDAL walk the quests with. The grid ends at
`G[0x2f7ba3]`, and SIINIT starts at `G[0x2f7ba5]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x2f3554]` | 1 |  | 310 | 1 | 1 on every quest (INFO@0x1d6) |
| `G[0x2f393c]` | 1 |  | 310 | 10..6420 | the list order |
| `G[0x2f3d24]` | 1 |  | 310 | 121..731 | the hex (ZOINIT id) |
| `G[0x2f410c]` | 1 |  | 310 | 11..512 | the stage (STINIT id) |
| `G[0x2f44f4]` | 3 | 0 | 33 | 3013..8431 | required story flags |
| `G[0x2f50ac]` | 3 |  | 0 |  | forbidding story flags: never written |
| `G[0x2f5c64]` | 1 |  | 310 | 1..7 | the kind |
| `G[0x2f604c]` | 1 |  | 85 | 1..3352 | the kind's target |
| `G[0x2f6434]` | 1 |  | 115 | 1..30 | the count needed |
| `G[0x2f681c]` | 3 | 0 | 89 | 8204..8305 | story flags needed to achieve |
| `G[0x2f73d4]` | 1 |  | 310 | 901..2724 | the reward, a SKINIT id |
| `G[0x2f77bc]` | 1 |  | 310 | 1 | the reward's count |
| `GS[0x1c1a7]` | 1 |  | 310 | 初回クリア / … | the title |
| `GS[0x1c58f]` | 1 |  | 310 | 適性試験区域Ａの勝利条件を達成 / … | the description line |

**Opening and achieving (CHECKCONTRACT).** CHECKCONTRACT walks every quest with a title (`CHECKCONTRACT@0x0`..`0x73`).
For a quest not yet achieved it sets bit 1 of `quest_states` (`@0x7b`), and returns unless the hex is open
(`world_place_states` bit 0, `@0x80`..`0xa8`), the stage's `stage_states & 3` is 3 (`@0xa9`..`0xd1`), every
required flag is set (`@0xef`..`0x128`) and no forbidding flag is (`@0x149`..`0x182`); then it sets bit 0 and
resets bit 1 (`@0x186`..`0x199`). A quest whose `state & 7` is 1 is then tested (`label_19f`): kind 1 needs its
stage cleared (`stage_cleared`, `@0x19f`..`0x1d6`), any other kind needs `quest_progress` ≥ the count
(`@0x1d9`..`0x1ee`); then every achieve flag must be set (`@0x213`..`0x24c`), and bit 2 is set (`@0x257`).

**The kinds** (310 records: 1×106, 2×17, 3×9, 4×34, 5×89, 6×30, 7×25). Progress is counted only on a quest whose
`state & 7` is 1, in its stage (`quest_stages` equal to `G[0x5efc]`, or 0):

| kind | achieved when | target | evidence |
|---|---|---|---|
| 1 | its stage is cleared | none | CHECKCONTRACT@0x19f |
| 2 | a unit is defeated, count times | a unit id, matched with FIELD's local 0xc02 (603, 602, 1000) | FIELD@0xb317..0xb356 |
| 3 | a skill is obtained | a SKINIT id (2512 伐採, 1503 戦士の盾) | GETMEDAL@0xc8d..0xccc |
| 4 | an object kind is dealt with, count times | an OBINIT kind (12 財宝, 301 木の宝箱, 319 鉄扉) | FIELD@0x8c93..0x8cd2, @0xc51a..0xc559 |
| 5 | its achieve flags are set | none | (no counter; count 0) |
| 6 | every enemy is defeated | 0 | FIELD@0x27b0..0x287d |
| 7 | `G[0xa6d3c][x]` is counted up, count times | 1..3, matched with FIELD's local 0xc01 | FIELD@0xb28c..0xb3fb |

All 89 quests of kind 5 carry achieve flags; no other kind does.

**The reward.** ALLMAP hands a quest's reward to GETMEDAL: `G[0x1f1aba]` = `G[0x2f73d4][quest]`, `G[0x1f1abb]` =
`G[0x2f77bc][quest]`, then `call-script GETMEDAL` (`ALLMAP@0x1015`..`0x102d`). GETMEDAL shows the skill's name
`GS[0x18da9][id]` (`GETMEDAL@0x285`) and adds the count to every open kind-3 quest whose target is that skill
(`GETMEDAL@0xc39`..`0xccc`). ALLMAP then sets `G[0xad4c0][quest]` = 1 and stores it in the shared profile
(`ALLMAP@0x1087`..`0x109a`), and sets bit 3 of the quest's state (`ALLMAP@0x10a4`).

**What the screens show.** AIM@0x16b, INFOQU@0x7b2 and RESULT@0x4c8 sort by the sort key; INFOQU@0xb9a,
SELSTAGE@0x18bf and ALLMAP@0x297a show the description; INFOQU@0xbaa and SELSTAGE@0x18cf the reward.
RESULT@0x4b4..0x564 counts the stage's quests and the achieved ones for its percentage.

**Per hex and per stage.** ALLMAP@0x1302..0x14b0 clears and rebuilds `G[0x62e9][hex]` (the quest on the hex,
`@0x134d`), and per stage `G[0x377fd9]` (its quests), `G[0x377bf1]` (achieved) and `G[0x377809]` (100 ×
achieved / count), which BRIEF@0x5f4..0x628 and SELSTAGE@0x126f..0x12c6 draw. It also folds the quest states into
the hex's and its zone's `world_place_states` (`ALLMAP@0x1375`..`0x1408`).

### LAINIT (lands: the terrain of a map cell)

Leader `GS[0x1c99b]` (the name), capacity 100; 23 records, ids 0..91: 22 in the base, one from `$1$` (26 温泉:
`G[0x35bfda]`, `G[0x35c0a2]`, `G[0x35c106]`, `GS[0x1c9b5]`); `$2$LAINIT` is empty. The integer arrays are 100 apart from
`G[0x35bfc0]`. Only land 91 (テーマパーク) writes `G[0x35c024]`, which the inference misses; the leader names it in `arrays`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x35bfc0]` | 1 |  | 22 | 0x9e9e9e, 0xffffff, 0xacffff … (6 distinct) | the minimap colour |
| `G[0x35c024]` | 1 |  | 1 | 1 (land 91) | always revealed |
| `G[0x35c088]` | 1 |  | 19 | 1..6 | the class |
| `G[0x35c0ec]` | 1 |  | 15 | 1..4 | the effect |
| `GS[0x1c99b]` | 1 |  | 23 | 断崖 / 絶壁 / 橋 | the name |

- The colour is the briefing minimap's cell colour once the cell is revealed, else 0x202020 (BRIEF@0xa02);
  FIELD@0xec85 reads it too.
- A land with `G[0x35c024]` stays revealed in `stage_revealed_rows` (FIELD@0x2c6, `@0xdb68`).
- The class: STATUS@0x5e7..0x618 draws its icon (row (class − 1) × 31 of texture 0x8e); ATSEEK@0xbab stops an
  attack range on a cell with no land. MVSEEK, SETROUTE, SETPASS, SETRANGE, BOMBSEEK, CHECKSS2, ORGANIZE and
  SKACTCHECK read it as well, likely for movement; what each class allows is not read.
- The effect: STATUS@0x629..0x653 draws its icon (column (effect − 1) × 45 of texture 0x8f); CALCDAMAGE@0x764 and
  CHECKACT@0xa5 read it, likely a combat modifier; not read.
- The name: STATUS@0x667.

Between LAINIT and OBINIT lie two scalars, `G[0x35c150]` and `G[0x35c151]`: the OBINIT id in hand, set by OPEN and
READYFIELD (to 0x65 or 0x35d) and read by SETOBJ. Below LAINIT lie the cells of the map in play (`G[0x35b5e4]`..
`G[0x35bfbf]`), MPINIT's.

### OBINIT (object kinds: what a map cell may hold)

Leader `GS[0x1c9ff]` (the name), capacity 1000; 259 records, ids 1..917: 234 in the base, 8 from `$1$`, and 17 from
`$2$`, the BugBug office's (901..917: ガラスの壁, パーテーション, 絨毯, 観葉植物, ＥＬドア, ＥＬ柱 and ２５０号). The integer
grid runs from `G[0x35c152]` to `G[0x3603b9]` (17 arrays of 1000); the strings from `GS[0x1c9ff]` to `GS[0x1d99e]`.
The start points (スタート地点① …) write only a name.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x35c152]` | 1 |  | 254 | picture sheets | the picture |
| `G[0x35c53a]` | 2 | 0..1 | 172 | SES001.WAV … | two sound effects |
| `G[0x35cd0a]` | 1 |  | 254 | 80..260 (128×213) | a frame's width |
| `G[0x35d0f2]` | 1 |  | 254 | 80..2000 (250×209) | a frame's height |
| `G[0x35d4da]` | 1 |  | 254 | 1..25 | the frame count |
| `G[0x35d8c2]` | 1 |  | 41 | 60..160 | the frame time |
| `G[0x35dcaa]` | 1 |  | 105 | 1 | not read (STATUS@0x761, FIELD@0xdd97) |
| `G[0x35e092]` | 1 |  | 17 | 1 | not read (STATUS@0x6e5 picks a layer by it; FIELD@0x8b72) |
| `G[0x35e47a]` | 1 |  | 4 | 1 | not read (FIELD@0xbbdb, `@0xedd0`) |
| `G[0x35e862]` | 1 |  | 19 | 1×3, 2×15, 4×1 | the class |
| `G[0x35ec4a]` | 1 |  | 32 | 1 | passable |
| `G[0x35f032]` | 1 |  | 48 | 1 | blocks attacks |
| `G[0x35f41a]` | 1 |  | 11 | 1 | not read (SETOBJ@0x72, FIELD@0x632) |
| `G[0x35f802]` | 1 |  | 2 | 1 | not read (FIELD@0xc573) |
| `G[0x35fbea]` | 1 |  | 176 | 2501..2512 | the skill that deals with it (SKINIT id) |
| `G[0x35ffd2]` | 1 |  | 219 | 1 | has an info panel |
| `GS[0x1c9ff]` | 1 |  | 259 | スタート地点① / 神力石 / 木の宝箱 | the name |
| `GS[0x1cde7]` | 3 | 0..2 | 219 | 神力を回復する石 / … | three description lines |

- **Drawing.** SETMAPTEX@0x1e7..0x218 loads the picture of each kind on the map on texture `G[0x95d8a][kind]`,
  and those of kinds 11 (神力石) and 866 (氷結) on textures 0x56 and 0x57 (SETMAPTEX@0x101..0x116). FIELD@0xdf9b..
  0xe00b draws frame k of the sheet at y = height × k, width × height, centred on the cell, and animates it with
  `animate-gfx-srcrect-loop` (frame time, frame count). STATUS@0x761..0x7a7 draws it from the same fields.
- **Sounds.** FIELD@0x8b4d..0x8b6f plays column 1 when an object of class 0 or 2 is dealt with; FIELD@0x84e7 plays
  kind 11's column 0.
- **Class.** FIELD@0xc484 clears the cell's object (`G[0x955fa]`) when its class is 2; MVSEEK@0x185 tests 0 or 2.
  Class 1 is the chests (木の宝箱), 2 the things taken (神力石, 財宝). What 4 means is not read.
- **Passable and blocking.** MVSEEK@0x148 treats an object with `G[0x35ec4a]` = 0 as an obstacle; 神力石, 財宝 and
  帰還の門 have 1, 岩 and 鉄扉 0. ATSEEK@0xbd1 ends an attack range at an object with `G[0x35f032]` (鉄扉 has it);
  BOMBSEEK@0x90b and SETPASS@0x1c8 read it too. STATUS@0x80e..0x897 draws a mark for each.
- **The info panel.** STATUS shows it only for a kind with `G[0x35ffd2]` (STATUS@0x6b1): the name (STATUS@0x89a),
  the skill's name `GS[0x18da9][G[0x35fbea][kind]]` (STATUS@0x8ad; 2506 on 101 kinds, 2512 伐採 on 36) and the
  three description lines (STATUS@0x8c4..0x8f7).
- `G[0x96172][kind]` counts the objects of a kind left on the map: FIELD@0x391 clears it, FIELD@0x8bd6 takes one
  off when an object is removed; STINIT's condition column 1 tests it.

After the grid, `G[0x3603ba]`..`G[0x360805]` are 50-cell arrays that INIT2 label_396 and BRIEF label_cbb clear: the
map's objects in play (MPINIT's). A 50-cell string gap `GS[0x1d99f]`..`GS[0x1d9d0]` lies before STINIT's names.

### STINIT (stages: the battles a quest is done in)

Leader `GS[0x1d9d1]` (the name), capacity 1000; 123 records, ids 11..512: 108 in the base, 13 from `$1$`, and 511
ＢｕｇＢｕｇ編集部 and 512 ＢｕｇＢｕｇ編集長室 from `$2$`, in zone 51. The integer
grid runs from `G[0x360806]` to `G[0x37252d]` (73 blocks of 1000); `G[0x37252e]` is a scalar (AIINIT's briefing
picture, BRIEF@0xa41), and the ALLMAP-built `world_place_grid_columns` and `_rows` follow. The stage in play is
`G[0x5efc]`. Where a field has two columns indexed by `stage_cleared[stage]`, column 0 is the first play and
column 1 a replay.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x360806]` | 1 |  | 123 | SN011.AGF … | the name picture |
| `G[0x360bee]` | 1 |  | 123 | SO023U.AGF … (23 distinct) | a picture for texture 0x52 |
| `G[0x360fd6]` | 2 | 0..1 | 91 | SO032AA.AGF, SO032AB.AGF … | two overlay layers |
| `G[0x3617a6]` | 1 |  | 25 | 1 | the map starts revealed |
| `G[0x361b8e]` | 1 |  | 66 | 1 | may leave before a clear |
| `G[0x361f76]` | 2 | 0..1 | 42 | 1, 3 | overlay draw mode |
| `G[0x362746]` | 2 | 1 | 42 | 100 | overlay pulse starts opaque |
| `G[0x362f16]` | 2 | 0..1 | 47 | 1000..10000 | overlay pulse period |
| `G[0x3636e6]` | 2 | 0..1 | 25 | 40, 60 | overlay drift distance |
| `G[0x363eb6]` | 2 | 0..1 | 19 | 6000 | overlay drift period |
| `G[0x364686]` | 1 |  | 22 | 1..4 | the weather kind |
| `G[0x364a6e]` | 1 |  | 22 | 100..4000 | the weather amount |
| `G[0x364e56]` | 2 | 0..1 | 17 | FIRE.X, EF0001.AGF, $1$SAKURA1.X … | the weather's picture or meshes |
| `G[0x365626]` | 1 |  | 123 | 1..51 | the zone (ZOINIT id) |
| `G[0x365a0e]` | 1 |  | 123 | 11..512 | the map (MPINIT id) |
| `stage_deployment_sets` `G[0x365df6]` | 1 |  | 123 | 1×120, 2×2, 3×1 | the deployment set, copied into `deployment_set` `G[0xb24c3]` ("USINIT" below) |
| `G[0x3661de]` | 6 | 0..2 | 123 | 1..32 | two sets of three characters |
| `G[0x36794e]` | 2 | 0 | 16 | 1 | not read (FIELD@0x3b1 sets bit 2 of local 0xbe1) |
| `G[0x36811e]` | 2 | 0..1 | 123 | 16..34 | the music |
| `G[0x3688ee]` | 1 |  | 123 | 0..5 | the map's facing |
| `G[0x368cd6]` | 1 |  | 123 | 3..10 | the start column |
| `G[0x3690be]` | 1 |  | 123 | 3..10 | the start row |
| `G[0x3694a6]` | 1 |  | 54 | 11..511 | the prerequisite stage |
| `G[0x36988e]` | 7 | 0..3 | 123 | flags 2..10000 | required story flags |
| `G[0x36b3e6]` | 7 | 0 | 10 | 3253..8382 | forbidding story flags |
| `G[0x36cf3e]` | 1 |  | 122 | 2..50 | the level |
| `G[0x36d326]` | 1 |  | 0 |  | never written; FIELD@0x11b reads bit 0 |
| `G[0x36d70e]` | 4 | 0..3 | 123 | −2..8334 | victory and defeat conditions |
| `G[0x36e6ae]` | 2 | 0..1 | 123 | 1 | reaching the turn limit wins |
| `G[0x36ee7e]` | 2 | 0..1 | 121 | 16..51 (51×235) | the turn limit |
| `G[0x36f64e]` | 5000 cells |  | 0 |  | never written, no reader (to `G[0x3709d5]`) |
| `G[0x3709d6]` | 1 |  | 50 | RGB colours | the light colour |
| `G[0x370dbe]` | 4 | 0..3 | 123 | 1..5 | first-clear bonuses |
| `G[0x371d5e]` | 1 |  | 54 | 1..52 | the entry line's speaker |
| `G[0x372146]` | 1 |  | 54 | ELD0043.OGG … | the entry line's voice |
| `GS[0x1d9d1]` | 1 |  | 123 | 適性試験区域Ａ / 適性試験区域Ｂ / 適性試験区域Ｃ | the name |

How the scripts read it:

- **Availability (ALLMAP label_1748).** ALLMAP clears `stage_states` (`ALLMAP@0x12b6`) and walks the stages: a
  stage whose prerequisite is not cleared is skipped (`ALLMAP@0x1756`); one whose required flags are all set and
  forbidding flags none (`ALLMAP@0x179e`..`0x181c`) gets bit 0; it gets bit 1 when each of its characters (the set
  `stage_cleared[stage]`) has `G[0xa2183][char] & 0x10007 == 0x10003` (`ALLMAP@0x185e`..`0x18d1`). SELSTAGE@0x7c2..
  0x7ff lists the current zone's stages with bit 0.
- **The briefing.** BRIEF@0x3d..0x50 copies the map into `field_map` and `stage_deployment_sets` into `deployment_set`; it draws
  the zone's and the stage's name pictures (BRIEF@0x506, `@0x51b`), the level (BRIEF@0x5de), the quest percentage,
  the characters' faces (CNINIT's `G[0x1c80b5]`, BRIEF@0x6b5..0x728) and the minimap, rotated by the facing
  (BRIEF@0x8f4) and coloured by land (BRIEF@0xa02).
- **Field set-up (FIELD@0x0..0x186).** FIELD copies the name into `GS[0x34a]` (FIELD@0x0), the map (FIELD@0xba),
  the music of column `stage_cleared` into `G[0x95048]` (FIELD@0xd2..0xe4, played at FIELD@0x9ae), the start cell
  into `G[0x96945]`, `G[0x96946]` (FIELD@0xfc, `@0x108`), the conditions into `G[0x95049..0x9504c]` on the first
  play only (FIELD@0x10d..0x156), and the light colour into `G[0x9a20f]` (FIELD@0x15d..0x186; 0 is 0xffffff). A
  stage that starts revealed sets every row of `stage_revealed_rows` to 0x7fffffff (FIELD@0x24b..0x269).
- **Pictures and weather (SETMAPTEX).** SETMAPTEX@0x8c loads `G[0x360bee]` on texture 0x52 and the overlays on 0x53
  and 0x54 (SETMAPTEX@0xcc). The weather (SETMAPTEX@0x222..0x3f7), off when option `G[0x4f55]` bit 3 is set: 2
  snow, its flake the picture in column 0 or a white 10 × 10 square; 3 leaves from two meshes (FIRE.X) under a
  0xcc9966 light; 4 leaves from two meshes ($1$SAKURA1.X); any other nonzero kind (1 in the data) rain. The amount
  is each effect's first operand.
- **Overlays (FIELD label_e015, FIELD@0xe015..0xe1bc).** Each layer is element 0x30958 + k, layer 0 at the left
  and layer 1 at the right edge; `gfx-draw-color` takes the draw mode; with a pulse period the alpha loops,
  starting opaque when `G[0x362746]` is set (FIELD@0xe0db..0xe16f); with a drift period the layer drifts the
  distance, leftward for layer 0 and rightward for layer 1 (`set-translation-cycle`, FIELD@0xe178..0xe1ae).
- **Conditions (FIELD@0x28e7..0x2b12).** Column 3 is a story flag; when it is set the battle is lost (敗北条件達成,
  FIELD@0x28fb; so is the allied leader's retreat, 味方リーダー撤退, FIELD@0x28e7). With columns 0..2 all 0 nothing
  more is tested. Column 0: −1 every enemy defeated, −2 a test over units 1..49 (not read), another value the
  unit whose `G[0x98aee]` matches defeated (FIELD@0x295d..0x2abb). Column 1, an OBINIT kind (12 財宝, 501 岩): no
  object of it may be left (`G[0x96172][kind] > 0` blocks). Column 2 a story flag that must be set. Then the
  battle is won (勝利条件達成, FIELD@0x2b04): `battle_result` = 1. Stage 11 has −1 in column 0, stage 12 has 501 in
  column 1, stage 142 has −2.
- **The turn limit.** When the turn counter `battle_turn` reaches `stage_turn_limits` (`G[0x36ee7e]`), the
  battle is won if `stage_turn_limit_wins` (`G[0x36e6ae]`) is set, else lost (制限時間経過, FIELD@0x3ce4..0x3d34). Every stage sets column 1,
  so a replay ends in a win at its limit.
- **Leaving.** FIELD's command 6, 戦場から撤退, asks 探索を終了しますか？ (ending the exploration) when
  `confirm_commands` bit 1 is set, and sets `battle_result` to 3 (FIELD@0x1a25..0x1aa1). It plays a refusal on a
  stage not yet cleared whose `stage_leave_any_time` (`G[0x361b8e]`) is 0 (FIELD@0x19e7..0x1a19), and
  FIELD@0x10c1b greys it; SELSTAGE@0x105d and `@0x10ba` mark the stage. Run in the port on stage 41 (トール街道西部,
  not cleared, `stage_leave_any_time` 1): the retreat on turn 1 ends the battle with result 3.
- **The entry line.** On entering a stage not yet cleared that has a voice, FIELD@0xda5..0xe3e takes the speaker
  into `G[0xb8d00]` and picks a character's entry (`G[0x18a854]`, `G[0x18b7f4]`, `G[0x1934f5]`); where the voice
  plays is not read.
- **The result.** RESULT@0x480..0x4af marks the stage cleared on a victory of an uncleared stage, and sets its
  local 0x28. RESULT@0x278..0x31a shows the nonzero first-clear bonuses (pictures SO031E..H.AGF on textures
  0x91..0x94) and RESULT@0xa89 their numbers; on that first clear RESULT@0xbae..0xc8f adds column k to
  `G[0xa4a78][char][k]` (clamped 0..999) for characters 1..99 with `G[0xa2183]` bit 1 set and
  `G[0x23607c][char][1]` nonzero.
- `G[0x361b8e]` is also read by AIM@0x2ae; `G[0x36794e]` by FIELD@0x11a0a and `@0x11b0d`; STINIT's zone by the
  scenes SC2050, SC2200, SC2400, SC3300 and SC3450.

### What is saved

None of the six tables is saved: they are above the prefix (`0xb3e48`) and rebuilt at every boot. Their consumers
keep these cells below it:

| cell | kept by | what |
|---|---|---|
| `G[0x5efc]` | SELSTAGE@0x571 (and SC2050@0x1438f) | the stage in play |
| `G[0x5f00]` | TOWN@0x4, ALLMAP@0x25a..0x12b1, BRIEF@0x430 | the world place the party is at |
| `G[0x5f01]` [1000] | ALLMAP | by ZOINIT id: bit 0 open, bits 1..3 its quests' state |
| `G[0x62e9]` [1000] | ALLMAP@0x1302 | by hex, the quest on it (rebuilt whenever ALLMAP runs) |
| `G[0x46d9]` [30] | SCJUMP's visit rules ("SCJUMP") | by site, the SCINIT scene waiting there, or −1: `town_site_scenes` |
| `G[0x46f7]` [30] | SCJUMP's visit rules | by site, the waiting scene's mark, 1 to 4: `town_site_scene_marks` |
| `G[0x4715]` [30][3] | TOWN@0x8a1 | by site, the waiting scene's three characters |
| `G[0x66d3]` [30] | TOWN | by site: bit 0 shown, bit 1 has an event |
| `G[0xa323e]` [1000] | CHECKCONTRACT, ALLMAP | by quest: bit 0 available, 1 not available now, 2 achieved, 3 reward collected |
| `G[0xa3626]` [1000] | FIELD, GETMEDAL | by quest, its progress count |
| `G[0xad4c0]` [1000] | ALLMAP@0x1087 | by quest, 1 once its reward is collected; also in the shared profile |
| `G[0x9655a]` [1000] | RESULT@0x4af | by stage, 1 once cleared |
| `G[0xb2a71]` [1000] | ALLMAP@0x12b6 | by stage: bit 0 available, bit 1 its characters ready (rebuilt whenever ALLMAP runs) |
| `G[0x6701]` [1000][100] | FIELD, DELLAND | by stage, a row mask of revealed cells |
| `G[0xa4a78]` [char][4] | RESULT@0xc38 | by character, four counters the first-clear bonuses add to: `character_board_points` |
| `G[0x66fd]`, `G[0x95047]`, `G[0x95048]`, `G[0x95049..0x9504c]`, `G[0x96945]`, `G[0x96946]`, `G[0x9a20f]` [5] | BRIEF, FIELD | the stage's map, facing, music, conditions, start cell and light in play |
| `GS[0x34a]` | FIELD@0x0, TOWN@0x10 | the current place's name |

The quest, world place and stage states are the progress a save carries; the per-hex quests and the stage states
are rebuilt from the tables and the flags whenever ALLMAP runs, so a mod that changes those tables changes them on
the next visit to the world map.

## Battle: routines, animations, effects and the briefing

神のラプソディ's battle is a strategy battle on a hex map. It runs inside FIELD: there is no BTLMAIN, ANIME or
SETEFFECT, and FIELD plays the animations itself. Four tables belong to it. RTINIT (the computer's routines) and
BTANINIT2 (the animations) are built at boot. BTANINIT (the effects) and AIINIT (a stage's conditions and advice) run
on demand from their hook chains ("Hook chains").

| table | records | ids | capacity | leader | the first append | the second append |
|---|---|---|---|---|---|---|
| RTINIT | 748 steps of 75 routines | routines 1..80, steps 0..16 | 1000 routines × 50 steps | `G[0x239c1e]` | `$1$RTINIT` writes nothing | routine 80, steps 0..4 |
| BTANINIT2 | 343 animations | 1..1523 | 2000 | `G[0x2ef023]` | animation 585 | animations 587, 588, 860, 861 |
| BTANINIT | 188 effects, 490 blocks | 11..917 | 9 effect slots | (on demand) | effect 367 | effects 376..379 |
| AIINIT | 123 stages | 11..313, 401..425, 511, 512 | (one stage at a time) | (on demand) | 13 stages | stages 511, 512 |

### RTINIT (battle routines)

Leader `G[0x239c1e]`, capacity 50000 with 50 slots a row. The id is `50 × routine + step`, so a routine has up to
50 steps. The records are 748 steps of 75 routines, ids 1..80 (16..20 are unused): 743 steps of 74 routines in the
base layer, ids 1..79, and routine 80's five steps in `$2$RTINIT` (ids 4000..4004); `$1$RTINIT` is only an `exit`.
Routine 80 is ＢｕｇＢｕｇ創刊号's (CNINIT `G[0x1b7715 + 2703]`): rules 12 and 11 at HP 70%, rule 54, rule 51 to the
cell (18, 1), then rule 1. There are ten arrays. Eight hold one cell a step; the two flag arrays hold three. All
of them line up modulo 50000, and no write comes before a record's first field.

MVRTN runs a computer unit's turn (FIELD@0x48b2). It takes the routine in play `G[0x239c1c]` from the acting unit's
`G[0x99548 + unit]`, the unit being `G[0x988c6]` (MVRTN@0xc3..0xca). It calls SETRANGE and SETACTLIST
(MVRTN@0xf8, @0x100), then walks the steps `G[0x239c1d]` 0..49 (MVRTN@0x106..0x115). For each step it checks the
flags, the use limit and the chance, then runs the step's rule script (MVRTN@0x2b6). It stops at the first rule that
leaves a nonzero result in `G[0x239c1b]` (MVRTN@0x2d7). If no rule does, the result is 1 (MVRTN@0x2e1..0x2ef).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x239c1e]` | 1 |  | 748 | 1..62, 31 distinct | The step's rule. Rule n runs RTN_M0nn: MVRTN sets locals `7 + n` to the scripts 0x4955..0x497a (MVRTN@0x0..0xb9) and runs local `7 + rule` (MVRTN@0x123, @0x2b6). 0 ends the routine. The table's leader. |
| `G[0x245f6e]` | 1 |  | 748 | 10..100, 11 distinct | The percent chance the step runs: it runs when `random-modulo 100` is below it (MVRTN@0x291..0x2a8). |
| `G[0x2522be]` | 1 |  | 124 | 1..80, 9 distinct | The rule's first argument. In RTN_M011 it is the least the side's pool `G[0x9a200 + side]` must hold; the check applies while the difficulty `G[0x4f40]` is below 2 (RTN_M011@0x0..0x43). Other rules read it their own way. |
| `G[0x25e60e]` | 1 |  | 446 | 1..3639, 21 distinct | The second argument. For RTN_M011..M013 it is an HP percent, 0 for any hurt unit (RTN_M011@0x1c9..0x216). For RTN_M021..M025, M031..M035 and M041 it is the action (a SKINIT id) the step must use, 0 for any on the list (RTN_M021@0x4a..0xa2). |
| `G[0x26a95e]` | 1 |  | 295 | −1..99, 8 distinct | The third argument. In RTN_M024, M031, M032 and M061 it is the side the target must be on, −1 for any (RTN_M031@0x16d..0x17b). In RTN_M022, M023, M025, M026 and M036 it picks one of three modes, 0..2. |
| `G[0x276cae]` | 1 |  | 247 | −1..2151, 20 distinct | The fourth argument. In RTN_M026, M033 and M036 it is the side, −1 for any (RTN_M026@0x252..0x259). In RTN_M024, M032 and M061 it must equal the target's CNINIT `G[0x18a854 + character]`, values such as 1154 and 2151 (RTN_M024@0x1d7..0x1de, RTN_M032@0x192..0x1a0). In RTN_M051 it is a cell's x, put in `G[0x37685f]`. |
| `G[0x282ffe]` | 1 |  | 23 | 1..18, 13 distinct | The fifth argument, read only by RTN_M051: the cell's y, into `G[0x376860]`, with the fourth argument as x. |
| `G[0x28f34e]` | 1 |  | 7 | 1×7 | How many times the step may run. MVRTN skips it once the unit's count `G[0x9957a + 50 × unit + step]` has reached the limit; 0 means no limit (MVRTN@0x248..0x285). |
| `G[0x29b69e]` | 3 | 0 | 35 | 3152..10000, 15 distinct | Up to three story flags the step needs. Each nonzero flag must be 1 in `G[0xee6 + flag − 1]` (MVRTN@0x163..0x1cb). |
| `G[0x2c008e]` | 3 | 0 | 24 | 2552×1, 3001×2, 3003×1, 3152×5, 4251×12, 4501×3 | Up to three story flags that forbid the step: it is skipped while one is 1 (MVRTN@0x1dd..0x245). |

The rule scripts, from what they call and leave:
- **The result.** `G[0x239c1b]` is a set of bits, and FIELD acts on them after MVRTN (FIELD@0x48b5..0x4926).
  Value 2 moves the unit to the cell `G[0x9888a]`, `G[0x9888b]`. Value 4 uses the action in `G[0x98a58 + unit]`
  on the cell `G[0x9888c]`, `G[0x9888d]`. Value 8 runs FIELD's label_88a7 on that cell. Value 1 alone runs none of
  these, and FIELD goes on to label_c637 (FIELD@0x4929).
- **Families.** RTN_M001 always holds: it counts the step and leaves 1 (RTN_M001@0x0..0x1d). RTN_M002 sets the bit
  for 8 (RTN_M002@0x15d). RTN_M011..M013, M021..M026, M034, M037, M044..M046 and M048 pick an action and a target
  through CHECKACT and ATSEEK and leave 4 (RTN_M011@0x302). RTN_M014, M031..M033, M035, M036, M038, M041 and M049
  can move first (MVSEEK, SETROUTE) and leave 6 or 4 (RTN_M014@0x412, @0x41a). RTN_M051..M062 only move (ATRTN,
  MVSEEK, SETROUTE) and set the bit for 2 (RTN_M051@0x326).
- **A worked rule.** RTN_M011 picks an action for a hurt unit, by this reading a heal. It walks SETACTLIST's list `G[0x3777e9 + i]`, count `G[0x377801]`, through
  the action in play `G[0x1f1aba]`. It keeps an action whose SKINIT `G[0x1f68dc + action]` is 2, whose
  `G[0x21ca3c + action]` is above 0 and whose `G[0x20821c + action]` is 0, and that CHECKACT passes. The target is a
  unit whose HP percent, `100 × G[0x9925a + u] / G[0x9928c + u]`, is at most the second argument
  (RTN_M011@0x6c..0x216). The rule writes the action to `G[0x98a58 + unit]` and counts the step
  (RTN_M011@0x2d9..0x2fb).
- **The data.** 77 steps are rule 1 at 100%, which always holds. Rules 11..13 use HP 50% (30 and 99 a few times, 70 in
  routine 80). Rules 22, 24 and 34 name actions such as 1416, 1431 and 3637. Rule 51 carries the cell and the only use
  limits.

A unit's routine comes from its stage placement. FIELD sets `G[0x99548 + unit]` from USINIT's `G[0x360518 +
placement]`, or from the character's CNINIT `G[0x1b7715 + character]` when that is 0 (FIELD@0x3696..0x36c8). Every
value either array holds is a defined routine. SKACT copies a unit's routine into a unit it creates (SKACT@0x5f7).

### BTANINIT2 (battle animations)

Leader `G[0x2ef023]`, capacity 2000. The first two arrays have nine slots an animation, the leader two. There are
343 animations, ids 1..1523: 338 in the base layer, 585 in `$1$` and 587, 588, 860 and 861 in `$2$`, the BugBug
issues' attacks. Every array's base is 131 modulo 2000, and the
leader leaves no write before a record. (`G[0x2e4c13]` as leader would leave four.)

An action's animation is SKINIT's `G[0x22185c + action]`. FIELD puts it in `G[0x2e4c10]` for the action in play
`G[0x1f1aba]` (FIELD@0x1258d..0x12594). SKINIT holds 650 such cells, and each is a BTANINIT2 id. FIELD then sets the
direction `G[0x2e4c11]` = (the attacker's facing `G[0x989f4 + unit]` − the view rotation `G[0x95047]` + 6) mod 6
(FIELD@0x12599..0x125ae). It sets `G[0x2e4c12]` to 1 when the target is more above or below the attacker than beside
it (FIELD@0x125b5..0x125e3); the beam of slot 2 reads it (FIELD@0x128fa, @0x14346). The whole animation is skipped
while the option bit `G[0x4f55] & 2` is set (FIELD@0x12653..0x12661).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x2e4c13]` | 9 | 0..8 | 343 | 11..917, 179 distinct | The BTANINIT effect each of the nine slots plays, 0 for none. FIELD walks the slots `G[0x2e4c0f]` and loads each effect into `G[0x2e4c0e]` (FIELD@0x12668..0x12697). |
| `G[0x2e9263]` | 9 | 1..8 | 325 | 80..1600, 26 distinct | When each slot's effect starts, in ms; slot 0 starts at once. It is the delay of the slot's animation (FIELD@0x128b5), and with the effect's length it gives the slot's end (FIELD@0x12702..0x12729). |
| `G[0x2ed8b3]` | 2 | none | 0 | | Never written. For slots 0 and 1, a nonzero cell would draw the effect at the map cell's depth, element `0x226 + G[0x3762b1 + 22y + x] + slot`, not at `0x2e630 + slot` (FIELD@0x12786..0x127ca). |
| `G[0x2ee853]` | 1 |  | 322 | 650..1900, 19 distinct | The animation's length in ms. The animation lasts until all its slots have ended, and at least the length + 500; the length counts as 0 while `G[0x4f55]` bit 1 is set (FIELD@0x13536..0x13557). |
| `G[0x2ef023]` | 2 | 0..1 | 343 | 100..1250, 9 distinct | When the attacker's sprite switches to its first and second attack frames, in ms: texture 0x15e, a third of its width a column, the row by direction (FIELD@0x141b4..0x142d3). The table's leader. |

### BTANINIT (battle effects)

BTANINIT holds one effect at a time.
- **Selectors.** FIELD sets the effect `G[0x2e4c0e]` and the slot `G[0x2e4c0f]`, 0..8, then walks the chain
  `G[0x37bf84]` (FIELD@0x12685..0x126ee). 56 effects also branch on the direction `G[0x2e4c11]`, one block for
  each of the six. 12 branch on `G[0x2e4c12]` instead, one block for 0 and one for 1 (effect 103 at
  BTANINIT@0x73d8, @0x747f). FIELD first clears the fifteen slot arrays (FIELD@0x125f4..0x1263a).
- **Records.** There are 188 effects, read from the listings: 183 in the base layer, 367 in `$1$` and 376..379 in `$2$`.
  118 have one block, 12 have two and 58 have six, 490 blocks in all; `$2$`'s 376 and 378 branch on the direction. Their
  ids run from 11 to 127, 301 to 379, 501 to 521 and 901 to 917, with gaps. The ids 37..39, 72..76 and 324 are on no
  animation. Effect 11 is AM011A.AGF, 160 × 160 in a 4 × 4 sheet, 16 frames in 528 ms, with BTSE011.WAV
  (BTANINIT@0x0..0x8d).
- **Where a slot is drawn.** Slots 0 and 1 are drawn at the attacker (FIELD@0x127dc). Slot 2 is a beam: a textured
  polygon from the attacker to the target, its frames copied into texture 0x8e over the slot's length
  (FIELD@0x128ec..0x12bd3, @0x142eb..0x14380). Slots 3 and 4 are drawn at the target (FIELD@0x12c08). Slot 5 is drawn
  on each cell of the area map `G[0x3773bb + 22y + x]`, 50 ms later for each step of the cell's value
  (FIELD@0x12d18..0x12f84). Slots 6..8 are drawn at the target while bit 1 of the local `c259` is set, otherwise at
  each unit the action reaches; slot 8 only at units whose `c41c & 0xffff` is at least 2 (FIELD@0x12f87..0x132dd).

The arrays are 9 apart, one cell a slot, from `G[0x2effc3]`. The ids column counts blocks:

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x2effc3]` | 1 |  | 490 | 278 distinct | The picture, an AMnnnA/B/C.AGF sheet; FIELD loads it as texture `0x84 + slot`, and 0 leaves the slot empty (FIELD@0x1274e..0x12771). |
| `G[0x2effcc]` | 1 |  | 490 | 2×490 | 2 on every effect. No script reads it. |
| `G[0x2effd5]` | 1 |  | 0 | | Never written. |
| `G[0x2effde]` | 1 |  | 490 | 20..680, 74 distinct | The frame's width, drawn centred on the point (FIELD@0x12868..0x12899). |
| `G[0x2effe7]` | 1 |  | 490 | 32..400, 70 distinct | The frame's height, drawn up from the point (FIELD@0x12868..0x12899). |
| `G[0x2efff0]` | 1 |  | 490 | 1..10 | The sheet's columns (FIELD@0x128d5). |
| `G[0x2efff9]` | 1 |  | 490 | 1..11 | The sheet's rows. No script reads it. |
| `G[0x2f0002]` | 1 |  | 490 | 5..48, 29 distinct | The frame count (FIELD@0x128ce). |
| `G[0x2f000b]` | 1 |  | 490 | 165..1650, 68 distinct | The effect's length in ms (FIELD@0x128c7, @0x126f4). |
| `G[0x2f0014]` | 1 |  | 490 | −520..520 | An x offset (FIELD@0x1283f..0x1284d). |
| `G[0x2f001d]` | 1 |  | 490 | −100..765 | A y offset (FIELD@0x1283f..0x1284d). |
| `G[0x2f0026]` | 1 |  | 26 | 50×7, 100×13, 200×6 | A change of scale: the slot is drawn at 100 + the value percent on both axes (FIELD@0x127e5..0x1282b). |
| `G[0x2f002f]` | 1 |  | 168 | 1×168 | 1 mirrors the slot, its x scale negated (FIELD@0x1280b..0x12819). The blocks that set it are those of directions 3..5. |
| `G[0x2f0038]` | 1 |  | 466 | 65 distinct | A sound effect, BTSEnnn.WAV (FIELD@0x13318). |
| `G[0x2f0041]` | 1 |  | 107 | 50..700, 12 distinct | The sound's delay in ms after the slot starts (FIELD@0x13324..0x1333d). |

### AIINIT (the stage briefing: conditions and advice)

AIINIT holds one stage's briefing at a time. It is not a routine table, despite the name.
- **Selectors.** The stage `current_stage` `G[0x5efc]` picks the block. Whether the stage is cleared,
  `stage_cleared` `G[0x9655a + stage]` (RESULT sets it, "STINIT" above), picks one of its two sets of condition lines:
  the first while it is 0, the second, for a replay, otherwise (AIINIT@0x0..0x5d). The advisor
  `G[0x5efd]`, 1, 2 or 3, picks the advice (AIINIT@0x62..).
- **Walkers.** BRIEF, the briefing screen, walks the chain `G[0x37bf64]` (BRIEF@0x4ce..0x4e3). FIELD walks it when a
  battle starts (FIELD@0x1aa..0x1bf). BRIEF picks the first advisor of the list `G[0x377784 + i]`, whose count
  `G[0x3777e8]` INIT2 sets to 3 (INIT2@0x263, @0x268), unless one is already set (BRIEF@0xc9..0x11c). Its button 2
  moves to the next advisor and walks the chain again (BRIEF@0x43d..0x46e). The advisor is a character id: BRIEF
  reads CNINIT `G[0x18a854 + advisor]` (BRIEF@0xb0b).
- **Records.** There are 123 stages: 108 in the base layer, ids 11..313, 13 in `$1$`, ids 34, 36, 143, 146,
  401..405, 411, 413, 421 and 425, and 2 in `$2$`, 511 and 512. 100 base stages have advice from all three advisors;
  75, 147, 217, 218 and 303..306 have none. Every stage of `$1$` and `$2$` has all three. `$2$`'s are won when
  ＢｕｇＢｕｇ創刊号が目的地へ到達 (511) and by ＢｕｇＢｕｇ２５０号の撃破 (512).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x1ddbd]` | 6 (one stage) | 0..5 | 123 | text | The condition lines, two blocks of three: BRIEF draws `GS[0x1ddbd + 3 × block + line]` (BRIEF@0x7b8..0x84d). By their text, block 0 is how the stage is won, with its notes, and block 1 how it is lost: 全てのユニットの撃破, エルバラードの撤退, ５０ターン経過. The second set reads ５０ターン経過 and なし. |
| `G[0x37252e]` | 1 | | 115 | CN000kXXX.AGF pictures | The advisor's picture; BRIEF loads it as texture 0x33 (BRIEF@0xa4f) and draws it (BRIEF@0xa79). |
| `GS[0x1ddb9]` | 4 (one stage) | 0..3 | 115 | text | The advisor's advice, four lines, drawn 0x21 apart from y 0x13 (BRIEF@0xb97). |

When FIELD walks the chain at a battle's start, it copies the six condition lines into `GS[0x34d + i]`
(FIELD@0x1e2..0x1f0). AIM and RESULT read them from there (AIM@0x39b, RESULT@0x695). SC2050 writes them directly
(SC2050@0x88e2..0x88fb).

### The battle units

The battle keeps 50 units, indexed by the unit slot; the per-unit arrays are 50 apart. The unit taking its turn is
`G[0x988c6]` (MVRTN@0xc3). The unit an action is aimed at is `G[0x988c7]` (SKACT@0x11e). The unit SETUN is building
is `G[0x37a435]` (SETUN@0x1). The side whose turn it is, `G[0x9a1fa]`, is 1 for the player: FIELD takes the player's
input on 1 and runs MVRTN otherwise (FIELD@0x4848..0x48b2).

FIELD builds a unit from its stage placement, reading USINIT's arrays by the placement (FIELD@0x363e..0x36d9). SETUN
then fills the unit from its character `G[0x98aee + unit]`, copying CNINIT's arrays by the character id
`G[0x1915b4]` (SETUN@0x1..0x154). SALLYUN puts the
unit on the field and RETREATUN takes it off. The per-unit arrays this section reads are:

| array | cells per unit | holds |
|---|---|---|
| `G[0x988c8]` | 1 | The flags. Bit 1 (2) marks a unit on the field: SALLYUN sets it (SALLYUN@0x0..0x7), RETREATUN tests it and clears all the flags (RETREATUN@0x0..0xe, @0x156). SKACT gives a unit it creates 0x10003 (SKACT@0x593..0x59a). |
| `G[0x988fa]` | 1 | The side, 0..4; side 1 is the player's (FIELD@0x4848). Each side has its own count `G[0x9a1fb + side]` (SALLYUN@0x18..0x26, RETREATUN@0x21..0x2f). |
| `G[0x98990]`, `G[0x989c2]` | 1 | The cell, x and y, on the 22-wide map grids (SKACT@0x2a7..0x2bf). |
| `G[0x989f4]` | 1 | The facing, 0..5; SKACT turns a unit round with (facing + 3) mod 6 (SKACT@0xfa..0x10f). |
| `G[0x98a58]` | 1 | The action the unit will use, a SKINIT id; a rule writes it (RTN_M011@0x2d9..0x2e0). |
| `G[0x98aee]` | 1 | The character, a CNINIT id (SETUN@0x1..0x8). FIELD reads the character's CNINIT `G[0x19a255]` by it (FIELD@0x133d5). |
| `G[0x98b52]` | 6 | Six values copied from the character's CNINIT `G[0x19c195 + 6 × char]` (SETUN@0xd..0x2d). Each of the unit's actions of SKINIT kind `G[0x1f68dc]` 0 adds its SKINIT `G[0x20c09c + 6 × action]` (SETUN@0x803..0x8ae), and GRINIT's gains (SETUN@0x638..0x659): the terrain aptitudes, 0 空 to 5 荒地. |
| `G[0x98c7e]` | 10 | Ten values from CNINIT `G[0x1a1f55 + 10 × char]` (SETUN@0x34..0x54); the same actions add SKINIT `G[0x211e5c + 10 × action]` (SETUN@0x828..0x86d). Column 8 adds into the side's cap `G[0x9a205 + side]`, at most 40 (SALLYUN@0x2d..0x69). The stats, by CNINIT's columns ("CNINIT" above). |
| `G[0x98e72]` | 10 | The unit's actions, SKINIT ids: the character's nonzero CNINIT `G[0x1aea75 + 9 × char + i]`, then the placement's extra action, USINIT's `G[0x3604e6 + placement]`, in column 9 (SETUN@0x5b..0xd4; FIELD@0x36cd..0x36d4). |
| `G[0x9925a]`, `G[0x9928c]` | 1 | HP and maximum HP (RTN_M011@0x1c9..0x216; SKACT@0x561..0x56f halves HP). |
| `G[0x99548]` | 1 | The routine, an RTINIT id (FIELD@0x3696..0x36c8; MVRTN@0xc3). |
| `G[0x9957a]` | 50 | How many times the unit has taken each step of its routine. A rule adds 1 (RTN_M001@0x0..0x16); RETREATUN clears the unit's 50 (RETREATUN@0x192..0x1a2). |

A side's pool `G[0x9a200 + side]` is kept at most its cap `G[0x9a205 + side]` (RETREATUN@0x248..0x2a6). Rules test
it (RTN_M011@0x27..0x35). `G[0x978ea + char]` counts a character's units on the field (SALLYUN@0x6e..0x8a,
RETREATUN@0x36..0x52). `G[0x959c2 + 22y + x]` is the unit standing on a cell (FIELD@0x2123..0x212e, @0x344f).

### What is saved

Neither table of animations nor the effect slots lies below the prefix, and neither does RTINIT. Their cells are
rebuilt at boot or at each use. The battle itself is saved: every unit array, the map grids and the side counts
above lie below `0xb3e48`, so a save made during a battle keeps it whole.

FIELD also keeps a copy of the battle before a unit acts (FIELD@0x13d3, @0x25e3, @0x2704 call label_d2e8). It skips
the copy when the play style `G[0xb23bb]` is 1, マニア; INFOFT names 0 スタンダード (INFOFT@0xa5a). FIELD@0xd1d1 puts
the copy back (label_d5e1, FIELD@0xd5e1..0xd8c3). That the copy undoes the last action is an inference. The copy
lies below the prefix too, so a save keeps it:

| cells | holds | written by | read by |
|---|---|---|---|
| `G[0x988c8]`..`G[0x9a1c8]`, 50 a unit | The battle units ("The battle units") | FIELD@0x363e..0x36d9 and SETUN; SALLYUN; RETREATUN; the rules | MVRTN and the rules; FIELD |
| `G[0x9957a + 50 × unit + step]` | The routine step counts, so a use limit holds across a save | the rules (RTN_M001@0x16) | MVRTN@0x265 |
| `GS[0x34d + i]`, i < 6 | The stage's condition lines, from AIINIT | FIELD@0x1e2..0x1f0; SC2050@0x88e2..0x88fb | AIM@0x39b; RESULT@0x695 |
| `G[0x5efc]`, `G[0x5efd]` | The stage (`current_stage`, "STINIT" above) and the advisor, AIINIT's selectors | the stage: SELSTAGE@0x571; the advisor: BRIEF@0xc9..0x11c, @0x43d..0x46e | AIINIT; BRIEF |
| `G[0x9a1fb]`, `G[0x9a200]`, `G[0x9a205]`, 5 each | A side's unit count, its pool and its cap | SALLYUN; RETREATUN | the rules (RTN_M011@0x2e) |
| `G[0x9a214]`, 10000 cells | The copy of the story flags `G[0xee6]` | FIELD@0xd36e | FIELD's restore |
| `G[0x9c924]`..`G[0x9c926]` | The copy of `G[0x96943]`, `G[0x96944]` and `G[0x95048]` | FIELD@0xd2f7..0xd301 | FIELD@0xd5e1 |
| `G[0x9c927]`..`G[0x9d29b + 484]`, `G[0xb2173]`, `G[0xb288d]`, `G[0xb30a3]` | The copies of the 22 × 22 map grids | FIELD@0xd375..0xd3ec | FIELD's restore |
| `G[0x9d47f]`..`G[0xb3e45]`, spread | The copies of the unit arrays, the side counts, two of the stage's arrays and the characters' cells | FIELD@0xd3f3..0xd5cd | FIELD's restore (FIELD@0xd818 restores the routines from `G[0xb3b53]`) |
| `GS[0x353 + i]`, i < 6 | The copy of the condition lines | FIELD@0xd323..0xd331 | FIELD@0xd60d |

Not saved: the chains, the routine cells `G[0x239c1b]`..`G[0x239c1d]`, the animation and effect cells from
`G[0x2e4c0e]`, AIINIT's lines `GS[0x1ddb9]`..`GS[0x1ddc2]` and its picture `G[0x37252e]`.

## The on-demand tables

Nine `*INIT` tables are not run at boot; this part reads seven of them, and AIINIT and BTANINIT are read under "Battle".
INIT2 puts each in slot 0 of a hook chain, `$1$AUTORUN` its fragment in slot 1 and `$2$AUTORUN` its fragment in slot 2.
A screen that needs the data clears the arrays, sets a selector and runs the chain's 32 slots. None of them is in the
boot image, so what follows is read from the listings and from the screens that walk the chains. The values were taken
by running each branch of each script and fragment in a small evaluator over the listings (a script the project does not
keep), with the selector set to the branch's value.

### The demand chains

The chains, their slots and their walkers are in "Hook chains" above. The walkers index a chain with `chain_slot`
`G[0xb3e6c]` and run every nonzero slot (CSINIT's and CAINIT's walkers stop early, below). MPINIT and USINIT share one
walk: each walker runs slot k of the map chain, then slot k of the deployment chain, for k = 0 to 31
(`FIELD@0x158d2`..`0x15922`, `BRIEF@0xd42`..`0xd92`, `INIT2@0x425`..`0x46a`).

### CSINIT (a scene's character pictures, by costume)

No leader and no record table: CSINIT is a function that swaps one picture id for another. Its input and output is
`scene_picture_id` `G[0xb3e59]`; the layer is `scene_picture_layer` `G[0xb3e70]`.

- **The walk.** A scene sets the layer and the picture. Only for layers 2 to 10 does it run the chain, slot by slot,
  while the picture is still the one it set (`SC0000@0x166c`..`0x16d8`). So the first slot that changes the picture
  wins. Then `label_22909` sets the picture as the layer's texture `G[0x461a + 3 × layer]` (`SC0000@0x22943`,
  `@0x229d2`) on the layer's object `G[0xb3e76 + layer]`, which INIT2 creates (`INIT2@0x16e`..`0x1a5`).
- **The base.** CSINIT writes no global. It is 1,278 `mov (local-int 0x0) <picture>` and an exit
  (`CSINIT@0x0`..`0x18f6`): a list of the pictures the table covers, 607 CS, 480 CSS and 191 CSB pictures of 41
  characters. It changes nothing.
- **`$1$CSINIT`.** 457 tests, each "the picture is P and `character_form_skills` `G[0xa6ecc + character]` is item I", then `G[0xb3e59]` = the
  append's picture (`CS0001AAD.AGF` becomes `$1$CS0001NAD.AGF`). Every P is in the base list, in the same order. The
  characters and items are 1 and 2450 (8 pictures), 2 and 2451 (114), 3 and 2452 (47), 11 and 2453 (59), 17 and 2458
  (58), 18 and 2459 (42), 20 and 2460 (50), 22 and 2461 (47), 26 and 2464 (32). The items are SKINIT's 裸鎧 forms,
  named 裸鎧 and the character (裸鎧エルバラード).
- **`character_form_skills` `G[0xa6ecc + character]`** is the character's costume, a SKINIT id. SETTOWNTEX reads it (`SETTOWNTEX@0x19f`),
  GAMESTART loads it from the shared profile (`GAMESTART@0x593`), and EQUIP, ENROLL and DEFEATCH (`DEFEATCH@0x8d`)
  write it. It is saved (below the prefix), so a load shows the same pictures.
- **`$2$CSINIT`** is an `exit`: the second append changes no scene picture.

### CAINIT (the speaker's face beside the text, by costume)

No leader and no record table, as CSINIT. The input and output is `scene_picture_id` `G[0xb3e59]` again.

- **The walk.** A scene sets the speaker `adv_speaker_id` `G[0x45fd]`, `adv_speaker_name_form` `G[0x4600]` and the
  face picture, and runs the chain while the picture is unchanged (`SC0000@0x45e8`..`0x463d`). `label_22c53` puts the
  result in `adv_face_shown` `G[0x4601]`, drawn as texture 0xd (`SC0000@0x22c8f`). A face of -1 is none (`SC0000@0x4286`).
- **The base.** CAINIT lists 150 CA pictures of 18 characters in a local and writes no global
  (`CAINIT@0x0`..`0x2ee`).
- **`$1$CAINIT`.** 97 tests of the same form (`CA0001AAA.AGF` becomes `$1$CA0001NAA.AGF`), for characters 1 (46
  faces), 2 (20), 3 (13), 11 (5), 17 (6) and 18 (7), each with its 裸鎧 item as above.
- **`$2$CAINIT`** is an `exit`: the second append changes no face.

### ERINIT (a board's grid of cells)

No leader. The selector is a pair: `board_grid_character` `G[0x239b14]` and `board_grid_number` `G[0x239b15]`. The
callers take it from CCINIT, `G[0x23607c + 30 × character + board]` and `G[0x236c34 + 30 × character + board]`, for
each board with a BOINIT picture (`SETUN@0x246`, `@0x256`; `UNITECH@0x89`; `ENROLL@0x1316`). A record is a cell of the
board's 5 × 5 grid, 5 × row + column: capacity 25. ERINIT clears nothing; the walkers clear both arrays first
(`SETUN@0x266`..`0x279`, `UNITECH@0xa9`..`0xbc`, `ENROLL@0x1336`..`0x1349`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `board_grid_cell_kinds` `G[0x239b16]` | 1 | 0 | cells 0 to 24 | 0 to 4 | The cell's kind: 0 no cell; 1 attack, 2 magic, 3 hit, 4 evasion, the stat an open cell raises (SETUN adds it to stat 6, 7, 4 or 5, `SETUN@0x354`..`0x42e`) and the kind of point opening it costs (`ENROLL@0xa20`..`0xa53`). 1 on 2,822 cells, 2 on 1,919, 3 on 568, 4 on 686. |
| `board_grid_cell_locks` `G[0x239b2f]` | 1 | 0 | cells 0 to 24 | 0 to 3 | The cell's lock: 0 none; 1 to 3 one of the board's three locks, whose state is `G[0xa31a5 + 5 × board + lock - 1]` (`ENROLL@0x9b7`..`0xa1f`). 1 on 192 cells, 2 on 168, 3 on 120. |

Both are written with `copy-inline-int-array`, 25 values each, in each branch (`ERINIT@0x0`..`0x4e` is the first). The
base has 286 boards: characters 1 to 3, 11 to 30, 32, 39 and 40, boards 1 to 11 of each. `$1$ERINIT` adds 38: board 12
of the same 26 characters, and character 61's boards 1 to 12; `$2$ERINIT` is empty. No board is in both. A board has 10
to 25 cells. No board has a negative lock, the value UNITECH opens by itself.

What ENROLL, UNITECH and SETUN do with the grid (opening cells, the twelve line masks, levels, HP and the board
bonuses) is in the CCINIT and BOINIT sections, beside the boards' own data.

### GRINIT (the growth of characters that level with their owner)

No leader. The selector is `growth_character` `G[0x1f10f5]`, the character, which SETUN sets from `current_character`
`G[0x1915b4]` (`SETUN@0x59e`). A record is a level, 0 to 99: capacity 100. SETUN clears the three arrays (`SETUN@0x5a3`..`0x5c2`)
and runs the chain (`SETUN@0x5c7`..`0x5ff`); `$1$GRINIT` and `$2$GRINIT` are empty.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `growth_terrain_aptitude_gains` `G[0x1f10f6]` | 6 | 0 to 5, rarely | levels 4 to 50 | 1 to 5 | What the level adds to `battle_unit_terrain_aptitudes` `G[0x98b52 + 6 × slot]` (`SETUN@0x61b`..`0x660`). |
| `growth_stat_gains` `G[0x1f134e]` | 10 | 3 and 6 every level, others rarely | levels 4 to 50 | 1 to 5 | What the level adds to `battle_unit_stats` `G[0x98c7e + 10 × slot]` (`SETUN@0x663`..`0x6a8`). |
| `growth_medals` `G[0x1f1736]` | 9 | 0 up | some levels | SKINIT ids | Skills the level teaches (51 小さな鈎爪, 542 木の実投げ, 2092 応援), copied to `character_equipped_skills` `G[0xa57c0 + 9 × character + k]` and given with ADDMEDAL at count 0 (`SETUN@0x6ab`..`0x70d`). |

How SETUN uses it: only for a linked character (`character_link_kinds` nonzero) in the party (bit 1 of
`character_flags`), it first resets the skill slots from CNINIT's `G[0x1aea75 + 9 × character]`
(`SETUN@0x538`..`0x57b`). Then from the character's base level, `character_base_levels`, while the level is below
its owner's, `character_levels` of `character_linked_characters` (`SETUN@0x582`..`0x590`), it adds each level's rows
(`SETUN@0x61b`..`0x70d`).

GRINIT has eight branches: characters 5, 6 and 7 (ニック; base levels 3, 20 and 20; owner 1), 81 (ノエリア（竜化）;
base 20, owner 22), 82 and 83 (黒筆の式神, 白居の式神; base 11, owner 17) and 84 and 85 (異膚の浸食者, 歪融の鬼女;
base 21, owner 23). Character 5 has rows from level 4, 6 and 7 from 21, 81 from 19, 82 and 83 from 12, and 84 and 85
from 22, all up to level 50.

ADDMEDAL adds to the count `G[0xa21e7 + id]` (at most 99, or 1 when `G[0x1fa75c + id]`), sets `G[0xa6f30 + id]` to 1,
stores `G[0xab580 + id]` in the shared profile, and `G[0x1fc69c + id]` names the skill's character.

### SHINIT (the shops' offers)

No leader. SHINIT picks the shop itself: it sets `shop_in_play` `G[0x2f7c1d]` to 1 and writes shop 1. Then, when
`G[0x2e2d]` is 1, it clears it all and writes shop 2 instead (`SHINIT@0x3cc`..`0x40f`). A record is an item, a SKINIT
id: capacity 4000. SHOP runs the chain once as it opens (`SHOP@0xfd`..`0x12d`). `$1$SHINIT` and `$2$SHINIT` are empty.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `shop_offer_flags` `G[0x2f7c24]` | 1 | 0 | shop 1: 59 items, 1501 to 2724; shop 2: 39, 1721 to 2512 | 1 | 1 when the shop offers the item. SHOP clears it when no stock is left (`SHOP@0xb7d`). |
| `shop_offer_prices` `G[0x2f8bc4]` | 1 | 0 | as above | 2 to 40 (shop 2: 2 to 24) | The value the player must present for one (`SHOP@0x8f1`). |
| `shop_offer_stock` `G[0x2f9b64]` | 100 | 0 to 50 written, 0 to 30 nonzero | as above | small counts | Column 0 the base stock; column k what world place k adds once `world_place_states` `G[0x5f01 + k]` & 4 (`SHOP@0xac3`..`0xb25`). |

Shop 1 offers バックラー, 集中 and 治癒の水・小 among others. The shop's own cells, cleared by `label_668`
(`SHINIT@0x668`..`0x6b0`) with the three arrays:

- `shop_background_picture` `G[0x2f7c1e]`: 0xa15, BG0008AA.AGF, for both shops; texture 0x4a (`SHOP@0x1386`).
- `shop_keeper_picture` `G[0x2f7c1f]`: 0x5a1 (CS0053AAA.AGF) and 0x4b54 (CS0027AAG.AGF); texture 0x49
  (`SHOP@0x1371`).
- `shop_keeper_character` `G[0x2f7c20]`: 53 and 27, the keeper (`SHOP@0x12c3`, `@0x181f`).
- `shop_keeper_voices` `G[0x2f7c21]`, three resource ids: GAI0090 to GAI0092.OGG and COR0345 to COR0347.OGG. Voice 0
  plays on opening (`SHOP@0x14e`), 1 on a trade (`SHOP@0x11fc`), 2 on leaving (`SHOP@0x2d65`).
- `shop_keeper_lines` `GS[0x1c995]`, two messages of three lines: SHOP draws `GS[0x1c995 + 3 × message + line]`
  (`SHOP@0x179b`, `@0x18ab`). Shop 2 leaves two of the six lines empty.

How SHOP trades (`label_a93`, `SHOP@0xa93`..`0xb8c`): stock is column 0 plus each reached place's column, less the
count already taken `G[0xa3a0e + item]` (`SHOP@0xb4b`), and 0 below that. The player presents items, whose values
`G[0x1ff57c + item]` (SKINIT) are summed (`SHOP@0x98a`, `@0xa24`). A trade needs a price, a sum at least the price,
and stock (`SHOP@0x78c`..`0x7b6`). It adds 1 to `G[0xa3a0e + item]`, gives the item with ADDMEDAL and takes the
presented items (`SHOP@0x11fc`..`0x1281`). SHOP lists only SKINIT kinds 1 to 3 (`SHOP@0xbc2`..`0xc82`).

`G[0x2e2d]`: only READYTOWN writes it, 1 when `G[0xa4a13]` is 1 and 0 otherwise (`READYTOWN@0x4`..`0x1a`).
`G[0xa4a13]` is the flag CLOSE sets on pairs of flags (`CLOSE@0xed`..), and INITGAME (`@0x0`) and
`SC0000@0x17ce5` clear it. What the flag means is not read.

### MPINIT (battle maps)

No leader. The selector is `field_map` `G[0x66fd]`, which FIELD and BRIEF copy from `stage_maps`
`G[0x365a0e + current_stage]` (`FIELD@0xba`..`0xc1`, `BRIEF@0x3d`..`0x44`). A record is a cell, 22 × row + column:
capacity 484. The walkers clear only the tile pictures and layer 0 (`FIELD@0x1584b`..`0x15857`,
`BRIEF@0xcbb`..`0xcc7`, `INIT2@0x396`..); MPINIT writes every cell of the map's rectangle in each layer.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `battle_map_width` `G[0x35b5e4]` | scalar | | | 5 to 20 | Columns (`MPINIT@0xe`). |
| `battle_map_height` `G[0x35b5e5]` | scalar | | | 5 to 20 | Rows (`MPINIT@0x13`). |
| `battle_map_lands` `G[0x35b5e6]` | 1 | 0 | rows and columns 1 to height and width | 0, 1 to 91 | The cell's land, a LAINIT id (1 断崖, 22 平地, 23 草地); 0 no cell. FIELD reads `land_always_revealed` and `land_effects` by it. |
| `battle_map_tile_textures` `G[0x35b7ca]` | 1 | 0 | as above | 0, 400 to 417 | The cell's tile, texture 0x190 + k of the tile pictures (SETMAPTEX; STATUS draws it, `STATUS@0x51a`). |
| `battle_map_heights` `G[0x35b9ae]` | 1 | 0 | as above | 0 to 9 | The cell's height. MVSEEK compares two cells' heights with the battler's climb `G[0x9941c + battler]` (`MVSEEK@0x41c`..`0x453`); CALCDAMAGE reads it (`CALCDAMAGE@0x5c1`..`0x602`). |
| `battle_map_object_kinds` `G[0x35bb92]` | 1 | 0 | as above | 0, 1 to 916 | The object on the cell, an OBINIT kind (2 スタート地点②, 11 神力石, 401 木); 0 none. SETOBJ places them (`SETOBJ@0x0`..`0x104`). 183 kinds used. |
| `battle_map_object_arguments` `G[0x35bd76]` | 1 | 0 | as above | 0 to 2724 | The object's number. For a start point (kinds 1 to 5) the number a deployment slot names (`FIELD@0x5d1`..`0x5e3`); for 神力石 0 to 5, copied to `G[0x95ba6]` (`FIELD@0x503`..`0x527`); for 財宝 and 木の宝箱 an id such as 903 or 1502, likely an item (no consumer read). 656 cells hold one with no object. |
| `battle_map_tile_pictures` `G[0x35bf5a]` | 1 | 0 | k = 0 to 17 | LA pictures (LA002_07.AGF) | The map's tile pictures; SETMAPTEX loads picture k as texture 0x190 + k (`SETMAPTEX@0x19d`..`0x1d8`). One to 18 a map. |

The base has 105 maps, 11 to 313 (11 to 15, 21 to 24, and so on: the stage numbers). `$1$MPINIT` adds 13: 34, 36, 143,
146, 401 to 405, 411, 413, 421 and 425; `$2$MPINIT` adds 2, the BugBug stages' 511 and 512, both 19 × 19 (on 511 the
office's partitions, plants and lift, on 512 its carpets). Maps run from 5 × 5 to 20 × 20. Every layer fills rows 1 to
height and columns 1 to width exactly; row 0 and column 0 stay unused. No tile texture passes the map's picture list.

- **Into the save.** A new battle (`G[0x66fe]` == 0) copies the size to `G[0x95045]` and `G[0x95046]` and the layers
  to `G[0x9504e]`, `G[0x95232]`, `G[0x95416]`, `G[0x955fa]` and `G[0x957de]` (`FIELD@0x209`..`0x304`). BRIEF copies
  the size and layers 0 to 2 (`BRIEF@0x7c`..`0xa9`). The battle reads those copies (MVSEEK and STATUS above), not
  MPINIT's arrays. RESETLAND restores layers 0 to 2 from MPINIT's arrays and sets bit 0 of `G[0xb24c5]`
  (`RESETLAND@0x3b`..`0xe4`). FIELD also sets the bits `G[0x6701 + 100 × map + row]` for the cells whose land is
  always revealed (`FIELD@0x24b`..`0x2e7`).
- **When it runs.** FIELD walks the two chains when `G[0x46d7]` is 0 (`FIELD@0x1f8`..`0x206`). INIT2 walks them, then
  runs SETMAPTEX and SETHEX, when `G[0x46d7]` and `G[0x66fc]` are set (`INIT2@0x2d5`..`0x2f1`); FIELD sets `G[0x66fc]`
  (`FIELD@0x32`).
- The walkers do not clear layers 1 to 4. Cells outside a smaller map keep an earlier map's values; whether any
  reader looks past the rectangle is not read.

### USINIT (a battle's deployment)

No leader. The selector is a pair: `field_map` `G[0x66fd]` and `deployment_set` `G[0xb24c3]`, which FIELD and BRIEF
copy from STINIT's `stage_deployment_sets[current_stage]` (`FIELD@0xc6`..`0xcd`, `BRIEF@0x49`..`0x50`). A record is a slot, 1
to 49, which becomes the battle unit's slot (`battle_unit_being_built`, `FIELD@0x337c`): capacity 50. The walkers
clear every array (`FIELD@0x1585c`..`0x158cd`, `BRIEF@0xccc`..`0xd3d`, `INIT2@0x3a7`..`0x418`). Each branch tests
the two selectors with no jump, one after another, from `USINIT@0x1c`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `deployment_start_kinds` `G[0x3603ba]` | 1 | 0 | slots 1 to 48 | 1 to 5 | The start point the slot stands on, an OBINIT kind (スタート地点① to ⑤), matched with the map cell's object (`FIELD@0x5c3`..`0x5ca`). |
| `deployment_start_numbers` `G[0x3603ec]` | 1 | 0 | as above | 1 to 27 | The start point's number, matched with the cell's object argument (`FIELD@0x5d1`..`0x5e3`). |
| `deployment_cover_objects` `G[0x36041e]` | 1 | 0 | 188 slots | 48 kinds: 443 茂み, 591 岩, 805 石像; `$2$USINIT`'s ガラスの壁 901 to 903 and ２５０号 917 | An object put on the unit's cell in the saved object layer `G[0x955fa]`; the unit is not sallied yet (`FIELD@0x340c`..`0x3431`). 0 none. |
| `deployment_sides` `G[0x360450]` | 1 | 0 | | 1 to 4 | The side, into `battle_unit_sides` (`FIELD@0x3381`, `@0x364a`). 1 the player's (slots 1 to 5), 2 the enemy (11 to 48), 3 (21 to 41), 4 (41, 42). Map 52's 10 slots and map 181's 12 on start kind 5 leave it 0. |
| `deployment_facings` `G[0x360482]` | 1 | 0 | | 0 to 5 | Into `battle_unit_facings` (`FIELD@0x33f6`..`0x3404`). |
| `deployment_characters` `G[0x3604b4]` | 1 | 0 | | 310 characters | The unit, a CNINIT id, into `current_character` `G[0x1915b4]` for SETUN (`FIELD@0x3325`..`0x332c`); 0 leaves the slot empty (`FIELD@0x3163`..`0x3178`). 1, 2 and 3 (エルバラード, ラヴィリエ, ミストリア) are in nearly every battle. |
| `deployment_extra_skills` `G[0x3604e6]` | 1 | 0 | 250 slots | 8 skills | A skill SETUN puts in the unit's tenth action cell, `battle_unit_actions` `G[0x98e72 + 10 × slot + 9]` (`FIELD@0x36cd`..`0x36d4`, `SETUN@0xc9`..`0xd4`): 1655 無双 on 222 enemy slots (47 of them `$2$USINIT`'s), the 裸鎧 forms 2450 to 2452 in `$1$USINIT`. |
| `deployment_routines` `G[0x360518]` | 1 | 0 | 1,059 slots | 1 to 79 | The unit's routine, into `battle_unit_routines` (MVRTN reads it, `MVRTN@0xc3`); 0 takes the character's own, `character_routines` `G[0x1b7715 + character]` (`FIELD@0x3696`..`0x36c8`). 57 values. |
| `deployment_spared_sides` `G[0x36054a]` | 1 | 0 | 20 slots | 2, 8, 16 | Bits by side: in ATRTN's mode (`G[0x37685d]` == 2, `ATRTN@0xe3`) ATSEEK skips a target whose side's bit is set (`ATSEEK@0xc9c`..`0xce3`). |
| `deployment_leader_flags` `G[0x36057c]` | 1 | 0 | 183 slots | 1 | The side's leader, into `G[0x9892c + slot]` (`FIELD@0x3656`..`0x3664`). An ally leader among slots 1 to 10 off the map loses the battle (`FIELD@0x288c`..`0x28fb`, "味方リーダー撤退"); FIELD marks leaders on the map (`FIELD@0x11c5b`). |
| `deployment_absent_modes` `G[0x3605ae]` | 1 | 0 | 583 slots | 1, 2 | Bits by `stage_cleared` `G[0x9655a + stage]`. While that bit is set, slot 1 becomes character 1 with no extra skill and no leader flag, and any other slot is not placed (`FIELD@0x3331`..`0x337b`, `@0x3238`..`0x3254`). 2 (not on a replay) on every player slot and 156 others; 1 (only on a replay) on 50 enemy slots. |
| `deployment_pass_kinds` `G[0x3605e0]` | 1 | 0 | 71 slots | 1, 2 | Into `G[0x9895e + slot]` (`FIELD@0x3669`..`0x3677`), forced to 2 for a large unit, `character_large_unit_flags` `G[0x19a255 + character]` (`FIELD@0x367c`..`0x3691`). Above 0 makes FIELD run SETPASS for the unit (`FIELD@0x35e5`..`0x363a`); 2 treats it as the player's there (`FIELD@0x75df`..`0x7602`, `SETPASS@0x3c`). |
| `deployment_required_flags` `G[0x360612]` | 2 | 0 | 4 slots | 3201, 3202 | Scene flags that must be on, `G[0xee6 + flag - 1]` == 1, for the slot to be placed (`FIELD@0x3179`..`0x31d0`). |
| `deployment_barring_flags` `G[0x360676]` | 2 | 0 | 97 slots | 92 flags (8210, 8502) | Flags that keep the slot off when on (`FIELD@0x31d3`..`0x322d`). |
| `deployment_arrivals` `G[0x3606da]` | 1 | 0 | 630 slots | 1, 2 | 0: on the map at the start. 1: left out at the start (`FIELD@0x5f1`..`0x5ff`) and arriving later, on its side's phase (`battle_side_in_turn`, `FIELD@0x412e`..`0x41ba`). 2: on the map at the start, and it retreats (RETREATUN) once its later checks pass (`FIELD@0xc9b8`..`0xca46`). |
| `deployment_arrival_turns` `G[0x36070c]` | 1 | 0 | 624 slots | 2 to 30 | The turn `G[0x96943]` from which the later checks pass (`FIELD@0x3255`..`0x326a`). |
| `deployment_late_required_flags` `G[0x36073e]` | 2 | 0 | 6 slots | 5053 to 5056, 8333 | Flags that must be on for the later checks (`FIELD@0x326b`..`0x32c2`). |
| `deployment_late_barring_flags` `G[0x3607a2]` | 2 | | none | | Flags that fail the later checks when on (`FIELD@0x32c5`..`0x331f`). No record writes one. |
| `deployment_names` `GS[0x1d99f]` | 1 | | slots 1 to 48 | 280 names (エルバラード, 罪深いゴブリン, コリドーラ) | The slot's unit's name. No script reads the array. |

The base has 108 records, `$1$USINIT` 13 and `$2$USINIT` 2, on 120 maps, the same 120 as MPINIT's. Map 217 has sets
1 and 2 and map 304 sets 1 to 3; every other map has set 1 only. No record is in two layers. A record fills 3 to 41
slots, never slot 0, at most slot 48. The second append's are map 511's 13 slots (the party, nine ＢｕｇＢｕｇその他
and ＢｕｇＢｕｇ創刊号 on side 3) and map 512's 41 (the party, ＢｕｇＢｕｇ２５０号 under its object, thirteen
ガラスの壁 under glass-wall objects and 24 ＢｕｇＢｕｇその他, 20 of them arriving one a turn from turn 2).

Placing (`FIELD@0x5a6`..`0x622`, for each cell with an object): the first slot 1 to 49 whose start kind and number
match the cell and whose arrival is not 1 passes `label_315e` (a character, the required and barring flags). Then
`label_3325` places it: side, position, facing, leader flag, routine and pass kind into the unit's cells, SALLYUN
unless a cover object is given, then SETUN. Later arrivals pass `label_315e` and `label_3233` (absent modes, arrival
turn, the late flags) before `label_ccfb` places them (`FIELD@0xccfb`..`0xcd18`).

### What is saved

- **Not saved.** Every array of the seven tables lies above the prefix: the chains (INIT2 and the appends' AUTORUNs
  write them at every boot and load), `scene_picture_id`, `chain_slot` and `scene_picture_layer`, ERINIT's, GRINIT's,
  SHINIT's, MPINIT's and USINIT's arrays, and `shop_keeper_lines` and `deployment_names` in the string bank. Each runs
  when its screen needs it, so a change reaches the next scene line, board, shop visit or battle.
- **Saved, fed from these tables.** A battle copies MPINIT's size and layers to `G[0x95045]`..`G[0x957de]` and some
  object arguments to `G[0x95ba6]`. It copies USINIT's slots into the battle units' cells (`battle_unit_flags`,
  `battle_unit_sides`, `battle_unit_facings`, `battle_unit_routines`, `battle_unit_actions`, `G[0x9892c]`,
  `G[0x9895e]`, `G[0x98b20]`), all below the prefix, so a save made in battle keeps them. SETUN's rows from GRINIT go
  into `battle_unit_terrain_aptitudes` and `battle_unit_stats`, GRINIT's skills into `character_equipped_skills` and the
  skill counts. SHOP's counts taken `G[0xa3a0e + item]` are saved, so a shop's stock stays spent.
- **The selectors.** `field_map` `G[0x66fd]` and `deployment_set` `G[0xb24c3]` are saved; `board_grid_character`,
  `board_grid_number`, `growth_character` and `shop_in_play` are not.

## What is not decoded

**Boot and options**
- The options `G[0x4f53]` (bits past 0), `G[0xb24c4]`, `G[0x4f56]`, `G[0x4f55]`, `G[0x4f57]`, `G[0xb3287]` (bits 0 and
  1) and `G[0xb3288]`: their readers are named, not what they switch. Nor is `voice_continues_past_page` tied to a 設定
  label.
- INIT's `G[0x4604]` … `G[0x460a]`, `G[0xa323d]`, `G[0x66ff]` and `G[0x6700]`; INITGAME's `G[0x1915b4]`.
- INIT2's constants `G[0x37a4e2]` … (an order of six kinds) and `G[0x37a437]` / `G[0x37a441]` (bounds). The sex names `GS[0x1ddc4]` … and
  `G[0xb3e49]` have no reader, and `G[0x37bd43]` (`$1$SO053`) is named only as a texture.
- The shared profile's `G[0xac520]`, `G[0xab580]`, `G[0xad4c0]`, `G[0xa7eec]` and `G[0xeca]` … `G[0xecc]`; bit 0 of
  `G[0x4f41]`.
- The install's version, and where the loose files come from.

**Scenes and extras**
- `G[0xed4]`: the scene pass sets it to 1 (`SYSTEM4@0x3f9`). La DEA's `scene_window_layout` is only a likeness, so it
  is not named.
- `G[0x3]`: the visit handover clears it (`TOWN@0x6cc`); its readers are not read.
- What the town's marks 1 to 3 mean beyond their pictures and the scenes' comments.
- SCJUMP's tested cells `G[0xa4a13]`, `G[0x96942]` and `G[0x96949]`. `scjump_decode.py` is written for Himegari's
  SCJUMP and was not run on this game; the rules are counted by their pattern.
- What the 1044 event-flag numbers mean one by one: only their writers are listed.
- What unlocks an extra (EXTRA tests nothing); EXINIT's `G[0xdcee5]` (10 for id 1) has no reader.
- TUINIT's `G[0x1892d7]` (the sheet's rows, by its values) has no reader; `G[0x188e27]`, a part's colour, is not
  written. MUINIT's titles have no reader that indexes them by a base.

**Characters and the books**
- `character_hex_points` (`G[0x1b86b5]`) reads as points left on the hex and gathered into the side's pool; the pool
  reading (`battle_side_pools`, its cap `battle_side_pool_caps`) rests on FIELD, SALLYUN and RETREATUN alone.
- The roles of CNINIT's picture columns `G[0x1be475][3]` and `G[0x1c1355][7]` are listed by reader only, not by what
  each picture is.
- Of the 40 battle voice columns `G[0x1c9ff5]`, only columns 4 (FIELD) and 7 + `G[0x96942]` (RESULT) are tied to a
  situation.
- `character_faiths` (`G[0x194495]`) is read by no script: the reading rests on its values agreeing with AFINIT's god
  names and the profiles' 信仰 lines.
- `character_battle_states` (`G[0xa4a14]`): bits 16 and 17, and the exact moments of bits 0 and 1. In
  `character_flags` (`G[0xa2183]`), bit 2 ("away") rests on LEAVECH setting it and GAMESTART setting it for
  carried-over characters.
- The saved arrays `G[0xa31a5][5]` (ENROLL, keyed by `G[0x239b48]`), `G[0xa3187]` (DEAL), `G[0xa323e]` and `G[0xa3626]`
  (keyed by `G[0x2f3553]`), `G[0xa3a0e]` (SHOP), `G[0xa49af]` (HELP), `G[0xaffb8]` and `G[0xb001c]` (keyed by unit)
  were not examined.
- `G[0x184195]`, between CFINIT and FTINIT, is written and read by nothing.

**Skills and boards**
- `skill_area_modes` (`G[0x2091bc]`): what the marks 1 and 2 plus a turning direction do (`BOMBSEEK@0x109`..`0x1ba`);
  area kinds 3 to 6 of `G[0x20821c]` are not read in detail either.
- `skill_form_silent_flags` (`G[0x1f881c]`): a unit in form 121 plays no voices; why only 121 is not read.
- What each of the CB, CF and CS form pictures (`G[0x22d3dc]`, `G[0x23413c]`, `G[0x2350dc]`) is on screen. CP is the
  map picture only by SETMAPTEX's name.
- `skill_subkinds`: the words for 1, 4, 6, 7 and 8 come from the records' names, not from a consumer.
- UNITECH's negative-lock cells: no shipped ERINIT block has one.
- Whether the battle unit cells below the prefix (`G[0x98e72]` …, "What is saved" under the skills) matter to a save
  made outside a battle.

**The world**
- OBINIT: what the 1-flags `G[0x35dcaa]` (105 kinds), `G[0x35e092]` (17), `G[0x35e47a]` (4), `G[0x35f41a]` (11) and
  `G[0x35f802]` (2) do, class 4 of `G[0x35e862]`, and the 129 FIELD sites beyond those named.
- LAINIT: what each class (`G[0x35c088]`, 1 to 6) and effect (`G[0x35c0ec]`, 1 to 4) does in MVSEEK, SETROUTE,
  CALCDAMAGE and CHECKACT; they are named from their STATUS icons only.
- STINIT: `G[0x36794e]` (bit 2 of FIELD's local 0xbe1), where the field draws
  `G[0x360bee]` (texture 0x52), the −2 victory test, and where the entry voice plays. `G[0x36d326]` is read
  (`FIELD@0x11b`) but never written. The overlay draw mode (`G[0x361f76]`) rests on the operand position of
  `gfx-draw-color` alone.
- QUINIT: what kind 7's targets 1 to 3 are (its counter is `character_kill_counts`); whether kind 2's target (FIELD's
  local 0xc02) is a CNINIT character id or a unit id of another table (values 602, 603, 1000).
- SIINIT's kind has no reader.
- Arrays inside the grids that no record writes: ZOINIT `G[0x2f0a5b]`, `G[0x2f25b3]` and `G[0x2f316b]` (no reader) and
  `G[0x2f19fb]` (forbidding flags, read); QUINIT `G[0x2f50ac]` (forbidding flags, read); STINIT `G[0x36f64e]` …
  `G[0x3709d5]` (no reader). ZOINIT's `G[0x2f028b]` (1 = a 2 × 2 zone) and `G[0x2f0673]` are not read in detail.
- Not checked: whether a screen besides ALLMAP writes bit 3 of `world_place_states`, and the bits of `G[0x5f01]` that
  `SELSTAGE@0xb45` tests (& 6 == 4).

**The battle**
- Only RTN_M011 is read in full. What each other RTN_M rule tests, and what its arguments mean beyond the cases in the
  doc, is not read; the first argument outside RTN_M011 and the arguments of rules 44 to 62 are open, but for RTN_M051's fourth and
  fifth (a cell's x and y) and RTN_M061's third and fourth ("RTINIT").
- FIELD's `label_88a7`, which runs on the result bit 8 (RTN_M002), is not read past its first lines.
- BTANINIT: `G[0x2effcc]` is 2 on every effect and nothing reads it; `G[0x2effd5]` is never written; `G[0x2efff9]`, the
  sheet's rows, is written but never read. BTANINIT2's `G[0x2ed8b3]` is read by FIELD but written by no animation.
- Where slots 6 to 8 go: bit 1 of FIELD's local `c259` and the codes in its local `c41c` decide it, and neither is read.
- The battle snapshot FIELD takes before a unit acts and restores at `FIELD@0xd1d1`: that it undoes the last action is
  an inference, and what triggers the restore is not read.
- The unit arrays `G[0x98abc]`, `G[0x993b8]`, `G[0x994b2]`, `G[0x99f70]`, `G[0x99fa2]`, `G[0x9a038]`, `G[0x9a196]` and
  `G[0x9a1c8]`, which SETUN fills from CNINIT.
- AIINIT writes one stage's lines into fixed cells, so it has no record key and no `[[table]]`; its outputs are
  globals.

**The on-demand tables**
- USINIT: what SETPASS does with `deployment_pass_kinds` 1 and 2; `deployment_spared_sides` rests on one ATSEEK path
  in ATRTN's mode, and the rest of ATSEEK is not read; `deployment_names` has no reader; side 0 (map 52's slots on
  start kind 5) is not explained.
- MPINIT: `battle_map_object_arguments` for objects other than start points and 神力石 (財宝 and 木の宝箱 hold numbers
  like 903 or 1502, likely item ids; event objects 1 to 3) has no consumer read, and 656 cells hold an argument with no
  object. The walkers do not clear layers 1 to 4; whether a reader looks outside the map's rectangle is not read.
- SHINIT: what `G[0x2e2d]`, played flag 8008, means; it switches to shop 2, and READYTOWN sets it from `G[0xa4a13]`.
- CSINIT and CAINIT: what layer 1 and the layers above 10 (no costume swap) mean.
