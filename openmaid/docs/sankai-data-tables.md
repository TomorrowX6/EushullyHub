# 珊海王の円環 data tables (`*INIT`)

Canonical home for how 珊海王の円環 (sankai, SYS4448, AGE 4.48I) stores its static game data: which `*INIT` scripts
exist, how they are layered, where each table lives in the global bank, and what is known of its fields. Names for
the fields that are understood live in [the sankai globals registry](../vm-map/globals-sankai.toml) (generated →
[its global reference](global-reference-sankai.md)). Its engine, AGE 4.48I, comes after 神のラプソディ's 4.46E, and its
boot has 神のラプソディ's shape (hook chains walked slot by slot), with three appends; the other games' tables are in
[神のラプソディ's](rhapsody-data-tables.md), [La DEA's](ladea-data-tables.md), [魔導巧殻's](koukaku-data-tables.md),
[Arterial's](arterial-data-tables.md), [Verita's](verita-data-tables.md), [戦女神ZERO's](bg0-data-tables.md) and
[Kamidori's](kamidori-data-tables.md). A reading here rests on sankai's own data or consumers, never on a likeness
alone.

The game is a naval strategy game. Its forces (factions with a leader, legions of classed units and a fleet of ships)
take turns on a sea map of zones and sea areas (MAP); a battle plays on a field (FIELD) after its briefing (BRIEF); the
dock (DOCK) and the shops (DEAL, SHOP) come between turns, and the scenes between them all. GAMESTART offers seven
scenarios, the first the tutorial.

## How the data gets into memory

Like the other games, sankai has no data files. Every table is a script of constant writes into the flat global bank:
`mov` for integers, `set-string` for text, `copy-inline-int-array` for a few bulk arrays. Runtime code reads the bank
with `lookup-array` (`base + id`) and `lookup-array-2d` (`base + row * stride + column`).

**One array per field.** A table is a set of parallel arrays. A record's field is the cell
`base + cells_per_id * id + column`: one cell per id for a scalar, several for a short list. Each array is allocated
for the table's *capacity* whether or not an id is used, and the arrays of a table lie back to back. Ids are sparse
and mostly start at 1.

**Boot order.** `INIT2.BIN` writes its constants (`INIT2@0x0`..`0xe1`), then calls 41 initializers in this order
(`INIT2@0xe6`..`0x15e`): SCINIT, CHINIT, CNINIT, CLINIT, AFINIT, SKINIT, MNINIT, ITINIT, RTINIT, CAINIT, STINIT, FBINIT,
LBINIT, SBINIT, ELINIT, DVINIT, DUINIT, RUINIT, RSINIT, REINIT, BLINIT, RFINIT, DBINIT, EBINIT, FOINIT, OBINIT, MAINIT,
ESINIT, DLINIT, CVINIT, OPINIT1, OPINIT2, CGINIT, SPINIT, MUINIT, VIINIT, CIINIT, CFINIT, TUINIT, TIINIT, BTANINIT2.
Op `0x143` then runs each mounted append catalog's AUTORUN, in selector order (`INIT2@0x2a1`): `$1$AUTORUN`,
`$2$AUTORUN` and `$3$AUTORUN`, which call their own `$n$<TABLE>.BIN` for all 41 tables, in the same order, with no test
before any call. The install has three appends, so a table's runtime image is the **base, then `$1$`, then `$2$`, then
`$3$`**, later writes winning. Of the 123 fragments, 72 write nothing at boot: 19 of `$1$`'s, 29 of `$2$`'s and 24 of
`$3$`'s ("The appends' drivers" below). No fragment changes a cell an earlier layer wrote (the boot image, compared
cell by cell): the fragments add records, or fields to records the base made.

**On demand.** Nineteen scripts are not run by INIT2's calls, so they are not in the boot image: twelve `*INIT`
tables, WRINIT, ZOINIT, MOINIT, FIINIT, FMINIT, SHINIT, DDINIT, DCINIT, FRINIT, EVINIT, DPINIT and BTANINIT, six chain
scripts, READY, TUMES, SETSSBONUS, MAGICACT, RUSESEEK and RUSEACT, and SCJUMP. INIT2 puts each in slot 0 of a hook
chain, and each append its fragment in its own slot ("Hook chains" below); the screen that uses the table walks the
chain.

## Which files are authored data

`games/sankai/` holds the archives `DATA1`–`6.ALF` and the three appends `APPEND01.ALF` (with its `APPEND01.AAI` index,
selector 1, 427 entries), `APPEND02.ALF` (`APPEND02.AAI`, selector 2, 135 entries) and `APPEND03.ALF` (`APPEND03.AAI`,
selector 3, 531 entries), the engine (`AGE.EXE`, `AGERC.DLL`), five uninstallers and a readme, and 54 loose game files
in its root: `SYS4INI.BIN`, 45 scripts (four of them `$1$` records: `$1$CAINIT`, `$1$CLINIT`, `$1$ITINIT` and
`$1$STINIT`) and eight pictures. Native AGE reads a loose file before the archive, and the data tooling reads the
install the same way (`tools/paths.py`'s `scripts()`), so every count below includes them. Twelve tables have a loose
copy, CAINIT, CHINIT, CIINIT, CLINIT, DLINIT, ITINIT, OBINIT, REINIT, RSINIT, SBINIT, STINIT and ZOINIT, and four
fragments, `$1$CAINIT`, `$1$CLINIT`, `$1$ITINIT` and `$1$STINIT`; so does the chain script READY. INIT2 and the
AUTORUNs have none. The script
catalog is `S4IC448`, with 664 scripts (469 base, 195 append: 67 `$1$`, 58 `$2$` and 70 `$3$`). The title shows
`Version 1.04.0015`; where the loose files come from is not established here.

## Tooling

All commands run from `age-reimpl/` with `py -3.11 -X utf8` and `--game sankai`
([the tools reference](tools-reference.md)):

1. `parse_sys4ini.py` → the asset index and call-script names.
2. `extract_phase2.py` → `build/games/sankai/disasm/*.asm` and the text corpora.
3. `init_image.py` → `build/games/sankai/init-image.json`, the **executed** boot image: the port's VM runs the boot
   order above and records what each of the 164 scripts wrote (41 tables and 41 fragments of each append).
4. `init_layout.py` → each table's layout, inferred from the write order and the image, with 珊海王の円環's leaders
   (`SANKAI` in the tool). `init_layout.py <TABLE>` prints a table's arrays column by column, `--markdown` the layout
   tables below, and `--write` saves them as `build/games/sankai/data/<TABLE>.layout.json`.
5. `global_map.py` → `build/games/sankai/global-var-map.{json,md}`, the access shape of every global, and
   `story_flags.py` → `build/games/sankai/story-flags-candidates.json`, the globals the scripts branch on.

`init_layout.py` is given the array each record writes first (the *leader*) and the table's capacity, takes a
record's id from the leader cell, and finds every other field as the `(stride, base)` on which the most records
agree. Where that cannot work, the leader declares the array (`arrays=` in the tool), and a declared array keeps its
base: FBINIT's voices take 21 cells a faction, which the tool would take for 20 ("FBINIT" below). Tables with no single
leader, AFINIT among them, are shown by the arrays the scripts index (`lookup-array` operands), which is a weaker view:
an array no script indexes with a variable is not seen, its cells are counted in the array before it, and the base
shown is the indexed array's, not always the field's. The tool does not lay out the on-demand tables, which are not in
the boot image; their sections are read from their listings.

**The grid, and `†`.** A table's arrays lie back to back, each a whole number of capacities long, so their bases
agree modulo the capacity. The tool marks an array whose base does not: `†` in the layouts below. Such an array
either has another table's cells between it and the rest, or is not indexed by the record's id at all, and then
the base and the ids in its row are wrong. Each `†` row says which.

**The saved prefix.** A save keeps the integer globals below `0x34f102` (3,469,570) and the string globals below
`0x3f0` (1,008), and the first float global alone, the profile's `persistence.bankDimensions`
([the format notes](sys4-format-notes.md)); the banks hold 8,198,951 integers, 30 floats and 114,261 strings. The
prefix is large, and the game's own state lies inside it, but every boot table's arrays lie above it (the lowest cell
a boot table writes is SCINIT's `G[0x351c14]`, the lowest string MUINIT's `GS[0x2cbc]`), so a save carries none of
them, and INIT2
writes them on every boot and every load ("The boot order" below): a change to a table reaches a saved game too. A
table's section says where the game copies a field into a cell below the prefix, which a save then keeps.

## Table inventory

"boot" means INIT2 runs the table and then `$1$AUTORUN`, `$2$AUTORUN` and `$3$AUTORUN` run its layers ("Boot" below; 72
of the 123 layers write nothing). "On demand" tables sit in slot 0 of a hook chain and their layers in slots 1 to 3; the
scripts that walk the chain are named. Some rows are not tables but chain scripts that the tables' screens walk, listed
with the tables they serve.

| table | holds | runs |
|---|---|---|
| SCINIT | scenes, ids 0..5734 (602: 570 base, 16 `$1$`, 16 `$3$`): the script, the SCJUMP context that offers it, the on-map flag | boot |
| SCJUMP | the scene dispatch: rules by context, 1 to 9, that queue a scene when their tests hold (604 base rules, 26 `$1$`, 120 `$3$`, none in `$2$`); groups 1 to 4 take one scene each | on demand: `scjump_chain_script_ids` (MAP, 31 walks; DEAL, context 7) |
| CGINIT | CG gallery entries, ids 1..1120 (12 from `$1$`): CG, thumbnail and save picture, tab, page, place, CGVIEWER's offsets | boot |
| SPINIT | scene replays, 9 × page + slot (48: pages 0 to 5 and the two movies on page 30): a replay script or a movie, and its kind | boot |
| MUINIT | music room tracks, ids 1..31: the unlock resource, the BGM number, the title | boot |
| OPINIT1 | the options screen's items, 100 × page + item (57 items on pages 1 to 4, 6 to 13 and 31): tab, order, name, two help lines; and keyed 200 × page + item, the control, the slider's style, range and step | boot |
| OPINIT2 | the option pages' order, pages 1 to 13 | boot |
| TUINIT | tutorials, ids 1..45: the text box's x and y (the text is TUMES's, on demand) | boot |
| TIINIT | tips, ids 1..64, which INFOTU lists: sort key, picture, title, six lines | boot |
| CHINIT | characters 1..921: the short name, the sort key and the sex. 197 ids, 161 named; 1..61 the story people, 220 and up monster and troop kinds. `$1$` adds 8, `$2$` 42 and 914..916 (written three times, the last set stands), `$3$` 40 and 43..49 | boot |
| CNINIT | the speakers, keyed by character id: the full name, six name forms, two history pictures and the voice character. 78 records, ids 1..126 | boot |
| CLINIT | classes, 10 × character + k: name, character, class change (from-class, level, requirement), level range, nine base stats and growths, troops, attack type, domain, race, personality, skill and its levels, portraits, battle pictures and voices. 225 records, ids 11..9998, capacity 10000 | boot |
| CVINIT | voice settings 0..24: the 設定 voice page's rows (order, labels with the voice actor, sample voice, pictures), the default name colour, and each character's setting by character id. 25 records | boot |
| CIINIT | the 人物 book's profiles, keyed by character id 1..61: order, name, seven lines, a character per line and three scene-seen conditions per line. 35 records | boot |
| CFINIT | the characters' forms, 20 a character, forms 1..7: name, conditions, book picture and its y offset, figure picture, 25 gallery pictures a form. 35 characters | boot |
| VIINIT | the glossary (INFOVO): 13 requests of the 海洋侯, then terms; order, title, six lines, a picture, six scene-seen conditions per line. 90 records, ids 1..107 | boot |
| MNINIT | personalities 1..7, 13..18, 99 (好戦, 普通, 気弱 … 激怒): name, the HP percentage a unit retreats at, and values FIELD and SETPREY read. 14 records, capacity 100 | boot |
| SBINIT | ship types 1..96 (not people): name, order, eight stats (支配力上限, 移動, 軍団数, 予備部隊数, 砲撃, 充填, 収奪, 耐久 by DOCK's labels), facilities, resource amounts, pictures and the battle map. 85 records, capacity 100 | boot |
| CAINIT | the world map's turn events (not people): title, three message lines, order, conditions (side, fleet and class, chance, count, interval, first turn, story flags), effects (支配力, resources, an item, a joining class, a flag), picture, sound. 74 records, ids 1..806 | boot |
| AFINIT | attack type names 1..3, race names 1..15, an unread attack-type percent grid, and FOINIT's two formation grids (matchup, stat percents) | boot, `INIT2@0xf2`; its fragments are a bare `exit` |
| SKINIT | unit skills 1..34 (side-wide bonuses through the SETSSBONUS chain) | boot, `INIT2@0xf5`; `$3$SKINIT` adds 24..34 |
| ITINIT | items 1..1707 (171): rings and unique items, equipment and orbs, ruse cards, materials | boot, `INIT2@0xfb`; all three fragments add items |
| RTINIT | battle routines 1..9, 100 steps each (32 steps): the order and the rule | boot, `INIT2@0xfe`; fragments a bare `exit` |
| ELINIT | encounters 1..51 (31): a chance that an EBINIT special fleet breaks into a battle | boot, `INIT2@0x110`; `$3$ELINIT` adds 51 |
| DVINIT | ship devices 1..18, three levels each | boot, `INIT2@0x113`; fragments a bare `exit` |
| RSINIT | ruses 1..47 (23): card, cost, turns and the world-map animation | boot, `INIT2@0x11c`; fragments a bare `exit` |
| EBINIT | special fleets 1..43 (42): unit, music, entry point, item won | boot, `INIT2@0x12b`; `$1$` adds 36, `$3$` 37..43 |
| FOINIT | formations 0..6: the six slots a side, their facing and idle motion | boot, `INIT2@0x12e`; each fragment writes formation 0 |
| MAINIT | magics 1..99 (64): kind, side, aim, area, cost, stages, battle animation | boot, `INIT2@0x134`; `$1$` 81, `$2$` 82 and 83, `$3$` 84..90 |
| ESINIT | battle results 1..17: the points a side scores | boot, `INIT2@0x137`; fragments a bare `exit` |
| BTANINIT2 | battle animations 11..701 (63), seven effect slots each | boot, `INIT2@0x15e`; `$1$` 501, `$2$` 601 and 602, `$3$` 701 |
| BTANINIT | the effect slots 0..6 of the animation in play (picture, sheet, length, offset, scale, sound) | on demand, chain `G[0x7d1a62]` walked by DRAWEFFECT; slots 1..3 hold the fragments |
| MAGICACT | not a table: per-magic actions after the animation | chain `G[0x7d1ac2]` walked by EXECMAGIC (`@0x11ca`..`0x1202`); slot 1 `$1$MAGICACT` (no case), slot 3 `$3$MAGICACT` |
| battle units | 40 unit slots (1..39 used): side, id, skill, stats, routine, position, facing, flags | SETUN and FIELD; not a boot table |
| FBINIT | factions (勢力) keyed by faction id 0..103 (100 records: 70 in the base, 2 from `$1$`, 1 from `$2$`, 27 from `$3$`): name, sort key, leader (a character id), starting rank and turns per rank, units' base level and turns per level, AI policy, colour, flagship's ship kind, seven starting resources, ten legion sets, starting items, a five-card deck, the magic cut-in's position and draw mode, two flags (legions kept together, passed over by the AI), 15 pictures and 21 voices | boot |
| LBINIT | legion sets (軍団セット) keyed by set id 1..1247 (581: 439 in the base, 12 from `$1$`, 3 from `$2$`, 127 from `$3$`): the CLINIT class of each of six unit slots, the force rank that opens each slot, the formation (FOINIT id), an AI role | boot |
| FIINIT | a battle field's settings, one branch per field id (217: 209 in the base, ids 1..331; 3 from `$1$`; 5 from `$3$`; `$2$` empty): name, BGM, speed percents by unit kind, a drift, ground and overlay pictures; a scrolling overlay and a weather no field sets | on demand, chain `G[0x7d1962]` (FIELD, BRIEF, MAP) |
| FMINIT | a battle field's geometry, one branch per field id (233: 225 in the base, ids 0..331; 3 from `$1$`; 5 from `$3$`; `$2$` empty): wall polylines, exit-area polygons and the sides each lets out, up to ten OBINIT objects, the 17 × 18 cell grid | on demand, chain `G[0x7d1982]` (FIELD, BRIEF, MAP) |
| STINIT | scenarios: the starting world, the start menu's pictures and voices, unlock cells of the shared profile | boot (INIT2), then `$1$` and `$3$` |
| WRINIT | the world in play's settings: name, map tiles and their layout, atlas pictures (one record) | on demand: `wrinit_chain_script_ids` `G[0x7d1902]`, walked by SETWORLD (a new world, and a load), MAP (to name another world, then the world in play again), DEBUGMAP |
| ZOINIT | the world's zones: names, groups, battle fields, the starting legions of world 3 | on demand: `zoinit_chain_script_ids` `G[0x7d1922]`, walked by SETZONE (for SETWORLD), DEBUGFIELD |
| MOINIT | the world's sea areas: names, crossing needs, battle fields, starting fleets, markers, blockade pictures and links, ways to other worlds | on demand: `moinit_chain_script_ids` `G[0x7d1942]`, walked by SETMOOR modes 0 and 3 (for SETWORLD), DEBUGFIELD |
| BLINIT | blockades: the conditions under which a shut sea area opens | boot, then `$3$` |
| RFINIT | timed sea obstacles: kind, world, area, how often and how long, start and end flags | boot, then `$3$` |
| DBINIT | the obstacles' markers by kind: frame count, loop time | boot |
| RUINIT | ruins: name, dungeon row, sides, conditions, picture, discovery line | boot, then `$1$` and `$2$` |
| DUINIT | a ruin's floors (100 × row + floor): name, battle field, enemy legion set and level, reward item | boot, then `$1$` and `$2$` |
| REINIT | reinforcements: a fleet into a sea area or a legion into a zone, for a side, under world, turn, chance and flag conditions | boot, then `$1$`, `$2$` and `$3$` |
| OBINIT | object kinds a battle field holds: name, picture, frame size and layout | boot (base only) |
| RUSESEEK, RUSEACT | not tables: the ruses' targeting and action code, columns 0 and 1 of `ruse_chain_script_ids` `G[0x7d1ae2]` [32][2] | on demand: RUSE and RSRTN walk column 0; MAP@0x8be8 calls RUSEACT itself, so the appends' RUSEACT fragments never run |
| DLINIT | duels, ids 1 to 6 (base only): the name, where each is offered (map or shop 1), each side's faction, legion set and formation, the battle field and music, the opening and result scenes, required and barring flags; a voice and one more cell with no reader | boot |
| DCINIT | a ship kind's dock investments, keyed by record id (604 records: kinds 1 to 7, 15 and 38 in the base, kind 51 from `$1$`): name, sort key, the force rank an AI owner needs, ship level and eight stat gains, an item given, a device level, seven resource costs, flags and minimums, rings, a prerequisite record | on demand, chain `G[0x7d19e2]` (SETDOCK, from SETSHIP, DOCK, DEBUGMAP) |
| FRINIT | a force's growth, keyed by force and chosen by its faction and rank 1 to 10 (14 factions in the base, 1 from `$1$`, 18 from `$3$`; 330 branches): a unit level bonus, up to ten legion sets, a per-resource recovery allowance, per-resource spoils | on demand, chain `G[0x7d1a02]` (SETFORCE, ADDUN, MAP) |
| EVINIT | rank-up rules, not a table: by faction and scenario, + 1 rank once per step as main forces fall or the force's 支配力 drops (215 rules in the base, 5 from `$1$`, 170 from `$3$`) | on demand, chain `G[0x7d1a22]` (MAP, each force's turn) |
| DPINIT | AI-policy rules, not a table: by faction and scenario, a policy 1 to 6 as main forces fall or 支配力 drops (297 rules in the base, 2 from `$1$`, 28 from `$3$`) | on demand, chain `G[0x7d1a42]` (MAP, each force's turn) |
| SHINIT | the shops' offers, shops 1 and 2 (base), 3 (`$2$`) and 4 (`$3$`), 244 offers, slots 1 to 155: a keeper header, then per offer the kind (item, unit, resource), the thing, the amount, up to seven price columns grouped into ways to pay, a player-force mask, flags, a minimum turn, rings | on demand, chain `G[0x7d19a2]` (DEAL, before SHOP) |
| DDINIT | deeds of the player's force, 11 per force for forces 1 to 6 (base only): name, two scores, required flags; four more conditions never written | on demand, chain `G[0x7d19c2]` (SETDEED, from DEED, LEGEDIT, MAP) |
| TUMES | tutorial pages, not a table: 45 tutorials, 178 pages (base only) | on demand, chain `G[0x7d1a82]` (TUTORIAL) |
| READY | story flags set from the game's state, not a table: 133 flags in the base (7074 to 8337), 2 from `$1$`, 41 from `$3$` | on demand, chain `G[0x7d1882]` (SETADVFLAG, from DEAL and MAP) |
| SETSSBONUS | skill bonuses in battle, not a table: cases for skills 1 to 22 (base) and 24 to 34 (`$3$`) | on demand, chain `G[0x7d1aa2]` (FIELD, one slot by SKINIT's `G[0x50e198 + skill]`) |

## Boot

### The boot order (SYSTEM4)

SYSTEM4 runs these steps on each root run:

1. It stops voices 0 to 2 and centres their pans (`SYSTEM4@0x4`..`0xd`, `label_8e4`), and sets up the text layouts and
   their object ranges (up to `SYSTEM4@0x17d`).
2. It loads `options_stored` `G[0x5]` from the shared profile (`SYSTEM4@0x184`). If the cell is set, it runs
   LOADCONFIG (`@0x18e`) and LOADCHARM (`@0x191`); if not, it runs INITCONFIG (`@0x197`) and INITCHARM (`@0x19a`), then
   sets `G[0x5]` to 1 and stores it (`@0x19d`..`0x1a2`). Then it runs CHECKCONFIG (`@0x1a5`), which falls back to
   ＭＳ 明朝 / ＭＳ ゴシック when a saved font is not installed and sets the text colours (INITCONFIG below).
3. It copies the inline array 0, 4, 5, 7 into `sound_channels` `G[0x34f121]` (`SYSTEM4@0x1a8`): the channels released
   after a scene (`sfx-release (global-int 0x34f121)` … `0x34f124`, `SYSTEM4@0x6ec`..`0x6f5`, and in 201 scripts).
4. It sets twelve input actions and their keys (`SYSTEM4@0x1ad`..`0x1e2`), copies 0, 3, 2, 1, 4, 5, 6, 7 into
   `joystick_buttons` `G[0xa9a9]` (`@0x1e7`) and maps the eight buttons from it (`@0x1ec`..`0x20f`). Only SYSTEM4
   reads the cells.
5. It sets the display background, preloads a script slot and sets two pictures as textures 0xf and 0x11
   (`SYSTEM4@0x21c`..`0x23c`).
6. It runs INIT2 (`SYSTEM4@0x243`), then sets up the message font (`@0x246`..`0x285`): size 30, the text and effect
   colours `G[0x34f18d]`, `G[0x34f18e]`, the font `message_font_name` `GS[0x3ea]`, op `0x2fe` with `ruby_font_name`
   `GS[0x3eb]`, ruby size 10, line spacing 16, and the render mode and offset CHECKCONFIG chose (`G[0x34f18b]`,
   `G[0x34f18c]`). It sets `G[0x3f17]` to 0 before and to 2 after (`@0x246`, `@0x285`); the scene pass repeats the
   same setup before each scene (`@0x687`..`0x6cb`).
7. It reaches op `0xae continue-save-load-stack-restore` (`SYSTEM4@0x28a`). On a numbered load, the engine zeroes
   every bank, copies the saved prefix back, and runs each restored frame from its entry up to `0xae` ([the engine
   notes](engine-re.md), "A load zeroes each bank in full"). So steps 1 to 6 run on every boot and on every load: on a
   load, the options come back from the shared profile after the save's restore, and INIT2 runs with the saved cells
   already in place.
8. On the first root run only, it runs LOGO (`SYSTEM4@0x295`). Then, on every root run, it runs INIT (`@0x298`, below)
   and TITLE (`@0x29b`).
9. It loops on `system_mode` `G[0x0]` (`SYSTEM4@0x29e`..`0x8df`): 1 a scene (below), 2 FIELD, the battle
   (`@0x894`), 3 MAP, the sea map (`@0x8a8`), 4 NOVEL (`@0x8bc`) and 5 DEAL, the shops (`@0x8d0`); any other value
   shows 不正な実行モード and asks to exit (`@0x8d6`..`0x8de`).

### INITCONFIG (the options)

INITCONFIG only runs its five parts, INITCONFIG1 to INITCONFIG5 (`INITCONFIG@0x0`..`0xc`); INITCONFIG5 is a bare
`exit`. Each part sets its cells and stores each in the shared profile; LOADCONFIG loads the same cells back, the four
fonts and the three 1000-cell arrays included (`LOADCONFIG@0x0`..`0x86`). The options screen, CONFIG1, lists the
items OPINIT1 describes (below) and maps each item to its cell (`CONFIG1@0x175b`..`0x1b23` reads, `@0x1b24`.. writes
and stores): the item's name says what the cell does. CONFIG1's reset buttons run one part with the engine's register
script: tab 0 INITCONFIG1, tab 1 INITCONFIG2 and INITREGMES, tab 2 INITCONFIG3 and INITREGSOUND, tab 4 INITCONFIG5
and INITREGINPUT, and the full reset INITCONFIG and all three (`CONFIG1@0xcfb`..`0xd7d`); CONFIG2 runs INITCONFIG4
(`CONFIG2@0xc43`). The boot runs no INITREG script: the engine keeps the message speed, the volumes and the input
settings itself. Every cell below lies below the saved prefix, so a save keeps them too, but a load reloads them
from the shared profile (step 7 above).

| cell | default | option item (OPINIT1 page, item) | holds |
|---|---|---|---|
| `G[0xa9b6]` `autosave_off` | 0 | 1, 2 オートセーブの実行 (ON while 0) | MAP autosaves at a turn's start (comment オートセーブ実行, `MAP@0xe56`) only while it is 0 (`MAP@0xe41`, `@0xd558`) (INITCONFIG1). |
| `G[0xa9b5]` `choice_cursor_follow` | 1 | 1, 3 選択肢カーソル自動追尾 (bit 0) | While bit 0 is set, a choice menu puts the cursor on its first row (`BUNKI@0x26c`, `SBUNKI@0x229`). |
| `G[0xa9bc]` `save_comment_kept` | 0 | 1, 4 上書きセーブ時のコメント削除 (ON while 0) | While 0, an overwrite clears the slot's caption `GS[0x0 + slot]` and stores it (`SAVE@0x1198`); `SAVE@0xee5` tests it for 1. |
| `G[0xa9ba]` `tutorial_repeat_off` | 1 | 1, 5 本編チュートリアル再表示 (ON while 0) | While 1 (and STINIT's `G[0x42a3d5 + G[0x9df0]]` is set), TUTORIAL loads the tutorial's shown flag from the shared profile, so a tutorial shown in any game is skipped (`TUTORIAL@0x0`..`0x40`; TUINIT below). |
| `G[0xa9be]` `battle_switches` | 1 | 2, 1 to 3 壁ライン表示, 戦闘魔法選択解除, 戦闘早送り解除 (bits 0 to 2) | FIELD tests the bits (`FIELD@0x82cf`, `@0x3855`, `@0x54db`). |
| `G[0xa9bf]` `battle_fps` | 30 | 2, 4 戦闘ＦＰＳ (30 or 60) | CONFIG1 sets 30 or 60 (`CONFIG1@0x1c37`, `@0x1c3f`); FIELD divides 1000 by it (`FIELD@0x11cf`) and puts 30 back when it is not above 0 (`FIELD@0x28`..`0x36`). |
| `G[0x139b]` `system_effects_off` | 0 | 3, 1 システムエフェクト (ON while 0) | 88 reads in 26 scripts. |
| `G[0xa9bd]` `effects_off_bits` | 0 | 3, 2 to 5 マップエフェクト, マップアニメ, 戦闘エフェクト, 戦闘アニメ (ON while bit item − 2 is clear) | Read by MAP, FIELD, DOCK, DRAWEFFECT, DRAWMESBOX, EXECMAGIC, EXECSLUG and LEGEDIT (`CONFIG1@0x1870`). |
| `G[0xa9b3]` `confirm_save_load` | 3 | 4, 1 and 2 (bits 0, 1) | Bit 0 asks セーブしますか？ (`SAVE@0xe27`), bit 1 ロードしますか？ (`SAVE@0xd35`); above 0, 削除しますか？ (`SAVE@0x12a0`, `@0x1635`). |
| `G[0xa9b4]` `confirm_commands` | 31 | 4, 3 to 7: タイトルへ戻る, ゲームを終了, その他資源消費, 部隊解雇, 部隊雇用 (bits 0 to 4) | `CONFIG1@0x18cd`..`0x192d`; 440 reads in 209 scripts. |
| `G[0xa9c9]` `speaker_full_name_option` | 0 | 6, 2 フルネーム表記 (bit 0) | `CONFIG1@0x1953`, `@0x1df2`. The name plate reads it (`CONFIG@0x65d`..`0x686`, "CNINIT" below); its other readers are not traced. |
| `GS[0x3ec]` `parameter_font_name` | ＭＳ ゴシック | 8, 1 パラメータ | The font of the parameter panels (`CONFIG1@0x2460`, `@0x24c4`). |
| `GS[0x3ed]` `description_font_name` | メイリオ | 8, 2 説明文 | The font of the descriptions (`CONFIG1@0x2476`, `@0x24dd`). |
| `GS[0x3eb]` `ruby_font_name` | ＭＳ ゴシック | 8, 3 ＡＤＶルビ | Op `0x2fe`'s font, before the ruby size (`SYSTEM4@0x268`). |
| `GS[0x3ea]` `message_font_name` | メイリオ | 8, 4 ＡＤＶメッセージ | The message font (`SYSTEM4@0x262`). |
| `G[0xa9c5]` `text_edge_on` | 1 | 8, 5 ＡＤＶ文字効果／縁表示 | Set: render mode 3, offset 1; clear: mode 1, offset 0 and the effect colour = the text colour (CHECKCONFIG `label_79`). |
| `G[0xa9c4]` `speaker_colour_bits` | 2 | 8, 6 and 7 キャラクター別縁色変更, キャラクター別文字色変更 (bits 0, 1) | Bit 0 puts the speaker's colour `voice_name_colors[G[0x42b0ba]]` into the effect colour, bit 1 into the text colour (`CHECKCONFIG@0x83`..`0xd5`). |
| `G[0xa9c6]` `message_window_alpha` | 0xc0 | 9, 1 透明度【通常】 | Copied into the window's alpha `G[0x34f18f]` before a page (`SYSTEM4@0xbda`). |
| `G[0xa9c7]` `message_window_alpha_cg` | 0xa0 | 9, 2 透明度【ＣＧ表示時】 | Used instead in a scene while a CG is on screen (`SYSTEM4@0xbed`..`0xc0c`). |
| `G[0xa9c2]` `message_window_colour` | 0 | 9, 3 to 5 色変更 Ｒ, Ｇ, Ｂ | `0xRRGGBB`, split and joined by CONFIG1 (`CONFIG1@0x223b`..`0x2283`); `gfx-draw-color` paints the window with it (`SYSTEM4@0xa1f`, `@0xb33`); 868 reads. |
| `G[0xa9c8]` `novel_background_alpha` | 0x80 | 9, 6 透明度【ノベルモード時】 | Used in mode 4, NOVEL (`SYSTEM4@0xc14`..`0xc22`). |
| `G[0xa9c3]` `voice_continues_past_page` | 1 | 11, 1 文章切替時の音声継続 | While it is 0, a page's end stops voices 0 and 1 (`SYSTEM4@0xba9`..`0xbcb`); TUMES reads it 178 times (INITCONFIG3). |
| `G[0xa9bb]` `male_voice_off` | 0 | 11, 2 Ｈシーン時の男性ボイス (ON while 0) | Bit 0 is tested by INITREGSOUND (`@0x111`); 9840 reads, in the scenes' voice lines (INITCONFIG3). |
| `G[0xa9c1]` `background_sound_off` | 0 | 12, 1 効果音 (ON while 0) | While it is set, channel 9 is released instead of looping the page's sound `G[0x4fb9]` (`INITREGSOUND@0x34`) (INITCONFIG3). |
| `G[0xa9c0]` `background_voice_off` | 0 | 12, 2 音声 (ON while 0) | The background voice switch (`INITREGSOUND@0x58`) (INITCONFIG3). |
| `G[0x3b2f]` … +999 `voice_mute_switches` | 0 | none on CONFIG1 | 1000 cells, cleared and stored (`INITCONFIG4@0x0`..); INITREGSOUND reads the cell of the speaker's voice setting `G[0x42b0ba]` (`INITREGSOUND@0xee`). |
| `G[0xa9ca]` … +999 `voice_volumes` | 10000 | 31, 4 ボイス音量 | One volume per voice setting (`INITCONFIG4`; op `0x2ff` with 2, `INITREGSOUND@0x142`); CONFIGCV changes them. |
| `G[0xadb2]` … +999 `voice_name_colors` | CVINIT's | 31, 1 to 3 色変更 Ｒ, Ｇ, Ｂ | One colour per voice setting: CVINIT's `G[0x42acd1 + i]`, or −1 where that is 0, each stored (`INITCONFIG4@0x0`..`0x7c`); INIT2 fills a −1 again once CVINIT has a colour (below). |
| `G[0x3f17]` | 0 | none | INITCONFIG2 sets it, not stored; CHECKCONFIG sets 0 and SYSTEM4 2 around the font setup. Not decoded. |

The other CONFIG1 items are the engine's own settings: ウィンドウ表示 (`get-windowed`, `request-screen-mode`,
`CONFIG1@0x177c`, `@0x1b40`), page 6 items 3 and 4 (op `0x2cc`, bits 0 and 1), page 7 item 1 (`get-auto-message-option`
bit 0), page 10 items 2 to 4 (`get-audio-route-enabled` 1 to 3), page 13 items 1 and 2 (op `0x306`, bits 0 and 1), and
the sliders of pages 6, 7 and 10. INITREGMES sets the glyph delay 25, the auto times 1500 and 2500, the pitches 150
and 150 and option 0; INITREGSOUND the volumes 5000, 5000, 5000 and 10000 and routes 1 to 3 on; INITREGINPUT only op
`0x307` with 1.

INITCHARM copies 1, 2, 5, 4, 7, 10, 13, 16, 0 into `G[0x13b0]` … +8 and stores them; LOADCHARM loads them. CHARMEDIT
changes them and calls INITCHARM to reset; SETCHARM (`SYSTEM4@0x5eb`, before each scene) and DRAWCHARM read them,
4503 reads in all. Not decoded.

### INIT and INITGAME (the new game's cells)

INIT runs at every root run, before TITLE (`INIT@0x0`..`0x16`):

| cell | value | what it is |
|---|---|---|
| `G[0x3f1f]` … `G[0x3f27]` | 1 | MENU copies them to and from `G[0x3f28]` (`MENU@0x50`, `@0x104d`) and reads them (`@0x775`, `@0xb68`). Not decoded. |
| `current_world` `G[0x107f7]` | 1 | The world map in play. GAMESTART sets it from STINIT's `G[0x42a37b + scenario]` (`GAMESTART@0xbca`..`0xbd1`); CHANGEWORLD and DEBUGMAP set it; SETWORLD runs the world's scripts by it (Hook chains below); the `$1$` fragments test it for 21. |
| `G[0xb19a]` | 1 | The player's force, by GAMESTART's writes (`GAMESTART@0xc0f`..`0xc77`) and MAP's debug output (BtForce, below). 2105 reads; SCJUMP tests it in 555 rules. |
| `G[0x30be81]` | 1 | Cell 1 of the forces in play `G[0x30be80 + force]`, which GAMESTART clears for 100 forces (`GAMESTART@0xbfc`). |

INITGAME (GAMESTART `@0x1d3d`, TITLE `@0x6b6`) sets up a new game: SETWORLD with `G[0x7923d0]` = 0, the decks and fleets
of forces 1 to 99 that are in play or the player's (`G[0x1fef60]`, `G[0x784283]` stride 10, `G[0x33b451]` stride 100,
`G[0x33a899]` stride 25), SETFORCE for each force with `G[0x1fefc4 + id]` > 0 when STINIT's `G[0x42a3f3 + G[0x9df0]]` is
set, `G[0x1feefb]` = `G[0xb19a]`, `G[0xb19f]` = 0, and the map view `G[0x107f8]`, `G[0x107f9]` centred on the player's
position, clamped by `G[0x605ba4]` and `G[0x605ba5]`. Those cells are the world's ("The world" below).

### INIT2 (the boot driver)

INIT2 writes its constants, calls the 41 base tables (`INIT2@0xe6`..`0x15e`), fills slot 0 of the hook chains
(`INIT2@0x161`..`0x1bb`, below) and the picture and script lists (`@0x1c0`..`0x29c`), and then runs op
`0x143 run-mounted-append-autoruns` (`INIT2@0x2a1`). The inline arrays' values come from `INIT2.BIN` itself, where
`copy-inline-int-array` reads a block with a count before it at the code offset.

| offset | write | what it is |
|---|---|---|
| `INIT2@0x0`..`0x37` | `scene_graphic_element_numbers` `G[0x34f135]` … `G[0x34f140]` = 201000, 201020, 201100, 201120, 201140, 201160, 201180, 201200, 201220, 201240, 201260, 202000 | The graphic element numbers of a scene's layers (`SN0000` draws through `G[0x34f13c]`). |
| `INIT2@0x3c`..`0x7d` | `GF[0x11]` … `GF[0x1c]`; `quad_alphas` `G[0x3518b3]` … +3 = 255, `quad_colours` `G[0x3518b7]` … +3 = `0xffffff` | A quad's vertices: z, u and v, and four alphas and colours. 240 scripts draw through them (`create-polygon …`, `SYSTEM4@0x59f`, `@0x9e6`). A save keeps no float but the first. |
| `INIT2@0x82`..`0x91` | `G[0x79ed95]` … +9 = 925, 955, 985, 1015, 1045, 910, 940, 970, 1000, 1030; `G[0x79ed9f]` … +9 = 352, 322, 292, 262, 232, 367, 337, 307, 277, 247; `G[0x79eda9]` and `G[0x79edb3]` … +9 = 627 × 5, 652 × 5 | Two sets of ten x and y positions, two rows of five, one set mirrored: DRAWGAUGE, EXECMAGIC and FIELD read them as `[k][10]` (`DRAWGAUGE@0x50b`, `FIELD@0x52c3`). Not decoded further. |
| `INIT2@0x96`..`0xdc` | `GS[0x17e5a]` … `GS[0x17e63]` = 陸, 海, 空, 鉱物, 植物, 財宝, 家畜, 魔品, 木材, 水; `GS[0x17e65]` … `GS[0x17e69]` = Ⅰ to Ⅴ | Two lists of names: the domains 陸, 海 and 空 (`DRAWUNITINFO@0xb80`..`0xbb4`), the resources 鉱物 to 水 (`SHOP@0x1857`), and the levels Ⅰ to Ⅴ (a class skill's, `DRAWUNITINFO@0xd14`..`0xd6b`). |
| `INIT2@0xe1` | `G[0x79f35d]` … = 3091, 8101, 8001 | Read by `AFTERMATH@0x4f2`. Not decoded. |
| `INIT2@0x1c0`..`0x1f7` | `cg_tab_sheets` `G[0x3696fc]` … +11 = SO040A … SO040L | The CG gallery's tab pictures (CGINIT below). |
| `INIT2@0x1fc`..`0x21a` | `replay_page_sheets` `G[0x375939]` … +5 = SO041A … SO041F, `G[0x375957]` = SO041Z | The replay room's page pictures, pages 0 to 5 and 30 (SPINIT below). |
| `INIT2@0x21f`, `0x224` | `music_page_sheets` `G[0x375b94]`, `G[0x375b95]` = SO042A, SO042B | The music room's pages (MUINIT below). |
| `INIT2@0x229`.. | `world_geometry_script_ids` `G[0x791384]` … = WORLD01 … WORLD06, WORLD11 … WORLD16 | Slot 0 of the world scripts (Hook chains below). |
| `INIT2@0x265` | `G[0x7d1862]` = SO038.AGF | Slot 0 of a picture list (Hook chains below). |
| `INIT2@0x26a`.. | `G[0x797616]` … = RTN_A001 … | Script ids FIELD runs by `G[0x797615 + G[0x7958c5]]` (`FIELD@0x370b`..`0x3750`): the battle routines' group. |
| `INIT2@0x2a2`..`0x306` | for ids 0 to 999: if `voice_name_colors[id]` < 0 and CVINIT's `G[0x42acd1 + id]` > 0, copy it and store it | A colour the shared profile left unset (INITCONFIG4's −1) takes CVINIT's once a table gives it one, the appends' settings included. |
| `INIT2@0x309`..`0x30e` | `G[0x7923d0]` = 1, SETWORLD | SETWORLD's rebuild of the world in play ("Building a world" below). |
| `INIT2@0x311`..`0x31e` | if `scene_over_map` `G[0x4fba]`: SETMAPTEX, SETADJOIN, DRAWZONEPOLY | On a load inside a scene played over the sea map, INIT2 redraws the map under it from the saved state. On a cold boot the cell is 0. |
| `INIT2@0x321` | `G[0x34f103]` = 1 | Set at the end of every boot and load, one cell above the prefix. No script reads it. |

### The appends' drivers (`$1$AUTORUN`, `$2$AUTORUN`, `$3$AUTORUN`)

Op `0x143` runs the AUTORUN of each mounted append, in selector order. sankai's install has three, so it runs
`$1$AUTORUN`, `$2$AUTORUN` and `$3$AUTORUN`. Each:

1. Calls its 41 fragments in INIT2's order (`@0x0`..`0x78`), with no test before any of them.
2. Puts its own scripts and pictures in its slot of the hook chains and lists (`$1$AUTORUN@0x7b`..`0xf3`,
   `$2$AUTORUN@0x7b`..`0xd0`, `$3$AUTORUN@0x7b`..`0xf3`, below).
3. Sets its bit of `installed_appends_mask` `G[0x7d1840]` (`bit-set (global-int 0x7d1840) 0x1`, `$1$AUTORUN@0xf8`;
   `0x2`, `$2$AUTORUN@0xd5`; `0x3`, `$3$AUTORUN@0xf8`). 205 scripts test the mask, the scenes at `@0x7e9`
   (`SC0000@0x7e9`), GAMESTART (`@0x6`..`0x69`), SAVE and GAMECLEAR. The cell lies above the prefix, so the drivers
   set it again on every boot and load.

Checked against the executed image, no fragment changes a cell an earlier layer wrote, and none writes below the
saved prefix. These fragments write nothing:

- `$1$`: AFINIT, SKINIT, MNINIT, RTINIT, ELINIT, DVINIT, RSINIT, BLINIT, RFINIT, DBINIT, OBINIT, ESINIT, DLINIT,
  OPINIT1, OPINIT2, SPINIT, MUINIT, TUINIT, TIINIT.
- `$2$`: SCINIT, AFINIT, SKINIT, MNINIT, RTINIT, CAINIT, STINIT, ELINIT, DVINIT, RSINIT, BLINIT, RFINIT, DBINIT, EBINIT,
  FOINIT, OBINIT, ESINIT, DLINIT, CVINIT, OPINIT1, OPINIT2, CGINIT, SPINIT, MUINIT, VIINIT, CIINIT, CFINIT, TUINIT,
  TIINIT.
- `$3$`: AFINIT, MNINIT, RTINIT, CAINIT, DVINIT, DUINIT, RUINIT, RSINIT, DBINIT, FOINIT, OBINIT, ESINIT, DLINIT, CVINIT,
  OPINIT1, OPINIT2, CGINIT, SPINIT, MUINIT, VIINIT, CIINIT, CFINIT, TUINIT, TIINIT.

`$2$FOINIT` and `$3$FOINIT` are byte copies of `$1$FOINIT` (78 steps) and only write its values again, so the image
records nothing for them.

### Hook chains

INIT2 and the appends fill arrays of 32 slots, one slot per layer: slot 0 is the base game's entry and slot n append
n's. A walker loops an index from 0 to 31 and runs every nonzero slot (`call-script (local-ptr …)`), so the order is
**base, `$1$`, `$2$`, `$3$`** (`SETADVFLAG@0x0`..`0x35` is the plain form). A chain of one script is `int[32]`; the
RUSESEEK chain holds two scripts a slot, `[32][2]`, read with `lookup-array-2d` (slot, stride 2, which script), so
`$1$RUSESEEK` and `$1$RUSEACT` are at `G[0x7d1ae4]`, `G[0x7d1ae5]`. The fragments' names are the call-script names of
the ids the drivers write (`$1$SCJUMP` is `0x10000f4`, `$2$SCJUMP` `0x200002a`, `$3$SCJUMP` `0x30000be`, and so on in
the drivers' order). Slot 2 has no SETSSBONUS, MAGICACT or RUSESEEK. A fragment of one instruction, a bare `exit`, is
an empty stub: in slot 1 `$1$SHINIT`, `$1$DDINIT`, `$1$TUMES`, `$1$SETSSBONUS`; in slot 2 every fragment but
`$2$SHINIT`, `$2$BTANINIT` and `$2$SCJUMP` (which holds only the dispatch and no rule); in slot 3 `$3$DDINIT`,
`$3$DCINIT`, `$3$TUMES`. The chains lie back to back, 0x20 apart, from `G[0x7d1882]` to `G[0x7d1b21]`.

| chain | slot 0 (`INIT2`) | slots 1 to 3 | walked by |
|---|---|---|---|
| `ready_chain_script_ids` `G[0x7d1882]` | READY (`@0x1a7`) | `$1$`, `$2$`, `$3$`READY (`@0xc1`) | `SETADVFLAG@0x1d`, before every SCJUMP walk (below) |
| `scjump_chain_script_ids` `G[0x7d18a2]` | SCJUMP (`@0x161`) | `$1$`, `$2$`, `$3$`SCJUMP (`@0x7b`) | MAP (31 sites, `MAP@0x4f6`, `@0x59c`, `@0x681`, `@0xced` …) and DEAL (`DEAL@0x46`), with the index `G[0x34f193]` ("SCJUMP" below) |
| `G[0x7d18c2]` | none | none | Every scene, with the index `G[0x34f12b]`, when the scene script is SC0000 (`SC0000@0x1503`); 6562 reads. No script writes a slot, so the walk runs nothing |
| `G[0x7d18e2]` | none | none | Every scene, with `G[0x34f12b]` (`SC0000@0x175e`); 20088 reads. No script writes a slot |
| `wrinit_chain_script_ids` `G[0x7d1902]` | WRINIT (`@0x166`) | `$n$`WRINIT (`@0x80`) | `SETWORLD@0x4b7`, `@0x535`, `MAP@0x16d3b`, `@0x16d84`, `DEBUGMAP@0x89`, `@0x138` |
| `zoinit_chain_script_ids` `G[0x7d1922]` | ZOINIT (`@0x16b`) | `$n$`ZOINIT (`@0x85`) | `SETZONE@0x61`, `DEBUGFIELD@0x27` |
| `moinit_chain_script_ids` `G[0x7d1942]` | MOINIT (`@0x170`) | `$n$`MOINIT (`@0x8a`) | `SETMOOR@0x75`, `@0xf8`, `DEBUGFIELD@0x5f` |
| `fiinit_chain_script_ids` `G[0x7d1962]` | FIINIT (`@0x175`) | `$n$`FIINIT (`@0x8f`) | `FIELD@0x6db`, `BRIEF@0x1e46`, `MAP@0x12fbd` |
| `fminit_chain_script_ids` `G[0x7d1982]` | FMINIT (`@0x17a`) | `$n$`FMINIT (`@0x94`) | `FIELD@0x713`, `BRIEF@0x1e5e`, `MAP@0x12fd5` |
| `shinit_chain_script_ids` `G[0x7d19a2]` | SHINIT (`@0x17f`) | `$n$`SHINIT (`@0x99`) | `DEAL@0xfe`, with the index `G[0x34f12b]`, before SHOP |
| `ddinit_chain_script_ids` `G[0x7d19c2]` | DDINIT (`@0x184`) | `$n$`DDINIT (`@0x9e`) | `SETDEED@0x4a` |
| `dcinit_chain_script_ids` `G[0x7d19e2]` | DCINIT (`@0x189`) | `$n$`DCINIT (`@0xa3`) | `SETDOCK@0x61` |
| `frinit_chain_script_ids` `G[0x7d1a02]` | FRINIT (`@0x18e`) | `$n$`FRINIT (`@0xa8`) | `SETFORCE@0x238`, `ADDUN@0x2f0`, `MAP@0x11e27`, `@0x121d5`, `@0x129bf`, `@0x12a81` |
| `evinit_chain_script_ids` `G[0x7d1a22]` | EVINIT (`@0x193`) | `$n$`EVINIT (`@0xad`) | `MAP@0xd318`, `@0x11d98` |
| `dpinit_chain_script_ids` `G[0x7d1a42]` | DPINIT (`@0x198`) | `$n$`DPINIT (`@0xb2`) | `MAP@0x12b18` |
| `btaninit_chain_script_ids` `G[0x7d1a62]` | BTANINIT (`@0x19d`) | `$n$`BTANINIT (`@0xb7`) | `DRAWEFFECT@0x14c` |
| `tumes_chain_script_ids` `G[0x7d1a82]` | TUMES (`@0x1a2`) | `$n$`TUMES (`@0xbc`) | `TUTORIAL@0x416`, until `G[0x605ba1]` is set (TUINIT below) |
| `setssbonus_chain_script_ids` `G[0x7d1aa2]` | SETSSBONUS (`@0x1ac`) | `$1$`, `$3$` (`@0xc6`) | `FIELD@0x2803` |
| `magicact_chain_script_ids` `G[0x7d1ac2]` | MAGICACT (`@0x1b1`) | `$1$`, `$3$` (`@0xcb`) | `EXECMAGIC@0x11ea` |
| `ruse_chain_script_ids` `G[0x7d1ae2]` `[32][2]` | RUSESEEK, RUSEACT (`@0x1b6`, `@0x1bb`) | `$1$`, `$3$` (`@0xd0`, `@0xd5`) | column 0 `RSRTN@0x1fb`, `RUSE@0x8e4`, `@0x9cc`; no script reads column 1, RUSEACT, by a base (`G[0x7d1ae3]` has no reference) |

The picture and script lists the drivers fill:

| list | slot 0 | slots 1 to 3 | read by |
|---|---|---|---|
| `title_append_pictures` `G[0x7d1842]` `int[32]` | none | `$1$`, `$2$`, `$3$`SO057.AGF (`$1$AUTORUN@0xdf`, `$2$AUTORUN@0xc6`, `$3$AUTORUN@0xdf`) | `TITLE@0x913`, `@0xab8`: slots 1 to 31, each set slot drawn on the title |
| `G[0x7d1862]` `int[32]` | SO038.AGF (`INIT2@0x265`) | `$1$`, `$2$`, `$3$`SO038.AGF (`@0xe9`, `@0xcb`, `@0xe4`) | `FIELD@0x7fc9`, `MAGICEDIT@0x1313`: each set slot loaded as texture 0x2a. Not decoded further |
| `world_geometry_script_ids` `G[0x791383 + 30 × slot + world]` `[32][30]` | WORLD01 … 06, 11 … 16 (`INIT2@0x229`..) | `$1$WORLD01`, `$1$WORLD21`; `$2$WORLD01`; `$3$WORLD26` … `$3$WORLD29` | `SETWORLD@0x497`, `@0x515`, by `current_world`, slot by slot, each slot followed by its WRINIT slot; `DEBUGMAP@0x50` |
| `cg_tab_sheets` `G[0x3696fc]` | SO040A … SO040L (tabs 0 to 11) | `$1$SO040A` at `G[0x369710]` (index 20, tab 21) | `CGMODE@0xa5e`, `@0xf10` (CGINIT below) |

`G[0x7d1841]` = `$1$SO058.AGF` (`$1$AUTORUN@0xda`) is a single cell: SETMAPTEX loads it as texture 0x94 when it is set
(`SETMAPTEX@0x6aa`..`0x6b8`) and FIELD as texture 0x50 (`FIELD@0x7b2c`..`0x7b3a`).

## Scenes and extras

### The mode loop and the scene pass (SYSTEM4)

Before each mode, SYSTEM4 takes the next queued scene (`SYSTEM4@0x2a5`..`0x45d`):

1. While `G[0x34617d]` is set, it runs the list `G[0x3461e2 + i]` (i below `G[0x346247]`, up to `G[0x346246]`) in mode
   3, with the cells `G[0x34617e + id]`, `G[0x797c9a + 4 × id + k]` and `G[0x797bd2 + id]`, then clears them and takes
   `system_next_mode` `G[0x1]`. These cells lie in DLINIT's range ("DLINIT" below).
2. Otherwise, while `scene_queue_index` `G[0x76cd]` is below `scene_queue_count` `G[0x76cc]`, it sets `system_mode`
   to 1 and `current_scene_id` `G[0x3f1d]` to `scene_queue[index]`, `G[0x4fbc + index]` (`@0x417`..`0x438`). At the
   end of the queue it clears both and takes `system_next_mode` if that is set (`@0x440`..`0x458`).

A scene pass (`SYSTEM4@0x46b`..`0x883`):

1. From the second queued scene on, when the scene's `scene_on_map_flags` cell differs from the previous queued
   scene's, it runs MAP first (`@0x46b`..`0x4f7`).
2. Unless `scene_run_mode` `G[0x7d1b22]` is set, `current_scene_script_id` `G[0x1394]` =
   `scene_script_ids[current_scene_id]` (`@0x4fa`..`0x50f`), SC0000 (0x7c) where that is 0 (`@0x514`..`0x522`).
3. With `scene_over_map` `G[0x4fba]` set it erases only `0x31128`..`0x493e0` (`@0x554`..`0x562`); otherwise it clears
   the retained objects. It runs SETCHARM (`@0x5eb`), sets the font, and calls the script (`@0x6dc`).
4. Back from it, it releases the sound channels (`@0x6ec`..`0x6f8`) and, unless `scene_run_mode`, `debug_map_active`
   `G[0x7d1b24]`, `debug_field_active` `G[0x7d1b23]` or `extras_room_active` `G[0x34f11b]` is set, sets
   `scene_seen_flags[current_scene_id]` for a number 0 to 9999 and stores it in the shared profile (`@0x7f4`..`0x85b`).
5. While the queue is not empty it moves the index on (`@0x85f`..`0x866`); otherwise `system_mode` takes
   `system_next_mode` if that is set (`@0x870`..`0x87e`).

`scene_over_map` is MAP's: `MAP@0x2c9c6` sets 1 when the first queued scene's on-map cell is set, `@0x2c9ce` 0
otherwise, and `MAP@0x12d4` and `TITLE@0x6f6` clear it. `current_scene_script_id` is also written by GAMESTART
(`@0x1e16`, 0x3e2a), SC0010 (`@0x147e`), SC0710, SC5710 and TITLE; NOVEL calls it (`NOVEL@0x223`). The run switches:

| cell | name | set by | what it changes |
|---|---|---|---|
| `G[0x7d1b22]` | `scene_run_mode` | 1 `TITLE@0x6ec`, the debug scene jump (script from the shared profile, `@0x6fb`..`0x707`); −1 `TITLE@0x717`, `@0x735` for scripts 0x3d17 and 0x3ecf (DEBUGADV, DEBUGADV2); −1 `HMODE@0xb1b` for a replay's setup, 0 at `HMODE@0xcd7` for its call | the pass keeps `current_scene_script_id` and marks nothing seen |
| `G[0x7d1b23]` | `debug_field_active` | `DEBUGFIELD@0x0`, `DEBUGFIELD2@0x0` | nothing marked seen |
| `G[0x7d1b24]` | `debug_map_active` | `DEBUGMAP@0x0` | DEAL and MAP skip the SCJUMP walk (`DEAL@0x1b`), nothing marked seen |
| `G[0x34f11b]` | `extras_room_active` | `ROOM@0x0` 1 | nothing marked seen |

### SCINIT (scenes)

Leader `G[0x351c14]`, capacity 10000. 602 scene ids are set, 0 to 5734: 570 by the base table (29 in 0xxx, 38 in 1xxx,
189 in 2xxx, 86 in 3xxx, 70 in 4xxx, 158 in 5xxx), 16 by `$1$SCINIT` (720 to 5725) and 16 by `$3$SCINIT` (730 to 5734);
`$2$SCINIT` is empty. Scene 0 is the prologue; the numbers run in sevens, one per main character (scenes 0 to 6 are
SC0000's prologues). One scene script holds several numbers: the base table names 139 scripts, `$1$SCINIT` four
(`$1$SC0720` …) and `$3$SCINIT` five (`$3$SC0730` …). No fragment writes an id of a layer before it.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x351c14]` | 1 |  | 602 | 124..50331732, 148 distinct | `scene_script_ids`: the script that plays the scene, a packed script id (124 is `SC0000.BIN`; an append's scenes carry its selector in the top byte, `$1$SC0720` is 0x1000001). The pass copies it into `current_scene_script_id` (`SYSTEM4@0x508`), its only reader |
| `G[0x354324]` | 1 |  | 602 | 1..6, 9 | `scene_offer_contexts`: the SCJUMP context whose rules offer the scene (below): 0xxx context 1, 1xxx 2, 2xxx 3, 3xxx 4, 4xxx 5, 5xxx 6, and six 2xxx scenes (2107, 2208, 2307, 2406, 2506, 2606) 9. Only SN0000 reads it, for scene 0, as `scjump_context_id` (`SN0000@0x5300`..`0x5311`) |
| `G[0x356a34]` | 1 |  | 0 |  | Not written, and no script reads it |
| `G[0x359144]` | 1 |  | 106 | 1 | `scene_on_map_flags`: 1 on a scene played over the sea map (99 base, 3 `$1$`, 4 `$3$`). MAP reads it at 34 sites with the queue (the first queued scene's, before `MAP@0x2c9c6`), and so does the pass (above) |

The arrays lie back to back, 10000 apart. The 30000 cells after the fourth, up to CGINIT's `G[0x362d84]`, are
neither written nor read. There is no title array: the titles are only the scene scripts' comments.

SCINIT writes 656 cells into the 570 base script cells (86 scenes are written twice; 36 of them get a different offer
context the second time) and 100 into 99 on-map cells; `$1$SCINIT` writes 28 into 16 (2 change context) and 8 into 3;
`$3$SCINIT` 120 into 16, with the same values, and 4 into 4. The last write stands.

The scene scripts branch on `current_scene_id`. Each branch sets the scene's played flag, then has a comment
`▼Gnnnn　　<title>` (`SC0000@0x1455`: プロローグ; `SC1000`: 海底の奥深く; `SC5000`: ゲームオーバー汎用). Only G0000 carries
a kind, 週送りＡＤＶイベント. Every SCINIT scene has a comment; 885 comments name a number SCINIT does not list. 16
SCINIT scenes are offered by no rule of any layer: 0, 1320, 1321, 2122, 2123, 2341, 2342, 3102, 3103, 3105, 3402, 3403,
3405, 3502, 3503, 3505 (scene 0 is SN0000's).

### SCJUMP (the scene dispatch)

`SCJUMP` is slot 0 of `scjump_chain_script_ids` (above). A walker sets `scjump_context_id` `G[0x3f1e]`, copies the
mode into `system_base_mode` `G[0x2]`, runs SETADVFLAG and, unless `debug_map_active`, walks the chain with the index
`G[0x34f193]`. SETADVFLAG walks the READY chain, then sets `scjump_queue_reset` `G[0x34f195]` to `0x7fffffff`,
`scene_queue_count` to 0 and clears `scjump_group_taken` `G[0x34f196]` … +9999 (`SETADVFLAG@0x0`..`0x42`).

| context | set and walked by |
|---|---|
| 1 | `MAP@0x63b` / `@0x681` |
| 2 | `MAP@0xca7` / `@0xced` |
| 3 | `MAP@0x556` / `@0x59c` |
| 4 | `MAP@0x7499` / `@0x74df` |
| 5 | `MAP@0x865f` / `@0x86a5` |
| 6 | `MAP@0x4b0` / `@0x4f6` |
| 7 | `DEAL@0x0` / `@0x46`, the shops |
| 8 | `MAP@0x692d` / `@0x6973` |
| 9 | `MAP@0x665e` / `@0x66a4` |

MAP sets most contexts at several sites (31 walks in all); the table names one site each. SCJUMP dispatches on the
context (`SCJUMP@0x0`..`0x7e`) to a block of rules that ends at `label_1fe24`. A rule is (`SCJUMP@0x81`..`0x126`):

```
if (tests && scjump_queue_reset >= 0) {
    if (scjump_queue_reset > 0) { scjump_queue_reset = 0; scene_queue_count = 0; clear scjump_group_taken }
    if (scene_queue_count < 10000 && scjump_group_taken[K] == 0) {
        if (K > 0) scjump_group_taken[K] = 1
        scene_queue[scene_queue_count++] = SCENE
    }
}
```

So every rule that holds queues its scene, in rule order, and the first rule that holds empties what an earlier walk
left. A group K > 0 takes only its first rule that holds (`SCJUMP@0x4d77`..`0x4de4`). SYSTEM4 then plays the queue
(above). DEAL, when the queue is not empty, sets `system_next_mode` to 5 and exits, so the scenes play before the shop;
otherwise it starts its music, clears the shop's arrays, walks the SHINIT chain and runs SHOP (`DEAL@0x61`..`0x146`).
MAP sets `system_next_mode` to 3 (`MAP@0x2c7fd`).

| layer | rules | by context (rules / scenes) |
|---|---|---|
| SCJUMP | 604 | 1: 35 / 35; 2: 36 / 36; 3: 180 / 180; 4: 65 / 48; 5: 70 / 70; 6: 190 / 157; 7: 15 / 15; 8: 1 / 1; 9: 12 / 12 |
| `$1$SCJUMP` | 26 | 1: 6; 2: 1; 4: 6; 5: 6; 6: 7 |
| `$2$SCJUMP` | 0 | the dispatch only |
| `$3$SCJUMP` | 120 | 1: 8; 2: 4; 4: 24; 6: 84 |

The groups: K 1 in four rules of context 2, K 2 in twelve and K 3 in six of context 3, K 4 in four of context 6; the
other 578 base rules have K 0. The base rules make 4616 tests, 2048 of them on played flags; `$1$SCJUMP`'s 130 (35),
`$3$SCJUMP`'s 751 (160). The cells tested most are the player's force `G[0xb19a]` (555), `G[0x346161]` and `G[0x346162]`
(385 each, BtForce[0] and [1] in MAP's debug output), `G[0x1feefb]` (243), `G[0x346160]` (189), `current_world` (86),
`G[0x34624a]` (74), `G[0x9df0]` (65) and `G[0x10808]` (52, MoorNo); the battle's cells are described under "The world"
below. 535 base rules require played cell 7103 `G[0x2f78]` ≠ 1 (below).

Most scenes are offered in the context their cell gives. The exceptions: context 1 offers 3121 … 3621 (cell 4) and 5001
(cell 6); context 3 offers 3513 (cell 4); context 7 offers 15 scenes of cell 4, the shop scenes; context 8 offers 3116
(cell 4); context 9 offers six scenes of cell 4.

### The played and seen flags

- `scene_played_flags` `G[0x13b9 + number]`, int[10000], below the prefix: each scene's branch sets its cell as it
  starts (`SC0000@0x144b` sets `G[0x13b9]` for scene 0, `@0x14a5` `G[0x13ba]` for 1). Read by SCJUMP (2048 base tests)
  and by ADDITEM, DOCK, GAMESTART, MAP, READY, RUSE, SENSEEVIL, SETDEED, SETDUEL, SETMOOR, SETREEF, SETREIN, SETRUIN and
  SHOP by the base. Cell 7103, `G[0x2f78]`, is no scene's: the extra-mode scenes set it at their start (`SC0710@0x145e`,
  after `▼G0711　　エクストラモード珊海王編`; `SC0710@0x2500`, `$1$SC0720`, `$3$SC0730`, SN0718), and 535 SCJUMP rules require it ≠ 1,
  so the story's scenes are not offered in an extra mode.
- `scene_seen_flags` `G[0x346e06 + number]`, int[10000], below the prefix and kept in the shared profile: set after a
  scene by the pass (above) and by the scene script itself (`SC0000@0x13a0`..`0x13b3`), by NOVEL (`@0x38f`) and HMODE
  (`@0xe54`). 391 reads in 158 scripts: the scenes (SC5710 18), GAMESTART (`@0xa66`, `@0x157c`), INFO (`@0xc6`,
  `@0x17a`), INFOCH and INFOVO.

### The extras room

`ROOM` sets `extras_room_active` (`ROOM@0x0`) and runs SETMEMOIR, which builds the three rooms' lists from the tables
below and the engine's record of what has been shown (`is-catalog-resource-unlocked`): no flag bank holds a CG, a
replay or a track. `ROOM@0x8fc` draws `cg_seen_percent`.

### CGINIT (the CG gallery)

Leader `G[0x362d84]`, capacity 3000, stride 3: an entry's first cell is its CG picture. 1120 entries, ids 1 to 1120:
1108 base, 12 from `$1$CGINIT` (1109 to 1120, tab 21: `cg_tab_sheets` 20, the tab − 1); `$2$CGINIT` and `$3$CGINIT`
are empty.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x362d84]` | 3 | 0..2 | 1120 | `EV…`, `EVT…`, `EVM…` | `cg_gallery_pictures`: column 0 the CG, column 1 its thumbnail, column 2 (626 entries) the picture SAVE and SC0010 put in a slot's thumbnail when that CG is on screen, as texture 0x2a (`SAVE@0xfee`..`0x102b`, `SC0010@0x7ae7`..`0x7b24`: ids below 3000, column 0 against `G[0x9de8]`) |
| `G[0x3650ac]` | 1 |  | 1120 | 1..12, 21 | `cg_gallery_tabs`: the tab, 51 to 132 entries each, 21 for `$1$` |
| `G[0x365c64]` | 1 |  | 1120 | 1..12 | `cg_gallery_pages`: the page within the tab |
| `G[0x36681c]` | 1 |  | 1120 | 1..26 | `cg_gallery_slots`: the place on the page |
| `G[0x3673d4]` | 1 |  | 2 | 320 | `cg_view_offset_x` (ids 3 and 4), read by CGVIEWER by the entry id (`CGVIEWER@0x1967`..`0x1ac7`) |
| `G[0x367f8c]` | 1 |  | 2 | 810 | `cg_view_offset_y` (ids 3 and 4), same reader |
| `G[0x368b44]` | 1 |  | 0 |  | `cg_gallery_alt_unlocks`: not written; SETMEMOIR reads it (`SETMEMOIR@0xc6`) |

The arrays lie back to back, 3000 apart, and SETMEMOIR's lists follow: `cg_tab_sheets` `G[0x3696fc + tab − 1]` (int[40],
read by `CGMODE@0xa5e`, `@0xf10`), `cg_seen_percent` `G[0x369724]` (CGMODE `@0xdf0`, ROOM `@0x8fc`), `cg_seen_count`
`G[0x369725]`, `cg_entry_count` `G[0x369726]`, then `cg_gallery_grid` `G[0x369727 + 1200 × (tab − 1) + 100 × (page − 1)
+ slot − 1]` (the id, or −1), `cg_page_seen_counts` `G[0x3752a7 + 12 × (tab − 1) + page − 1]` and `cg_page_entry_counts`
`G[0x375487 + …]`. SETMEMOIR walks ids 1 to 2999 (`SETMEMOIR@0x0`..`0x173`). CGMODE and CGVIEWER keep the tab and page
open in `G[0x375667]`, `G[0x375668]` (`CGMODE@0x878`, `@0x884`).

### SPINIT (scene replays)

Leader `G[0x375669]`, capacity 360, group 9: an entry is `9 × page + slot`, 40 pages of 9 (`HMODE@0x870`..`0x892`,
`SETMEMOIR@0x17a`..`0x22a`). 48 entries, base only: pages 0 to 5 and the two movies, 270 and 271 (page 30).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x375669]` | 1 |  | 48 | `SP2126.BIN` …, `OP.MPG`, `ED.MPG` | `replay_entries`: what the entry plays, a replay script or a movie (`HMODE@0x9b7`, `@0xcdc`, `@0xf36`) |
| `G[0x3757d1]` | 1 |  | 48 | 1, 2 (2 × 46, 1 × 2) | `replay_kinds`: 1 plays it as a movie (`HMODE@0x892`..`0x8ab`, `label_ef3`, `play-modal-movie-to-surface` `@0xf41`), 2 runs it as a scene (`label_a9c`, `call-script` `@0xce7`, with `scene_run_mode` −1 for the setup and 0 for the call) |

`replay_page_sheets` `G[0x375939 + page]` (int[40]) holds the pages' pictures: HMODE offers a page for each one set
(`HMODE@0x956`..`0x985`). SETMEMOIR sets `replay_seen_flags` `G[0x375964 + entry]` for each entry the catalog marks
seen and counts them in `replay_seen_count` `G[0x375962]`, all in `replay_entry_count` `G[0x375963]`, and
`replay_seen_percent` `G[0x375961]`; HMODE offers a slot only when its flag is set (`HMODE@0x870`..`0x889`).

### MUINIT (the music room)

Leader `G[0x375acc]`, capacity 100. 31 tracks, ids 1 to 31, base only.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x375acc]` | 1 |  | 31 | 1..4385 | `music_unlock_resources`: what the catalog must mark seen for the track (`SETMEMOIR@0x262`..`0x277`): the track's `BGMnnn.OGG`, or the script that plays the song (`OP.BIN` for track 2, `ED.BIN` for 31) |
| `G[0x375b30]` | 1 |  | 31 | 2..42 | `music_bgm_numbers`: the BGM number `play-bgm` plays (`MMODE@0xa06`, `@0xa78`, `@0xb41`, `@0xc21`) |
| `GS[0x2cbb]` | 1 |  | 31 | 『desire hexagram』 / 『心は大海原の流れと共に』 / 『exceed way』 | `music_titles`: the title. No script reads it by a base |

SETMEMOIR lists the unlocked tracks in `music_unlocked_tracks` `G[0x375ba1 + k]` (the track id, or 0 for a locked one,
in id order) and counts them in `music_unlocked_count` `G[0x375b9f]`, all in `music_track_count` `G[0x375ba0]`, and
`music_unlocked_percent` `G[0x375b9e]` (`SETMEMOIR@0x231`..`0x2ae`). `music_page_sheets` `G[0x375b94 + page]` (int[10])
holds the pages' pictures, SO042A and SO042B (`MMODE@0xd26`, `@0x11d5`). The titles end right before OPINIT1's names,
`GS[0x2d1f]`.

### OPINIT1 and OPINIT2 (the options screen's items)

OPINIT1 describes the items CONFIG1 and CONFIGCV list: an item is `100 × page + item` in the stride-100 arrays and `200
× page + item` in the stride-200 arrays (`lookup-array-2d … 0x64` and `… 0xc8`, `CONFIG1@0x1130`, `@0x12d5`). Leader
`G[0x375c0a]`, capacity 4000, group 100: 40 pages of 100. 57 items on pages 1 to 4, 6 to 13 and 31, base only. CONFIG1
loops pages 1 to 39 and items 1 to 99, keeps the items whose tab matches the open tab `G[0x375c08]` + 1, and sorts them
by `option_page_orders[page]` × 65536 + the item's sort code (`CONFIG1@0x10ea`..`0x1199`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x375c0a]` | 1 | | 57 | 1..5 | `option_item_tabs`: the tab the item shows on: 1 pages 1 to 4 (21 items), 2 pages 6 to 9 (22), 3 pages 10 to 12 (8), 4 page 31 (4, CONFIGCV's character items), 5 page 13 (2) |
| `G[0x376baa]` | 1 | | 57 | 1..70 | `option_item_sort_codes`: the item's order on its page |
| `GS[0x2d1f]` | 1 | | 57 | ウィンドウ表示 / オートセーブの実行 / 戦闘ＦＰＳ | `option_item_names` (`CONFIG1@0x2c5f`, `CONFIGCV@0xd1f`) |
| `GS[0x3cbf]` | 2 | 0..1 | 57 | ゲーム画面の表示方式を変更 / ＯＦＦでフルスクリーン表示 | `option_item_descriptions`: two help lines, keyed `200 × page + 2 × item + line` (`CONFIG1@0x323e`, `@0x3260`) |
| `G[0x377b4a]` | stride 200 | | 53 | 1..6 | `option_item_controls`: the control: 5 an ON/OFF switch (33 items), 1 a slider (11), 2 the master volume (1), 3 a volume (3), 4 a font choice (4), 6 a choice of two (戦闘ＦＰＳ); page 31 writes none (19 reads in CONFIG1) |
| `G[0x379a8a]` | stride 200 | | 19 | 1..4 | `option_item_gauge_styles`: the slider's picture row, (style − 1) × 16 (`CONFIG1@0x27a8`..`0x2815`, `CONFIGCV@0xc66`) |
| `G[0x37b9ca]` | stride 200 | | 0 | | `option_item_minimums`: not written, so 0; a slider stops there (`CONFIG1@0xe18`) |
| `G[0x37d90a]` | stride 200 | | 19 | 100..10000 | `option_item_maximums`: 100, 255, 1000, 10000; a slider stops there (`CONFIG1@0xe90`) |
| `G[0x37f84a]` | stride 200 | | 19 | 1..100 | `option_item_steps`: the step, the value kept a multiple of it (`CONFIG1@0xe39`..`0xe56`, `@0xeaa`..`0xed9`) |
| `G[0x38178a]` | per page | | 13 | 10..130 | `option_page_orders`: OPINIT2's, the page's order: 10 × page for pages 1 to 13, except page 7, 91, which puts it after page 9 (`OPINIT2@0x0`..`0x3c`); page 31 has none (`CONFIG1@0x115e`) |

The arrays lie back to back: 4000 cells for each stride-100 array, 8000 for each stride-200 one, then 40 for
`option_page_orders`, which ends right before VIINIT's first array; `option_item_descriptions` ends right before
VIINIT's strings. The pages: 1 the game (ウィンドウ表示 … 本編チュートリアル再表示), 2 the battle, 3 the effects, 4 the
confirmations, 6 the text, 7 the auto mode's times, 8 the fonts and the text effects, 9 the message window, 10 the
volumes, 11 and 12 the voices and background sounds, 13 the effect skips, 31 a character's colour and voice volume.
Which cell each item changes is INITCONFIG's table above (`CONFIG1@0x175b`..`0x1b23`). The open tab `G[0x375c08]` and
`G[0x375c09]` lie two cells before the first array and are CONFIG's own (`CONFIG@0xac`, `CONFIG1@0xcd8`).

### TUINIT (the tutorials' text boxes)

Leader `G[0x429b1c]`, capacity 1000. 45 tutorials, ids 1 to 45, base only.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x429b1c]` | 1 |  | 45 | 176..476 (200 × 22) | `tutorial_box_x`: the text box's x (`TUTORIAL@0x41`) |
| `G[0x429f04]` | 1 |  | 45 | 50..566 (50 × 22) | `tutorial_box_y`: its y (`TUTORIAL@0x4d`); TUTORIAL lays out text layout 9 at it, 452 × 102 (`TUTORIAL@0x41`..`0x59`) |

A screen sets `tutorial_current` `G[0x605b9f]` to the tutorial and runs TUTORIAL (MAP at many sites, `MAP@0xf14` 12,
`@0xfb9` 26, `@0x105e` 37; FIELD, BRIEF, DOCK, LEGEDIT, MAGICEDIT, RUSE, SHOP). TUTORIAL shows nothing when the
tutorial's `tutorial_shown_flags` `G[0x34c586 + id]` is set (`TUTORIAL@0x2d`..`0x40`). While `tutorial_repeat_off` is 1
and STINIT's `G[0x42a3d5 + G[0x9df0]]` is set, it first loads that flag from the shared profile
(`TUTORIAL@0x0`..`0x2a`), so a tutorial shown in another game is skipped as well. The text is not a table: TUTORIAL
walks `tumes_chain_script_ids` (`TUTORIAL@0x3fa`..`0x42b`), and TUMES writes the page by `tutorial_current` and the page
counter `G[0x605ba0]` (`TUMES@0x0`, `@0xe`, `@0x1de` …); the walk stops when `G[0x605ba1]` is set. At the end TUTORIAL
sets the tutorial's shown flag and stores it (`TUTORIAL@0x846`..`0x859`). The flags lie below the prefix, so a save
carries them too; their extent past id 45 is not read. The two arrays lie right after TIINIT's pictures, 1000 apart; the
cells after them, from `G[0x42a2ec]` (`GAMESTART@0x64a`), lie in STINIT's range, which it writes from `G[0x42a304]`.

### TIINIT (the tips)

Leader `G[0x42934c]`, capacity 1000. 64 tips, ids 1 to 64, base only.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x42934c]` | 1 |  | 64 | 10..800 | `tip_sort_keys`: INFOTU sorts the tips by it (`sort-indices-by-key-sum … 0x3e8`, `INFOTU@0x910`) |
| `G[0x429734]` | 1 |  | 64 | `TI001.AGF` … `TI062.AGF` | `tip_pictures`: the tip's picture (`INFOTU@0xd51`, `@0xd5f`); tip 64 reuses TI001 |
| `GS[0xe4b7]` | 1 |  | 64 | 【全体】　ゲームの流れ / 【戦闘】　陣形 / 【周回】　引継ぎ | `tip_titles`: the title, with its section (`INFOTU@0x942`, `@0xc6b`; `INFO@0x5b3`) |
| `GS[0xe89f]` | 6 | 0..5 | 64 | | `tip_lines`: six text lines (`INFOTU@0xfac`, `lookup-array-2d … 0x6`) |

The string arrays end right before CNINIT's first string, `GS[0x10010]` (id 1 of `GS[0x1000f]`).

### What is saved

The prefix keeps the integer globals below `0x34f102` and the string globals below `0x3f0`.

- **Every boot table lies above it.** In the executed image no boot script, base or fragment, writes an integer below
  `0x34f102` (the lowest is SCINIT's `G[0x351c14]`) or a string below `0x3f0` (the lowest is MUINIT's `GS[0x2cbc]`).
  INIT2 runs after the restore on a load (SYSTEM4 step 7), so each table is rebuilt from the scripts at every boot and
  every load, and a change to a table reaches old saves.
- **Saved and kept in the shared profile** (the options): every INITCONFIG cell, the fonts `GS[0x3ea]` … `GS[0x3ed]`,
  `options_stored`, `G[0x13b0]` … +8 (LOADCHARM). A save keeps them, but a load reloads them from the profile before
  INIT2, so the profile's values win. INIT2's colour loop writes `voice_name_colors` after the load, only where a cell
  is −1.
- **Saved and kept in the shared profile, outside the options:** `scene_seen_flags` and `tutorial_shown_flags`; the
  save slots' captions `GS[0x0 + slot]` (`SAVE@0x1198`). A save keeps them as well.
- **Saved:** `system_mode`, `system_next_mode`, `system_base_mode`, `current_scene_id`, `scjump_context_id`,
  `current_scene_script_id`, `scene_queue` and its count and index, `scene_over_map`, `scene_played_flags` (the extra
  mode's cell 7103 among them), INIT's cells (`current_world`, the player's force, the forces in play) and INITGAME's,
  and `joystick_buttons` (rewritten on every root run).
- **Not saved, rebuilt at boot:** the hook chains, the picture and script lists, `installed_appends_mask`,
  `sound_channels`, `scene_graphic_element_numbers`, the quad, the gauge positions, INIT2's names and constants,
  `G[0x34f103]`; the SCJUMP state `scjump_queue_reset` and `scjump_group_taken` (SETADVFLAG sets both before a walk);
  the lists SETMEMOIR builds (`cg_gallery_grid` and the counts, `replay_seen_flags`, `music_unlocked_tracks`); the run
  switches `scene_run_mode`, `debug_field_active`, `debug_map_active`, `extras_room_active`; the text colours and render
  mode CHECKCONFIG sets. What the rooms show rests on the engine's record of shown resources, not on a global.
- **No consumer of these tables copies a field below the prefix,** except the scene pass: `scene_script_ids` into
  `current_scene_script_id` and, through SCJUMP, scene numbers into `scene_queue`. A save made in the middle of a queue
  plays the rest of it with the script ids of the build that loads it.

## People: characters, classes, voices, the books, personalities, ships and map events

Ten boot tables, read for 珊海王の円環 (sankai, AGE 4.48I) from its listings and executed boot image. INIT2 calls them
in this order: CHINIT `INIT2@0xe9`, CNINIT `@0xec`, CLINIT `@0xef`, MNINIT `@0xf8`, CAINIT `@0x101`, SBINIT `@0x10d`,
CVINIT `@0x13d`, VIINIT `@0x14f`, CIINIT `@0x152` and CFINIT `@0x155`. Two of them are not about people: SBINIT holds
the ship types and CAINIT the world map's turn events; both are covered here because the grouping placed them here.

The image is the base script, then `$1$`, `$2$` and `$3$`, later writes winning. Checked against it, no fragment
writes a cell a layer before it wrote; every fragment only adds records:

- `$1$` adds character 41 魔神アムドシアス (CHINIT, CNINIT, CVINIT setting 24, CIINIT and CFINIT), 10 classes, 4
  glossary entries, a ship type and event 31 『珍獣の手助け』.
- `$2$` adds character 42 ＢｕｇＢｕｇ商人 and the three ids 914..916, 9 classes and a ship type. `$2$CHINIT` writes
  914..916 three times over (Ｂｕｇ月刊…, Ｂｕｇ増刊…, Ｂｕｇ攻略…); the third set stands (`$2$CHINIT@0x69`..`0x91`).
- `$3$` adds characters 40 and 43..48 (神殺しセリカ・シルフィル and others), 24 classes and 21 ship types.
- `$2$CAINIT` and `$3$CAINIT` are a bare `exit`; MNINIT has no fragment that writes.

| table | records | ids | capacity | leader | `$1$` adds | `$2$` adds | `$3$` adds |
|---|---|---|---|---|---|---|---|
| CHINIT (characters) | 197 ids, 161 named | 1..921 | 1000 | `GS[0x12b07]` | 8 names | 4 ids (42, 914..916) | 8 names |
| CNINIT (speakers' names and voices) | 78 (69 + 1 + 1 + 7) | 1..126 | 1000 | `GS[0x1000f]` | 41 | 42 | 40, 43..48 |
| CLINIT (classes) | 225 (182 + 10 + 9 + 24) | 11..9998 | 10000 | `GS[0x12eef]` | 10 | 9 | 24 |
| CVINIT (voice settings) | 25 (24 + 1) | 0..24 | 1000 | `G[0x42acd1]` | setting 24, character 41's setting | none | none |
| CIINIT (人物 profiles) | 35 (34 + 1) | 1..61 | 1000 | `G[0x38ac23]` | 41 | none | none |
| CFINIT (character forms) | 35 characters | 1..61 | 1000 | `GS[0x9697]`, 20 per id | 41's forms | none | none |
| VIINIT (the glossary) | 90 (86 + 4) | 1..107 | 1000 | `G[0x3817b2]` | 4 | none | none |
| MNINIT (personalities) | 14 | 1..99 | 100 | `GS[0x16a4f]` | none | none | none |
| SBINIT (ship types) | 85 (62 + 1 + 1 + 21) | 1..96 | 100 | `GS[0x18703]` | 1 | 1 | 21 |
| CAINIT (world map events) | 74 (73 + 1) | 1..806 | 1000 | `GS[0x16e9b]` | event 31 | none | none |

Every array of these tables lies above the saved prefix (`G[0x34f102]`, `GS[0x3f0]`), so none of it is saved; INIT2
writes them again at every boot and load. What a save keeps of them is listed in "What is saved".

### Where the arrays lie

- **Integers, capacity 1000, VIINIT to CFINIT.** VIINIT `G[0x3817b2]` to `G[0x38ac21]`, then the 人物 book's
  character argument `G[0x38ac22]` (FIGVIEWER's; `INFOCH@0xaf8`), CIINIT `G[0x38ac23]` to `G[0x391d6a]`, the form
  argument `G[0x391d6b]` (`INFOCH@0xafd`), and CFINIT `G[0x391d6c]` to `G[0x42934c]`. Each argument cell shifts the
  grid by one: VIINIT is 082 modulo 1000, CIINIT 083, CFINIT 084. TIINIT, TUINIT and STINIT follow (`G[0x42934d]`..).
- **Integers, capacity 1000, CNINIT, CVINIT and CHINIT.** CNINIT's pictures `G[0x42a501][2]`, CVINIT's colours
  `G[0x42acd1]` (617 modulo 1000), the three voice work cells `G[0x42b0b9]`..`G[0x42b0bb]`, CNINIT's voice character
  `G[0x42b0bc]` (620), CVINIT's other arrays `G[0x42b4a4]` to `G[0x42cc13]`, then 1000 cells no script writes or reads
  (`G[0x42cc14]`..`G[0x42cffb]`) and one cell `G[0x42cffc]` not checked. CHINIT `G[0x42cffd]` and `G[0x42d3e5]` (621),
  CLINIT's argument `G[0x42d7cd]`, and CLINIT from `G[0x42d7ce]` (622).
- **Integers, capacity 10000.** CLINIT `G[0x42d7ce]` to `G[0x50e18d]`; SETCC's arguments and results follow
  (`G[0x50e18e]`..`G[0x50e195]`).
- **Integers, capacity 100.** MNINIT's argument `G[0x515f63]` (FIELD's), then MNINIT `G[0x515f64]` to `G[0x516893]`.
  SBINIT `G[0x78f122]` to `G[0x7909bd]`, with 100 cells nothing writes at `G[0x78f186]`.
- **Integers, capacity 1000, CAINIT.** The event argument `G[0x5f5353]`, then `G[0x5f5354]` to `G[0x601e73]` (252
  modulo 1000). Four of its arrays have no write in any layer but are read: `G[0x5f5b24]`, `G[0x5fa944]`, `G[0x5fad2c]`
  and `G[0x6012bc]`.
- **Strings.** VIINIT `GS[0x5bff]`, CIINIT `GS[0x7757]`, CFINIT `GS[0x9697]` (551 modulo 1000), TIINIT from
  `GS[0xe4b8]`. CNINIT `GS[0x1000f]`, CVINIT `GS[0x11b67]`, CHINIT `GS[0x12b07]` and CLINIT `GS[0x12eef]` (also 551);
  CLINIT's names end where SKINIT's skill names start, `GS[0x155ff]`. MNINIT `GS[0x16a4f]`, CAINIT `GS[0x16e9b]` to
  `GS[0x17e3a]`, then AFINIT's lists `GS[0x17e3b]`..; SBINIT `GS[0x18703]`.

With the trial leaders alone, CHINIT, CNINIT, MNINIT and SBINIT lay out with 0 cells outside their arrays. Six need
declared arrays (`people-leaders.txt`):

- **CLINIT:** the voice array `G[0x4dfb5e]`, written from column 3 on, falls into two pieces off the grid (strides 16
  and 15) and leaves 105 cells outside.
- **CVINIT:** the character-keyed `G[0x42b4a4]` is found off the grid at `G[0x42b4a1]`.
- **CIINIT:** the line conditions `G[0x38cb63]` are read at stride 20, with a piece off the grid at stride 15.
- **CFINIT:** the y offsets `G[0x3a07cc]` (stride 15) and the 500-cell gallery `G[0x3aa40c]` (two pieces, strides 300
  and 200) fall off the grid and leave 39 cells outside.
- **VIINIT:** the 36-cell conditions `G[0x381b9a]` are read at stride 24, with three pieces off the grid.
- **CAINIT:** `G[0x5fa55c]` is found off the grid at stride 16, and two cells of `G[0x5fa174]` (ids 701, 702) are left
  outside. Its leader is the title, written before the order (`CAINIT@0x0`, `@0x5`); with the order as leader the
  tool reports 2 writes ahead of a record.

With them, every table lays out with 0 cells outside its arrays and no write ahead of a record.

### CHINIT (characters)

Leader `GS[0x12b07]`, capacity 1000. The record is the character id, which CNINIT, CLINIT's character and the ADV
speaker share: 1 アリツ, 2 ソーニャ, 3 アニエス … the story people, 50..126 mostly nameless (sort key and sex only),
then from 220 the monster and troop kinds (リザードモール, 水兵 …) up to 921. `CHINIT@0x0` writes character 1's name,
then its sort key (`@0x5`) and sex (`@0xa`). 36 ids have no name and start with the sort key (50, 52, 56, 57, 60, 61,
81..87, 101..121, 125, 126).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x12b07]` | 1 |  | 161 | アリツ / ソーニャ / アニエス | The name. MAP reports a fleet's fall with its leader's name, the leader `G[0x7816c3]` being FBINIT's (`MAP@0x26b42`, `@0x26bb1`); MATTER draws it (`MATTER@0x1ba4`, `@0x1f93`). |
| `G[0x42cffd]` | 1 |  | 197 | 10..9210 | The sort key. MATTER sorts kind 2 (fleets) by their leader's key (`MATTER@0x1055`). |
| `G[0x42d3e5]` | 1 |  | 197 | 1×65, 2×73, 3×59 | The sex: 1 male, 2 female, 3 neither (the generic voice settings' names). A speaker with no voice setting speaks with setting 1, 2 or 3 by it (`SC2100@0x184a`..`0x18ad`). SETUN copies the class character's sex into the unit `G[0x79f728]` (`SETUN@0x2d9`); FIELD reads it (`FIELD@0x1e5c`), and TUMES 178 times. |

### CNINIT (speakers' names and voices)

Leader `GS[0x1000f]`, capacity 1000, keyed by the same character id. `CNINIT@0x0` writes character 1's full name,
then name form 0 (`@0x5`), its two pictures (`@0xa`, `@0xf`) and its voice character (`@0x14`). The ids are
1..61, 81..87 and 101..126.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x1000f]` | 1 |  | 78 | アリツ・グラナドス / 魔術師ソーニャ / 天使アニエス | The full name, shown on the name plate in name form 0 while option bit `G[0xa9c9] & 1` is set (`CONFIG@0x65d`..`0x686`; `HISTORY@0x1b51`). |
| `GS[0x103f7]` | 6 | 0..1 | 78 | アリツ / ソーニャ / アニエス; 魔鎌 / 危険種 | The name forms 0..5. Form 0 is the short name; form 1 is on 10 records. The name plate shows `GS[0x103f7][speaker][form]` (`CONFIG@0x6b1`; `HISTORY@0x1b7c`). |
| `G[0x42a501]` | 2 | 0..1 | 46 | pictures CF001A / CF001B … | Two pictures of the speaker for the text history: column 0 for a line in name form 0, column 1 for any other form, drawn 0xcc × 0xa4 beside the entry (`HISTORY@0x1acf`..`0x1b1d`). Nothing else reads them. |
| `G[0x42b0bc]` | 1 |  | 40 | 1..50 | The character whose voice the speaker has: its own id for most, the person for another appearance (8 → 7, 14 → 13, 34 → 21, 81..87 → 2, 3, 4, 6, 6, 18, 19; `CNINIT@0xc3`). The page reads the voice setting through it (`SC2100@0x1856`..`0x1879`). 221 scripts read it, all for the voice. |

The name plate, the history and 187 scenes read the names; CHINIT's `GS[0x12b07]` is a separate, shorter name used
by the strategy screens.

### CVINIT (voice settings)

Leader `G[0x42acd1]`, capacity 1000. The record is the voice setting: 0 ナレーション, 1 一般男性, 2 一般女性, 3 一般その他,
then 4 アリツ … 23 ブラックナス and, from `$1$CVINIT`, 24 アムドシアス. `CVINIT@0x0` writes setting 0's colour first,
then its order (`@0x5`), labels (`@0xa`, `@0xf`), sample voice (`@0x14`) and pictures (`@0x19`, `@0x1e`). From
setting 4 it also writes the setting's character and the character's setting (`CVINIT@0xb4`, `@0xb9`: setting 4 ↔
character 1). That second array is keyed by character id; it belongs to the character table and is declared with
`arrays=`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x42acd1]` | 1 |  | 25 | 0xffffff for 0..3, colours | The default name colour. INITCONFIG4 copies it into `G[0xadb2]`, −1 where it is 0, and stores it in the shared profile (`INITCONFIG4@0x3d`..`0x76`); INIT2 fills a −1 again where CVINIT has a colour (`INIT2@0x2bf`..`0x303`); CONFIGCV resets a setting to it (`CONFIGCV@0x5b8`..`0x5c6`). |
| `G[0x42b4a4]` | 1 |  | 21 | 4..24 | Keyed by character id 1..50 (and 41): the character's voice setting, 0 for none. The page reads it through CNINIT's voice character (`SC2100@0x185d`). |
| `G[0x42b88c]` | 1 |  | 21 | 1..50 | The setting's character. The 設定 voice page reads its heard flag `G[0x346a1e]` and shows column 0 of the labels and pictures once it is set, column 1 before (`CONFIG2@0xf8f`..`0xfc3`; `CONFIGCV@0x7c6`). |
| `G[0x42bc74]` | 1 |  | 25 | 40..1000 | The voice page's order: 1000 narration, 980, 990 and 991 the generic voices, 40, 50 … the characters (`CONFIG2@0xf38`, sort-indices-by-key-sum). |
| `G[0x42c05c]` | 1 |  | 25 | voice clips (GAU0071.OGG …) | The sample voice the voice page plays (`CONFIG2@0xef7`; `CONFIGCV@0x605`). |
| `G[0x42c444]` | 2 | 0..1 | 25 | pictures CV0000A / CV0000B … | Two pictures, chosen as the labels are. The page lists only settings with a column-0 picture (`CONFIG2@0xf6a`) and draws the chosen one (`CONFIG2@0x12d1`..`0x12ea`; `CONFIGCV@0x9e6`). |
| `GS[0x11b67]` | 3 | 0..2 | 25 | ナレーション / 一般男性 / 一般女性 | Column 0 the name, column 1 the epithet shown before the character is heard (e.g. 祭り上げられた見習い海賊; 21 settings), column 2 the voice actor, ？？？？ for the generic settings (`CONFIG2@0x14f1`, `@0x189b` after 「ＣＶ：」; `CONFIGCV@0xb42`). |
| `GS[0x1271f]` | 1 |  | 3 | descriptions | Settings 1..3 only: what the generic voice covers (male, female and sexless mob characters), drawn under the actor (`CONFIG2@0x18af`). |

Ids above 0xffffff carry an append's layer in the high byte: 0x1000000 is `$1$`, 0x2000000 `$2$`, 0x3000000 `$3$`.
CNINIT's, CFINIT's, CLINIT's and SBINIT's picture and voice ids are written the same way.

### The ADV page's speaker cells

Each spoken line runs the same code, which the scenes carry inline; SC0000's template is at `SC0000@0x171b`..`0x1910`
with its subroutines `label_186e8`, `label_1872d` and `label_18c59`, and a scene's copy at `SC2100@0x1771`..`0x1967`:

1. **Speaker, name form and face.** The scene sets the speaker `G[0x3f18]` (a character id), the name form `G[0x3f1b]`
   and the face `G[0x34f118]`, a CA picture (0x27e is CA001AB). A narration line sets the speaker to −1
   (`SC2100@0x1515`).
2. **The hook chains.** While the face is unchanged, the page walks the chain `G[0x7d18e2]`, slot counter
   `G[0x34f12b]` below 0x20; scene character pictures walk `G[0x7d18c2]` the same way, layers 2..10 by `G[0x34f12f]`
   (`SC2100@0x1458`..`0x14c4`). About 185 scripts walk the two chains, and no script writes either: no table fills
   them in this game, unlike 神のラプソディ's CSINIT and CAINIT.
3. **The face.** `label_186e8` shows it on element 0xd and keeps it in `G[0x3f1c]`; a negative face, or
   `G[0x1398] = 1`, releases it (`label_1883f`).
4. **The name plate.** CONFIG builds the name into `GS[0x3f0]`, the first string above the saved prefix, with its
   length in `G[0x3f1a]`, font 0x1c, and shows it in text box 2 (`CONFIG@0x65d`..`0x6dc`; SC0000's `label_18c59` is the
   same): the full name `GS[0x1000f][speaker]` when option bit `G[0xa9c9] & 1` is set and the form is 0; else form
   0..5 `GS[0x103f7][speaker][form]`; else ？？？？. INITCONFIG2 sets `G[0xa9c9]` to 0.
5. **History and the heard flag.** `label_1872d` writes the speaker and the name form into the text history as metadata
   2 and 3. A line in name form 0 sets the heard flag `G[0x346a1e][speaker] = 1` and stores it in the shared profile,
   unless a debug flag `G[0x7d1b22..0x7d1b24]` is set (`SC0000@0x18737`..`0x18797`).
6. **The voice setting.** Into `G[0x42b0ba]`, with the speaker's sex in `G[0x42b0bb]` (`SC2100@0x182f`..`0x18ad`;
   `SC0000@0x187b5`..`0x18818`):
   - 0 and sex 0 for a speaker below 0;
   - else `G[0x42b4a4][G[0x42b0bc][speaker]]` when that is not 0;
   - else by the sex `G[0x42d3e5][speaker]`: 1 → setting 1, 2 → setting 2, anything else → setting 3.

   The page copies it into `G[0x34f191]` and sets the line's voice `G[0x34f119]` (`SC2100@0x18b2`, `@0x18b7`). The
   history gets the speaker as metadata 4, the voice as 7 and `G[0x4fbb]` as 0xa (`@0x18bc`..`0x18d4`).
7. **Mute.** `G[0x42b0b9]` is set when the setting's switch `G[0x3b2f][setting]` is 1, or when `G[0x4fbb]` is 1, the
   sex is 1 and option bit `G[0xa9bb] & 1` is set (`SC2100@0x18d9`..`0x1911`). Muted, the page mutes the next voice and
   clears it; unmuted, it does the same under skip `G[0x34f107]` or read skip `G[0x34f108]` (`@0x1918`..`0x1945`). A
   voice left plays after op 0x2ff with `G[0xa9ca][setting]` (`@0x194a`..`0x1964`).

`G[0x4fbb]` is set to 1 and back to 0 by 46 SP scripts only; option `G[0xa9bb]` bit 0 therefore mutes male voices in
them. Under skip, a page stops voice channels 0 and 1, and channel 2 too unless the background voice `G[0x4fb8]` is
set (`SC2100@0x17f3`..`0x1815`); scenes set it to a clip and back to 0.

The options, all below the prefix and stored in the shared profile by INITCONFIG4 (`INITCONFIG4@0x0`..`0x76`):

- **Mute switches** `G[0x3b2f]`, cleared at once over 1000 settings.
- **`G[0xa9ca]`**, set to 10000 over 1000 settings. The page and the voice page pass it to op 0x2ff before a voice
  plays (`CONFIG2@0xeeb`; `CONFIGCV@0x5f9`), and CONFIGCV resets it to 10000 with the colour (`CONFIGCV@0x5cb`). It
  looks like a volume per setting; op 0x2ff is not decoded.
- **Name colours** `G[0xadb2]`, from CVINIT as above. CONFIG sets the text colour from `G[0xadb2][setting]` under
  option bit `G[0xa9c4] & 2`, with `G[0xa9c5]` (`CONFIG@0x610`..`0x656`); the two options are not decoded further.

### VIINIT (the glossary)

Leader `G[0x3817b2]`, capacity 1000. The record is the entry. INFOVO lists the entries and shows one; INFO decides
which are open. The first 13 are the 海洋侯's requests (海洋侯の依頼Ⅰ・アリツ …, 海洋侯からのお願い・共通), the others
terms (二つの回廊の終わり, 三神戦争 …, the rings フォルティスの環 …). `VIINIT@0x0` writes entry 1's order first, then
its title (`@0x5`), picture (`@0xa`), first condition (`@0xf`) and lines.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x3817b2]` | 1 |  | 90 | 10..1060 | The order (`INFOVO@0x910`, sort-indices-by-key-sum over 1000). |
| `G[0x381b9a]` | 36 | 0..35 | 90 | 1..5640 | Six conditions for each of the six lines at 6 × line + k. Each n is the scene-seen flag `G[0x346e06][n − 1]` of the shared profile. A line shows when its first condition is 0 or any of its six is set (`INFOVO@0xfb9`..`0x102c`); line 0's open the entry (`INFO@0x10a`..`0x199`). Every entry has one on line 0. |
| `G[0x38a83a]` | 1 |  | 58 | pictures VI001 … | The entry's picture (`INFOVO@0xd51`). |
| `GS[0x5bff]` | 1 |  | 90 | 海洋侯の依頼Ⅰ・アリツ / 二つの回廊の終わり / 三神戦争 | The title; the book lists an entry that has one (`INFO@0xf5`; `INFOVO@0x942`, `@0xc6b`), ？？？？ when closed. |
| `GS[0x5fe7]` | 6 | 0..5 | 90 | text | The six lines (`INFOVO@0x1073`). |

INFO rebuilds the open entries into `G[0x7d0c88]` and counts them in `G[0x605b8c]` and `G[0x605b95]` each time it runs.
The debug flag `G[0x7d1b24]` opens all.

### CIINIT (人物 profiles)

Leader `G[0x38ac23]`, capacity 1000. The record is the character id: profile 1 is アリツ・グラナドス, the same
character as CHINIT's 1. INFOCH lists the profiles; INFO decides which are open. `CIINIT@0x0` writes profile 1's order
first, then its name (`@0x5`) and, per line, the line's character and the line (`@0xa`, `@0xf`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x38ac23]` | 1 |  | 35 | 10..350 | The book's order (`INFOCH@0xbe3`, sort-indices-by-key-sum over 1000). |
| `G[0x38b00b]` | 7 | 0..6 | 34 | 1..61 | A character per line. Only column 0 is read: the profile opens only once that character is heard, `G[0x346a1e]` (`INFO@0x2a5`..`0x2e6`). |
| `G[0x38cb63]` | 21 | 0..18 | 14 | 2..5511 | Three conditions per line at 3 × line + k, scene-seen flags as for the glossary. A line shows when its first is 0 or any of the three is set (`INFOCH@0x157e`..`0x161b`); line 0's decide whether the profile opens (`INFO@0x20c`..`0x29b`). Lines 4..6 have them on 6 to 13 profiles. |
| `GS[0x7757]` | 1 |  | 35 | アリツ・グラナドス / ソーニャ / アニエス | The name (`INFO@0x1f7`; `INFOCH@0xc15`, `@0x13c1`). |
| `GS[0x7b3f]` | 7 | 0..6 | 35 | text | The seven lines, drawn at x 0xc8, 0x1b apart (`INFOCH@0x162a`). |

INFO rebuilds the open profiles into `G[0x7d1070]` (`INFO@0x1d5`..`0x31c`) and counts them in `G[0x605b8d]` and
`G[0x605b96]`. `G[0x7d1b24]` opens all.

### CFINIT (character forms)

Leader `GS[0x9697]`, twenty per id, capacity 1000, keyed by character id as CIINIT. Columns 1..7 are the forms, column
0 unused; the book loops forms 1..7 (`INFOCH@0xe07`..`0xe24`). `CFINIT@0x0` writes character 1's form 1 name 通常Ａ,
then its figure picture (`@0x5`), its book picture (`@0xa`) and its gallery (`@0xf`..).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x9697]` | 20 | 1..7 | 35 | 通常Ａ / 通常 / 吸血鬼 | The form's name, drawn at `INFOCH@0x1876` (？？？？ while closed). |
| `G[0x391d6c]` | 60 | 6..21 | 8 | 712..5512 | Three conditions per form at 3 × form + k, scene-seen flags. A form shows when its first is 0 or any is set (`INFOCH@0xe5f`..`0xefc`). Forms 2..7 of 8 characters have any. |
| `G[0x3a07cc]` | 20 | 1..3 | 3 | −106, −100 | A y offset for the book picture (`INFOCH@0x166d`..`0x16d4`). |
| `G[0x3a55ec]` | 20 | 1..7 | 35 | pictures VIC001AB … | The form's picture in the book, drawn on element 0xc4 centred on x 0x395 at y 0x168 plus the offset (`INFOCH@0x166d`..`0x16d4`). |
| `G[0x3aa40c]` | 500 | 25..181 | 33 | pictures (CA faces) | Up to 25 pictures per form at 25 × form + k, counted at `INFOCH@0xf61`..`0xf94` and drawn on element 0xc6 centred on x 0x29d, standing on y 0x253 (`INFOCH@0x1931`..`0x197f`). |
| `G[0x42452c]` | 20 | 1..7 | 33 | pictures VIC001AA … | The figure picture: FIGVIEWER sets it as texture 0xc9 from its arguments `G[0x38ac22]` (character) and `G[0x391d6b]` (form) (`FIGVIEWER@0x73d`); INFOCH enables its button and icon (`INFOCH@0xfdc`, `@0x16ec`). |

### CLINIT (classes)

Leader `GS[0x12eef]`, capacity 10000. The record is the class, numbered 10 × CHINIT character + k: 11 海賊アリツ,
12 海賊王アリツ, 13 海賊王の影 …; `$3$` adds 究極進化 classes among others. A unit is a class at a level with a
number of troops. A force keeps its units in 200 saved slots, `G[0x3185b8][force][200]` (class), `G[0x3221f8]`
(level) and `G[0x31d3d8]` (troops), which ADDUN fills (the force in `G[0x7923cd]`, `ADDUN@0x2c9`); a legion's six units
are `legion_unit_classes` and `legion_unit_levels` ("LBINIT" below). SETUN builds a battle unit into the unit roster
`G[0x79f368]`.., 40 slots above the prefix (`G[0x79f3e0]` takes `G[0x7923cd]`, `G[0x79f408]` the class), by its mode
`G[0x7923d0]`: mode 1 from a force's slot, the force and slot in `G[0x7923cd]` and `G[0x7923ca]`
(`SETUN@0x44`..`0x98`), mode 2, which SETLEG runs, from a class in `G[0x7923ca]` and a level in `G[0x7923cb]`
(`SETUN@0x3a5`..`0x42e`). `CLINIT@0x0` writes class 11's name, then its sort key (`@0x5`) and its other fields.
`G[0x42d7cd]` just before the table is the class argument of AFTERMATH, DEBUGFIELD and the scenes
(`AFTERMATH@0x517`, `DEBUGFIELD@0x13e`, `$1$SC5720@0x664f`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x12eef]` | 1 |  | 225 | 海賊アリツ / 海賊王アリツ / 海賊王の影 | The name (`DRAWUNITINFO@0xac7`, `INFOCL@0xfe2`; SHOWDIALOG, CLASSCHANGE, LEGEDIT, RESULT, SHOP). |
| `G[0x42d7ce]` | 1 |  | 223 | 1 | In the class book: INFO counts the classes with it, with the shared-profile seen flag `G[0x349516][class]` (`INFO@0x33c`); INFOCL lists them (`INFOCL@0xa51`). |
| `G[0x42fede]` | 1 |  | 225 | 110..99980 | The sort key (`INFOCL@0xa1f`, `LEGEDIT@0x4e31`, `SETLEG@0x22a`). |
| `G[0x4325ee]` | 1 |  | 223 | 1..921 | The class's character, a CHINIT id (`SETUN@0x2d9`; MAP, FIELD@0x1e55, COMMITPARTY, AFTERMATH, CLASSCHANGE, RESULT, SETDUEL, TOURNEY). A class voice is recorded under it (`CLASSCHANGE@0x120c`, `MAP@0x6565`). |
| `G[0x434cfe]` | 1 |  | 55 | 101..263 | An id that must be held, `G[0x2f36b4][G[0xb19a]][1000][id] > 0`, for LEGEDIT to offer the class (`LEGEDIT@0x4e6d`..`0x4e92`); on the の影 classes and some others. What `G[0x2f36b4]` counts is not tied (an item, probably). |
| `G[0x43740e]` | 1 |  | 81 | 10..30 | The level a class change into this class needs (`SETCC@0x9c`..`0xc6`). |
| `G[0x439b1e]` | 1 |  | 24 | 103..265 | An id that must be held, as `G[0x434cfe]`, for the class change (`SETCC@0x5d`..`0x97`). |
| `G[0x43c22e]` | 1 |  | 81 | 11..9161 | The class it changes from (12's is 11). SETCC offers up to four classes whose from-class is the argument `G[0x50e18e]` and whose two needs hold, in `G[0x50e191][4]` and bits of `G[0x50e195]` (`SETCC@0x21`..`0xfd`). MAP's events follow it back two steps (`MAP@0x15f82`..`0x15fb8`); ADDUN, REMOVEUN, COUNTFORCE, LEGEDIT, INFOCL, SETLEG and DRAWUNITINFO@0xa35 read it. |
| `G[0x43e93e]` | 1 |  | 42 | 1..43 | On boss classes; MAP reads it 49 times, FIELD, BRIEF, DRAWLEGINFO and SETUN too. Not decoded. |
| `G[0x44104e]` | 1 |  | 29 | 1 | A flag (INFOCL, FIELD, EXECMAGIC). Not decoded. |
| `G[0x44375e]` | 1 |  | 91 | 1 | A flag (LEGEDIT@0x4e99, ADDUN, RUSESEEK). Not decoded. |
| `G[0x445e6e]` | 1 |  | 223 | 1×153, 2×25, 3×45 | The attack type, named by AFINIT's `GS[0x17e3b + v]`: 1 近接, 2 間接, 3 魔術 (`DRAWUNITINFO@0xb4c`..`0xb77`; FIELD, RTN_U022). |
| `G[0x44857e]` | 1 |  | 223 | 1×118, 2×32, 3×73 | The domain, named by INIT2's `GS[0x17e59 + v]`: 1 陸, 2 海, 3 空, drawn when not 0 (`DRAWUNITINFO@0xb80`..`0xbb4`; SETLEG, FIELD@0x6584, SETSSBONUS). |
| `G[0x44ac8e]` | 1 |  | 215 | 2..6 | A number DRAWUNITINFO draws in 2 digits at (0xe9, 0x7b) (`DRAWUNITINFO@0xbbd`); SETLEG reads it 6 times. Not decoded. |
| `G[0x44d39e]` | 1 |  | 223 | 1..15 | The race, named by AFINIT's `GS[0x17e45 + v]`: 1 人間 … 6 天使, 7 魔族, 10 不死, 12 創造, 13 神格, 15 一般 (`DRAWUNITINFO@0xcd7`; SETSSBONUS, COMMITPARTY). |
| `G[0x44faae]` | 1 |  | 223 | 1..7 | The personality, an MNINIT id, drawn with its name (`DRAWUNITINFO@0xca8`). FIELD copies it into MNINIT's argument `G[0x515f63]` and the unit's `G[0x7a0380]` (`FIELD@0x1e9a`); EXECMAGIC, MAGICACT, TACTICS read it. |
| `G[0x4521be]` | 1 |  | 223 | 1×142, 3×42, 9×39 | The most troops a unit of the class has (`SETUN@0xb6`), drawn as troops / most (`DRAWUNITINFO@0xc10`..`0xc5f`). |
| `G[0x4548ce]` | 1 |  | 223 | 50..100 | FIELD reads it 16 times, EXECMAGIC too. Not decoded. |
| `G[0x456fde]` | 1 |  | 223 | 1..70 | The lowest level; DRAWUNITINFO clamps the level between it and the highest (`DRAWUNITINFO@0xc8`..`0x28b`). |
| `G[0x4596ee]` | 1 |  | 223 | 1..70 | The level the stats start from: SETUN computes level − it (`SETUN@0x5f`). |
| `G[0x45bdfe]` | 1 |  | 223 | 15..99 | The highest level (DRAWUNITINFO; 12 scripts read it). |
| `G[0x45e50e]` | 9 | 0..8 | 223 | 53..256000; 12..120; … | The base stats. SETUN computes stat k = base + (level − start) × growth / 100 into the unit (`SETUN@0xc2`..`0x2cb`): column 0 times the troops is the HP `G[0x79f480]`, times the most troops the most HP `G[0x79f4a8]`; columns 1..8 go to `G[0x79f4d0]`, `G[0x79f4f8]` … `G[0x79f5e8]`, 0x28 apart. Column 4 is the speed (RTN_U011@0x63 moves by it; `FIELD@0x148c`); column 5 is tested against 100 (`FIELD@0x57e9`, `UNRTN@0x9b`); column 7 is 999 on all. DRAWUNITINFO draws the HP and columns 5, 1 and 2 (`DRAWUNITINFO@0xc6c`, `@0xc80`, `@0xc94`). The others are not decoded. |
| `G[0x47449e]` | 9 | 0..4, 6 | 223 | 60..150000; 30..100; … | The growth per level of each base stat, in hundredths (`SETUN@0xc2`..`0x2cb`). |
| `G[0x48a42e]` | 7 | 0..6 | 104 | 2..999 | LEGEDIT reads it 24 times, MAP too. Not decoded. |
| `G[0x49b59e]` | 7 | 0..2, 4..6 | 148 | 1..135 | CALCRECOVERY and INFOCL read it. Not decoded. |
| `G[0x4ac70e]` | 1 |  | 222 | 100..7777 | COMMITPARTY adds it into `G[0x79e41c]` for each unit committed (`COMMITPARTY@0xf5`..`0x103`). Not decoded (a cost, probably). |
| `G[0x4aee1e]` | 1 |  | 217 | 1 | No script reads it. |
| `G[0x4b152e]` | 1 |  | 176 | 1..34 | The class skill, a SKINIT id: SETUN gives it to the unit `G[0x79f610]` (`SETUN@0x2f3`); DRAWUNITINFO draws its name `GS[0x155ff + v]` and level Ⅰ..Ⅴ `GS[0x17e64 + level]`, or なし (`DRAWUNITINFO@0xd14`..`0xd6b`). |
| `G[0x4b3c3e]` | 5 | 0..4 | 176 | 1, 10, 20, 30, 40 | The unit levels at which the skill's level rises; SETUN counts them into the unit's skill level `G[0x79f638]` (`SETUN@0x333`). |
| `G[0x4c4dae]` | 1 |  | 38 | CP999AA | A picture, on 38 boss classes (DRAWLEGINFO, DRAWUNITINFO). |
| `G[0x4c74be]` | 6 | 0..5 | 225 | pictures CP001AB … | Six portraits (MAP reads it 192 times; FIELD, LEGEDIT and others). |
| `G[0x4d5f1e]` | 4 | 0..3 | 223 | pictures BU001D, BU002A … | Four battle pictures (FIELD). |
| `G[0x4dfb5e]` | 19 | 3..18 | 137 | voice clips (MWP0001.OGG, ANA0123.OGG …) | The class's voices by situation, played with play-voice: column 3 at a class change (`CLASSCHANGE@0x12c2`), 5 on the map (`MAP@0x6553`), 18 at the result (`RESULT@0x1a7b`), and the column of FIELD's situation in battle (`FIELD@0x7911`). |

### MNINIT (personalities)

Leader `GS[0x16a4f]`, capacity 100. The record is the personality, a class's `G[0x44faae]`: 1 好戦, 2 普通, 3 気弱 …
1..7, 13..18 and 99 激怒. `MNINIT@0x0` writes personality 1's name, then a six-cell row by copy-inline-int-array
(`@0x5`) and the single cells.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x16a4f]` | 1 |  | 14 | 好戦 / 普通 / 気弱 | The name, drawn in the unit panel (`DRAWUNITINFO@0xcaf`). |
| `G[0x515f64]` | 6 | 0..5 | 14 | 0..9 | A row indexed by `G[0x798082] = G[0x79e3fe][side]`; FIELD copies the cell into the unit's `G[0x79f660]` (`FIELD@0x1f08`..`0x1f3a`); EXECMAGIC, MAGICACT and TACTICS read it. Not decoded further. |
| `G[0x5161bc]` | 1 |  | 7 | 18000..30000; 1800 for 99 | Compared with the unit's gauge `G[0x7a0600]`, clearing flag bit 8 (`FIELD@0xc5f2`). Not decoded further. |
| `G[0x516220]` | 2 | 0..1 | 6 | 3..20; 10..50 | Column 0 is the HP percentage below which UNRTN calls the unit's retreat script (普通 5, 気弱 20; `UNRTN@0x144`..`0x1bc`). Column 1's reader was not found. |
| `G[0x5162e8]` | 3 | 0..2 | 7 | 1..2 | SETPREY reads it (`SETPREY@0x525`). Not decoded. |
| `G[0x516414]` | 12 | 0..7, 11 | 8 | 1..3 | SETPREY reads it (`SETPREY@0x2b`..`0x94`). Not decoded. |

### SBINIT (ship types)

Leader `GS[0x18703]`, capacity 100. The record is the ship type: 1 ディベード・コンパニロ, シレナ・ファーシル,
エスペランサ …; `$3$` adds 21. A fleet's ship slot holds a type in the saved `G[0x340592][slot]`, and SETSHIP copies the
type's fields into saved cells (`SETSHIP@0x54`..`0x234`); SETSHIP reports 「船セットがありません」 when the type has no
sort key (`SETSHIP@0x54`). DOCK, MAP, SETWORLD, GAMESTART, CHANGEWORLD, SETFORCE, SETREIN and DEBUGMAP call it.
`SBINIT@0x0` writes ship 1's name, then its sort key (`@0x5`), `G[0x78f1ea]` (`@0xa`) and its stats (`@0xf`..).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x18703]` | 1 |  | 85 | ディベード・コンパニロ / シレナ・ファーシル / エスペランサ | The name (MATTER, `MAP@0x1fe46`, `RUSE@0x17d2`). |
| `G[0x78f122]` | 1 |  | 85 | 10..950 | The sort key: MATTER sorts kind 1 by it (`MATTER@0x1025`); 0 means no ship (`SETSHIP@0x54`). |
| `G[0x78f1ea]` | 1 |  | 43 | 1..99 | Copied into the saved `G[0x342fc2][ship]` (`SETSHIP@0xc5`). DOCK draws it, plus one for each k with `G[0x7a9d6d][k] > 0` (`DOCK@0x1d86`, `@0x1e2f`..`0x1e44`). Not decoded. |
| `G[0x78f24e]` | 8 | 0..7 | 85 | 50..999; 1..9; 1..10 … | The stats, named by the facility bonuses DOCK adds to each (`DOCK@0x1d92`..`0x1e7a`, labels at `DOCK@0x2a39`..`0x2c77`): column 0 支配力上限 → `G[0x30bdb8][fleet]`, 1 移動 → `G[0x343026][ship]`, 2 軍団数 → `G[0x1ff3ac][fleet]`, 3 予備部隊数 → `G[0x318554][fleet]`, 4 砲撃 → `G[0x3407ea]`, 5 充填 → `G[0x34084e]`, 6 収奪 → `G[0x343152]`, 7 耐久 → `G[0x34321a]` (`SETSHIP@0xd1`..`0x184`). |
| `G[0x78f56e]` | 8 | 0..4 | 84 | 1..18 | Facility kinds the type comes with. SETSHIP adds each type's level into the saved `G[0x3408b2][ship][100][kind]`, capped at 3 (`SETSHIP@0x1a6`..`0x234`). |
| `G[0x78f88e]` | 8 | 0..4 | 84 | 1..3 | The levels of those facilities. |
| `G[0x78fbae]` | 7 | 0..6 | 76 | 100..5000 | Seven amounts by resource: RESULT copies the type's row (`RESULT@0x1cb`, `@0x1f1b`), as it copies the side's `G[0x1ff08c][side][7]` the other way (`RESULT@0x1a5`). Not decoded further. |
| `G[0x78fe6a]` | 1 |  | 4 | 1..4 | MAP and the routines read it (9 scripts). Not decoded. |
| `G[0x78fece]` | 1 |  | 66 | 21..23, 99 | 24 scripts, MAP and the routines, read it. Not decoded. |
| `G[0x78ff32]` | 1 |  | 56 | 1 | A flag (SATRTN, SMVRTN). Not decoded. |
| `G[0x78ff96]` | 20 | 0..12 | 10 | 1..202 | RTN_S006 and SMVRTN read it. Not decoded. |
| `G[0x790766]` | 1 |  | 85 | pictures SH001A … | The ship's picture: DOCK sets it as texture 0x7b; MAP and SETMAPTEX read it. |
| `G[0x7907ca]` | 1 |  | 7 | pictures SI001A … | A picture DOCK sets as texture 0x7a. |
| `G[0x79082e]` | 3 | 0..2 | 85 | pictures SM001A / SM001B / SM001C | Three pictures FIELD reads (`FIELD@0x7d4b`). |
| `G[0x79095a]` | 1 |  | 85 | 191..198 | A battle map number: FIELD copies the first ship's into `G[0x10805]` (`FIELD@0x5c6`..`0x5ee`), which FIINIT and FMINIT branch on. BRIEF and MAP read it too. |

### CAINIT (world map events)

Leader `GS[0x16e9b]`, capacity 1000. The record is an event of the world map's turn: 1 『紅き月』, 2 and 3 『光珊瑚の森』 …, `$1$`
31 『珍獣の手助け』. `CAINIT@0x0` writes event 1's title, then its order (`@0x5`) and its fields. Nothing but MAP and DRAWMESBOX
reads it: MAP's turn routine sorts the events by their order and fires the first whose conditions all hold
(`MAP@0x15d45`..`0x15dcf`), unless `G[0x42a3b7][G[0x9df0]]` is 1. The conditions are `label_15dd8`
(`MAP@0x15dd8`..`0x1623b`), the effects `label_1623c` (`MAP@0x1623c`..`0x164bc`), the picture `label_23ffb` and the
message `label_24383`, which sets the argument `G[0x5f5353]` to the event (`MAP@0x243d0`) for DRAWMESBOX.
`player_force` `G[0xb19a]` is the player's force there, `G[0xb19f]` the turn, and `G[0x9df0]` a place; these cells
are described under "The world" below.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x16e9b]` | 1 |  | 74 | 『紅き月』 / 『光珊瑚の森』 / 『光珊瑚の森』 | The title, in the message box (`DRAWMESBOX@0xd07`). |
| `GS[0x17283]` | 3 | 0..2 | 74 | short messages | Three message lines under it (`DRAWMESBOX@0xd58`, `@0xd9d`). |
| `G[0x5f5354]` | 1 |  | 74 | 1..7020 | The order; an event with 0 never fires (`MAP@0x15d65`, `@0x15d97`). |
| `G[0x5f573c]` | 1 |  | 49 | 1..11 | When set, the player's force `G[0xb19a]` must be this one (`MAP@0x15df6`..`0x15e19`). |
| `G[0x5f5b24]` | 1 |  | 0 |  | When set, the side needs a fleet whose `G[0x344c48]` equals it (`MAP@0x15e28`..`0x15eb6`). No layer writes it. |
| `G[0x5f5f0c]` | 1 |  | 8 | 11, 21, 31 | When `G[0x5f62f4]` is set: the side needs a fleet with a unit of this class or of a class two steps from it by CLINIT's from-class (`MAP@0x15ec6`..`0x15fe5`). |
| `G[0x5f62f4]` | 1 |  | 8 | 1 | The fleet condition is on; the effect then clears the fleet's `G[0x3437f8]` (`MAP@0x1624b`..`0x1626e`). |
| `G[0x5f66dc]` | 1 |  | 14 | −10..20 | 支配力 gained or lost (支配力が１０回復), through `G[0x3518b0]` (`MAP@0x16273`..). |
| `G[0x5f6ac4]` | 7 | 0..6 | 17 | −120..1000 | Resources gained or lost, seven kinds (`MAP@0x16333`, `@0x16345`). |
| `G[0x5f861c]` | 1 |  | 27 | 1..1205 | An item given to the side through ADDITEM (`MAP@0x163ca`..`0x163f3`). |
| `G[0x5f8a04]` | 1 |  | 3 | 303, 2551 | A class that joins through ADDUN (`MAP@0x16447`..`0x16470`; `$1$`'s event 31 gives 303). |
| `G[0x5f8dec]` | 1 |  | 7 | 8202..8207 | A story flag set, `G[0x13b9][n − 1] = 1` (`MAP@0x16473`..`0x16496`). |
| `G[0x5f91d4]` | 1 |  | 74 | 1..100 | The chance in percent (`MAP@0x16018`..`0x16040`). |
| `G[0x5f95bc]` | 1 |  | 39 | 1, 5 | The most times it fires, against the saved count `G[0x1fc723][event]` (`MAP@0x16041`..`0x1606b`). |
| `G[0x5f99a4]` | 1 |  | 21 | 3..10 | The turns between two firings, against the saved last turn `G[0x1fcb0b][event]` (`MAP@0x1606c`..`0x160b9`). |
| `G[0x5f9d8c]` | 1 |  | 5 | 1, 7 | When set, `G[0x9df0]` must be this (`MAP@0x160ba`..`0x160dd`). |
| `G[0x5fa174]` | 1 |  | 2 | 1, 3 | The first turn: the event waits while it is above `G[0xb19f]` (`MAP@0x160de`). |
| `G[0x5fa55c]` | 1 |  | 1 | 1 | When set, `G[0xb19b] & 1` is needed (`MAP@0x15ff4`..`0x16017`). |
| `G[0x5fa944]`, `G[0x5fad2c]` | 1 |  | 0 |  | Lower bounds on `G[0xb19d]` and `G[0xb19e]` (`MAP@0x160f4`, `@0x1610a`). No layer writes them. |
| `G[0x5fb114]` | 1 |  | 5 | 2..6 | A lower bound on the side's `G[0x1fefc4]` (`MAP@0x16120`..`0x1613c`). |
| `G[0x5fb4fc]` | 7 |  | 0 |  | Lower bounds on the side's seven resources `G[0x1ff08c][side][7]` (`MAP@0x1615a`..`0x1617e`). No layer writes it. |
| `G[0x5fd054]` | 3 | 0..2 | 72 | 7081..8407 | Required story flags, `G[0x13b9][n − 1] == 1` (`MAP@0x1619f`..`0x161d8`). |
| `G[0x5fdc0c]` | 3 | 0, 2 | 12 | 701..9032 | Forbidding story flags (`MAP@0x161f9`..`0x16232`). |
| `G[0x5fe7c4]` | 1 |  | 73 | pictures | The event's picture, set as texture 0xa3 and drawn centred on the fleet's place, unless option bit `G[0xa9bd] & 1` is set (`MAP@0x24100`..`0x241ea`). |
| `G[0x5ff37c]`, `G[0x5ff764]` | 1 |  | 73 | 56..256; 128..640 | The picture's width and height (`MAP@0x241a1`..`0x241d9`). |
| `G[0x5ffb4c]`, `G[0x60031c]`, `G[0x600704]` | 1 |  | 73 | 3..20; 9..30; 270..1200 | The picture's animation, animate-gfx-srcrect-target (`MAP@0x2423f`..`0x24254`). |
| `G[0x5fef94]` | 1 |  | 53 | 1 | The picture's draw colour mode (`MAP@0x2422f`). |
| `G[0x600aec]`, `G[0x600ed4]` | 1 |  | 24; 67 | 30; −250..20 | The picture's set-gfx-geom3-c arguments, an offset probably (`MAP@0x24218`..`0x24226`). |
| `G[0x6012bc]` | 1 |  | 0 |  | The picture's scale, 100 + it percent (`MAP@0x241f3`..`0x2420f`). No layer writes it. |
| `G[0x6016a4]`, `G[0x601a8c]` | 1 |  | 73; 72 | sounds; 200, 1000 | A sound effect and the time it starts at (play-sound-effect, schedule-sfx-start; `MAP@0x240d8`..`0x240f9`). |
| `G[0x5febac]`, `G[0x5fff34]` | 1 |  | 73 | 2; 1..5 | No script reads them. |

After the effects the event's saved count rises by one and its last turn is set (`MAP@0x1649b`..`0x164b7`).

### What is saved

None of the ten tables is saved. Every one of their arrays lies above the prefix, so INIT2 writes them again after a
load restores the save. These saved cells, below the prefix, are written from them or read with them:

- **The ADV cells:** the speaker `G[0x3f18]`, the name's length `G[0x3f1a]`, the name form `G[0x3f1b]`, the face shown
  `G[0x3f1c]`, the background voice `G[0x4fb8]` and `G[0x4fbb]`.
- **The voice options**, which INITCONFIG4 also keeps in the shared profile: the mute switches `G[0x3b2f][setting]`,
  `G[0xa9ca][setting]` and the name colours `G[0xadb2][setting]`. Also the options `G[0xa9bb]`, `G[0xa9c4]`, `G[0xa9c5]`
  and `G[0xa9c9]`. A patched CVINIT colour reaches a profile only where its colour is −1 or reset.
- **Shared-profile flags**, which outlive a save: the speaker heard `G[0x346a1e][character]`, required by the voice page
  and the 人物 book; the scene seen `G[0x346e06][n − 1]` ("The played and seen flags" above), required by the glossary,
  the profile lines and the forms; the class seen `G[0x349516][class]`.
- **Units:** a force's unit slots, the class `G[0x3185b8][force][200]`, level `G[0x3221f8]` and troops
  `G[0x31d3d8]`, and a legion's units, `legion_unit_classes` and `legion_unit_levels`. A unit's stats, skill and
  pictures are worked out from CLINIT each time SETUN runs, so a patched class reaches saved units.
- **Ships:** the type `G[0x340592][slot]`, and what SETSHIP copied from SBINIT: `G[0x342fc2]`, `G[0x343026]`,
  `G[0x1ff3ac]`, `G[0x318554]`, `G[0x30bdb8]`, `G[0x3407ea]`, `G[0x34084e]`, `G[0x343152]`, `G[0x34321a]` and the
  facility levels `G[0x3408b2]`. A patched ship type reaches a saved ship only when SETSHIP runs for it again, which
  a load does not: INIT2 calls SETWORLD in mode 1 (`INIT2@0x309`..`0x30e`), which rebuilds the world's tables and
  calls no SETSHIP (`SETWORLD@0x4e6`..`0x563`, "Building a world" below).
- **Events:** each event's count `G[0x1fc723][event]` and last turn `G[0x1fcb0b][event]`, and the story flags
  `G[0x13b9]` they test and set.

These cells lie above the prefix and are not saved: the face `G[0x34f118]`, the voice `G[0x34f119]`, the setting copy
`G[0x34f191]`, the voice work cells `G[0x42b0b9]`..`G[0x42b0bb]`, the name plate `GS[0x3f0]`, the open lists
`G[0x7d0c88]` and `G[0x7d1070]` (INFO rebuilds them before every use), the argument cells `G[0x38ac22]`, `G[0x391d6b]`,
`G[0x42d7cd]`, `G[0x515f63]`, `G[0x5f5353]` and `G[0x50e18e]`..`G[0x50e195]`, and the unit roster `G[0x79f368]`..

## Skills, items, magic and the battle

Twelve boot tables describe what a force owns and how a battle runs. INIT2 calls them in this order: AFINIT
`INIT2@0xf2`, SKINIT `@0xf5`, ITINIT `@0xfb`, RTINIT `@0xfe`, ELINIT `@0x110`, DVINIT `@0x113`, RSINIT `@0x11c`,
EBINIT `@0x12b`, FOINIT `@0x12e`, MAINIT `@0x134`, ESINIT `@0x137` and BTANINIT2 `@0x15e`. The three autoruns then call
their fragments. Most fragments are a bare `exit`: of the 36, only these write anything: `$3$SKINIT`, `$1$ITINIT`,
`$2$ITINIT`, `$3$ITINIT`, the three MAINIT fragments, the three FOINIT fragments (alike, formation 0), `$3$ELINIT`,
`$1$EBINIT`, `$3$EBINIT` and the three BTANINIT2 fragments. Two scripts sit on hook chains: BTANINIT (`G[0x7d1a62]`),
which fills the effect slots of a battle animation, and MAGICACT (`G[0x7d1ac2]`), the per-magic work after a cast.

All of these tables lie above the saved prefix (integers from `G[0x50e198]`, strings from `GS[0x155ff]`), so a save
keeps none of their cells and INIT2 rebuilds them at every boot and every load: a change to them reaches old saves.
What a save keeps is what the consumers copy below the prefix; it is listed at the end ("What is saved").

The battle is real time: a unit's position is in thousandths of a grid cell (FIELD@0x2199 sets `col × 1000 + 500`),
and the screen point is worked out from it (FIELD@0xa51..0xaba, DRAWEFFECT@0x423..0x46c). Forces are numbered 1 to 99;
`player_force` `G[0xb19a]` is the player's force (ADDITEM, RUSE and SENSEEVIL index by it).

### AFINIT (attack types, races and two formation grids)

No leader: AFINIT writes three small lists and two grids that FOINIT's formations index, and no array is written
record after record. AFINIT@0x0..0x19 alternate an attack type's name with an inline copy of its row; AFINIT@0x1e..0x64
write the races; AFINIT@0x69..0xbe the two grids.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x17e3b]` | 1 |  | 1..3 | 近接 / 間接 / 魔術 | The attack type's name. DRAWUNITINFO draws the unit's: CLINIT's `G[0x445e6e + class]` names it (`DRAWUNITINFO@0xb4c`..`0xb58`). |
| `GS[0x17e45]` | 1 |  | 1..15 | 人間 / 亜人 / 鬼族 | The race's name. DRAWUNITINFO draws the class's race, CLINIT's `G[0x44d39e + class]` (`DRAWUNITINFO@0xcd7`..`0xcde`). The next strings are INIT2's (`GS[0x17e5a]`..). |
| `G[0x601e74]` | 10 | 1..3 | 1..3 | 80, 100, 120 | A percent for each pair of attack types: 近接 has 100 against 近接, 120 against 間接 and 80 against 魔術; 間接 80, 100, 120; 魔術 120, 80, 100. Each row is an inline copy of 11 cells (`AFINIT@0x5`, `@0xf`, `@0x19`), the last a 0. No script reads these cells. |
| `G[0x795807]` | 10 | 1..6 | 2..6 | 110 | The formation matchup, `10 × own formation + other formation`: 110 on nine pairs (2 over 5 and 6, 3 over 2, 4 over 6, 5 over 3 and 4, 6 over 1, 3 and 5). FIELD compares the two sides' entries, 100 when empty, and keeps which side leads in `G[0x79ed7d]` (`FIELD@0x7ec`..`0x857`); for each unit it adds the entry less 100 to three of its stats (`FIELD@0x2961`..`0x29c0`). BRIEF (`@0x4424`..) and TOURNEY (`@0x39c`) read it too. |
| `G[0x79586b]` | 9 | 1..8 | 2..6 | 80..135 | The formation's stat percents, `9 × formation + stat`: FIELD adds each less 100 to the unit's stat of that column (`FIELD@0x29c7`..`0x2a16`; TOURNEY `@0x3f2`). By SETSSBONUS's columns (see SKINIT) 突撃陣形 2 has attack 110 and defence 90, 防御陣形 4 attack 90 and defence 110, 強襲陣形 6 attack 120 and defence 80. |

The two grids lie inside FOINIT's run of arrays (`G[0x79569f]`..`G[0x7958c4]`) and are indexed by formation id, so
they belong with FOINIT; the doc keeps them here because AFINIT writes them. `G[0x601e74]` lies just past CAINIT's
`G[0x601a8c]` (1000 cells) and before the BTANINIT selectors `G[0x601ed8]`.

### SKINIT (unit skills)

Leader `GS[0x155ff]`, the name, capacity 100. Every record writes its name first. 34 skills: 1..23 in the base layer,
24..34 from `$3$SKINIT`. A class has one skill (CLINIT's `G[0x4b152e + class]`, copied into the battle unit's
`G[0x79f610 + unit]` at SETUN@0x2ec) and reaches its levels 1 to 5 by CLINIT's thresholds `G[0x4b3c3e + 5 × class + k]`
against the unit's level (SETUN@0x30b..0x37a, mode 1's, from the saved `G[0x3221f8]`; the level goes to
`G[0x79f638 + unit]`). A skill works on the whole side: 韋駄天の掛け声 raises the move speed of every allied unit by
5 % a level.

The arrays lie back to back from `G[0x50e198]` to `G[0x50e51b]`; DVINIT's start at `G[0x50e51d]`.
The strings run from `GS[0x155ff]` to DVINIT's `GS[0x15857]`. `G[0x50e190]`..`G[0x50e197]` just before are working
cells of SETCC and of the bonus (below), not SKINIT's.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x155ff]` | 1 |  | 34 | 韋駄天の掛け声 / 戦いの女神 / 天の守護 | The name (DRAWUNITINFO `@0xd37`, INFOCL `@0xe1e`, INFOSK `@0xc64`). |
| `GS[0x15663]` | 5 | 0..4 | 34 | 味方部隊の移動速度が５％上昇 … | A line per level 1..5 (INFOSK `@0xdaf`, `@0xf4c`; INFOCL, CLASSCHANGE, BRIEF, SHOP, MAP, LEGEDIT, SHOWDETAIL). |
| `G[0x50e198]` | 1 |  | 24..34 | 3 | The slot of the SETSSBONUS chain that applies the skill: FIELD calls `G[0x7d1aa2 + slot]` (`FIELD@0x27fc`..`0x2824`). The base skills leave 0 (SETSSBONUS); `$3$SKINIT` writes 3 on its own (`$3$SETSSBONUS`, which `$3$AUTORUN` puts in slot 3). |
| `G[0x50e1fc]` | 1 |  | 34 | 1 | 1 when the skill has a book entry. INFO counts these and marks each seen, `G[0x34c45a + skill]` = 1 (`INFO@0x4dc`..`0x51e`); INFOSK lists only these (`INFOSK@0x942`). |
| `G[0x50e260]` | 1 |  | 34 | 10..340 | The book order: INFOSK sorts the 100 ids by it (`INFOSK@0x910`). |
| `G[0x50e2c4]` | 1 |  | 34 | 1×13, 2×12, 4×6, 5×2, 7×1 | A kind; not read. |
| `G[0x50e328]` | 5 | 0..4 | 34 | 1..100 | The value at each level 1..5 (5, 10, 15, 20, 25 on 1..3). SETSSBONUS adds `G[0x50e328 + 5 × skill + level − 1]` to a stat of each unit on the holder's side, or takes it from the other side's (`SETSSBONUS@0xb2`..`0xda`, `@0x24b`..`0x26c`). |

The bonus: at a battle's start FIELD walks the units 1..39; for each with a skill and a level, and bit 2 of
`G[0x79f778 + unit]` clear, it sets `skill_in_work` `G[0x50e196]`, `skill_level_in_work` `G[0x50e197]` and the unit
`G[0x79f367]`, and calls the skill's chain slot (`FIELD@0x279e`..`0x2824`). SETSSBONUS branches on the skill, cases 1
to 22 (`SETSSBONUS@0x5`..`0x74`). Its first cases name the stat columns of `G[0x79eeca + 9 × unit + k]`: skill 1
(move speed, by its text) adds to column 4, skill 2 (attack) to column 1, skill 3 (defence) to column 2
(`SETSSBONUS@0x79`, `@0xff`, `@0x185`). It marks the units it changed in `G[0x79eea2 + unit]`. Skill 23 has no case
in either fragment; what it does is not read.

### DVINIT (ship devices)

Leader `GS[0x15857]`, the name, capacity 100. 18 devices, 1..18, all in the base layer. A force's ship carries devices
that rise through three levels.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x15857]` | 1 |  | 18 | 操船技術 / 異常耐性 / 治療室 | The name (DOCK, INFODV, MAP, MATTER). |
| `GS[0x158bb]` | 5 | 0..2 | 18 | 海域『潮流』を通過可能になる … | A line per level 1..3 (18 has one). DOCK, INFODV, MAP and MATTER draw it. |
| `G[0x50e581]` | 1 |  | 1..17 | 1 | 1 when the device has a book entry: INFO counts these and marks each seen, `G[0x34c4be + device]` = 1 (`INFO@0x473`..`0x4b5`); INFODV lists them (`INFODV@0x942`). 18 has none. |
| `G[0x50e5e5]` | 1 |  | 18 | 10..180 | The order: DOCK, INFODV, MAP and MATTER sort the 100 ids by it (`INFODV@0x910`, `DOCK@0x1412`). SETSHIP raises a device only if it has one (below). |

`G[0x50e51d]` (one cell before `G[0x50e581]`) gets no write and no reader. SETSHIP gives a ship its devices: for each
device `G[0x7aa21d + n]` of the ship (DCINIT's array, "DCINIT" below) with an order, it raises the force's level
`G[0x3408b2 + 100 × force + device]` by 1, up to 3 (`SETSHIP@0x47b`..`0x4cb`). The level is read where the device acts:
device 4 覇気 by CALCEST (ESINIT's 覇気 rows, `CALCEST@0x22f`), device 6 工匠室 by ADDLEGSTOCK (`@0x7e`), device 15 儀式 by
AFTERMATH (`@0x497`).

### ITINIT (items)

Leader `GS[0x15aaf]`, the name, capacity 2000. 171 items; `$1$ITINIT` adds 249..256 and 1701..1707, `$2$ITINIT` 35..37
and `$3$ITINIT` 261..265. A force's stock is kept below 1000 only (ADDITEM@0xe2); the materials above 1000 turn into
resources when they are added.

| ids | kind | holds |
|---|---|---|
| 1..37, 99 | 1 | the six rings 1..6 (フォルティスの環 …), each teaching its first magic; crystals, 聘石 (summon stones), seals, medals; 99 ボス同盟 |
| 101..265 | 2 | equipment 101..185 (水神の鉾), then orbs 宝珠 191..265 |
| 401..447 | 3 | ruse cards, one for each RSINIT ruse (RSINIT's `G[0x7bd396]`) |
| 1001..1707 | 5 | materials, blocks of a hundred by resource: 1001.. minerals (コルシノ鋼), 1101.. plants, … 1601.. water, and `$1$`'s 1701..1707 treasures that yield all seven |

The arrays lie back to back (`G[0x50f203]`..`G[0x515f62]`); `G[0x50f201]` and `G[0x50f202]` just
before are ADDITEM's arguments. The strings run from `GS[0x15aaf]` to `GS[0x16a4f]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x15aaf]` | 1 |  | 171 | フォルティスの環 / コメーテースの環 / テンプルムの環 | The name (INFOIT, ITEM, SHOP, DOCK, BRIEF, SHOWDIALOG, MAP; INFORS draws a ruse's card by it, `@0xe78`). |
| `GS[0x1627f]` | 1 |  | 171 |  | The description (INFOIT `@0xed8`, ITEM `@0x10b0`, SHOP `@0x215f`). |
| `G[0x50f203]` | 1 |  | 170 | 1 | 1 when the item has a book entry. INFO counts these and loads each seen flag `G[0x34bc26 + item]` from the shared profile (`INFO@0x3a3`..`0x3e3`); INFOIT lists only these (`@0x942`). 99 has none. |
| `G[0x50f9d3]` | 1 |  | 105 | 1 | 1 when a new game carries the item over: GAMESTART loads the stock of only these items from the shared profile (`GAMESTART@0xe3f`..`0xe58`); GAMECLEAR stores all 1000 (`GAMECLEAR@0x14e1`). Set on kind 2 and 3 and on 14 of kind 1. |
| `G[0x5101a3]` | 1 |  | 171 | 10..17070 | The order: INFOIT sorts the 2000 ids by it (`@0x910`), ITEM 1000 (`@0x7c1`). |
| `G[0x510973]` | 1 |  | 171 | 1×32, 2×68, 3×23, 5×48 | The kind (table above). ADDITEM does nothing for kind 0, turns kind 5 into resources and stocks the rest (`ADDITEM@0x6`..`0x22`); kinds 1 and 2 also set `G[0x13b9 + 9000 + item]` (`ADDITEM@0x162`..`0x1c8`, `GAMESTART@0xe6d`..`0xeac`). ITEM, MAP, SHOP and SHOWDIALOG read it. |
| `G[0x511143]` | 1 |  | 48 | 1×7, 2×7, 3×34 | A material's grade, 1 to 3. When a zone's harvest includes the material, MAP raises the top grade `G[0x9ddf + resource]` of each resource it yields to it (`MAP@0x1544c`..`0x154d1`); ATLAS draws one or two marks for grade 2 and 3 (`ATLAS@0x1267`..`0x128a`). |
| `G[0x511913]` | 7 | 0..6 | 48 | 20..30000 | The resources a material yields, column k the k-th of INIT2's seven resource names (鉱物 0 … 水 6; 1001.. fill column 0, 1101.. column 1). ADDITEM adds column k × count to `G[0x1ff08c + 7 × force + k]`, kept within 0..999999 (`ADDITEM@0x29`..`0xdc`); ADDLEGSTOCK, MAP, ATLAS and SHOWDIALOG read it. |
| `G[0x514fc3]` | 1 |  | 14 | 1..83 | The MAINIT magic the item teaches: the rings 1, 4, 7, 10, 13, 16, the 聘石 21..24, the medals 25 and 26, `$2$`'s 82 and 83. AFTERMATH and GAMESTART set `G[0x33b451 + 100 × force + magic]` = 1 when they give the item (`AFTERMATH@0x23a`..`0x25b`, `GAMESTART@0x11b3`..`0x11d8`); MAP does the same at `@0xf967`, `@0x1407d`, `@0x163f6`. |
| `G[0x515793]` | 1 |  | 171 | 14967..50332092 | The item's picture: IT0001.AGF on item 1; the appends' are packed ids (16777617 on 1705). INFOIT, ITEM, SHOP, DOCK, BRIEF and SHOWDIALOG draw it. |

ADDITEM (`G[0x50f201]` item, `G[0x50f202]` count, `G[0x3518a6]` force) keeps the stock
`G[0x2f36b4 + 1000 × force + item]` within 0..999 (`ADDITEM@0xe2`..`0x15d`). The rings 1..6 and item 25 are unique: on
adding one it recounts the force's rings `G[0x1fefc4 + force]` and takes the item from every other force
(`ADDITEM@0x1cd`..`0x2e9`). When `G[0x30be80 + force]` is set it marks the item seen `G[0x34bc26 + item]` and stores
the flag in the shared profile (`ADDITEM@0x2ec`..`0x30d`). Some scenes test the cell of `G[0x514fc3]` of
one item (19, 1103, 1105, 1405, 1501, 1505 or 1605) and, when it names a magic the force has not learned, mark it
learned and announce it through SHOWDIALOG with `magic_in_play` (`SC2100@0xf9eb`..`0xfa34` on item 19's `G[0x514fd6]`,
`SC1200@0x20f8` on item 1405's). The boot leaves those seven cells 0 and no write to them was found, so as the game
ships these tests do not pass; the scenes teach their magics by other cells (`SC1520@0x39a7` …, not read).

### MAINIT (magic)

Leader `GS[0x18771]`, the name, capacity 100. 64 magics: 54 in the base layer (1..26, 51..53, 56..79, 98, 99),
`$1$MAINIT` 81, `$2$MAINIT` 82 and 83, `$3$MAINIT` 84..90. A force learns a magic (`G[0x33b451 + 100 × force + magic]`)
and a battle casts it: EXECMAGIC runs one cast of `magic_in_play` `G[0x7958c5]` at the stage `G[0x7958c6]` (1 to 5)
for the side `G[0x7958c7]`, and logs the three in its first comment (`EXECMAGIC@0x0`..`0x12`); the stage indexes the
stage arrays (`EXECMAGIC@0x3b6`, `FIELD@0x3a7b`). `G[0x7958c8]` is the unit the cast works on (`FIELD@0x18f0`,
`MAGICACT@0x33`).

The arrays lie back to back from `G[0x7958c9]` to `G[0x797614]`; INIT2's `G[0x797616]` follows. The
strings run from `GS[0x18771]` to ESINIT's `GS[0x18839]`. INFOMA's labels give the small codes their meaning: it sets
its strings at `INFOMA@0x0`..`0x41` and draws `local-string base + value` for each (`INFOMA@0xe15`..`0xea6`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x18771]` | 1 |  | 64 | フォルティスの転移 / 風変の帆走 / 霞隠れの隠密 | The name (INFOMA, EXECMAGIC `@0xb92`, FIELD, MAGICEDIT, SHOWDIALOG, TACTICS). |
| `GS[0x187d5]` | 1 |  | 62 | 味方部隊を戦場の任意の場所へ移動 … | The one-line description (INFOMA `@0x10fb`, EXECMAGIC `@0xba2`, FIELD, MAGICEDIT, TACTICS). |
| `G[0x7958c9]` | 1 |  | 10 | 1..3 | The append that adds the magic: 1 on `$1$`'s 81, 2 on `$2$`'s 82 and 83, 3 on `$3$`'s 84..90, which each fragment writes before the name (`$1$MAINIT@0x0`, `$2$MAINIT@0x0`, `$3$MAINIT@0x0`). FIELD (`@0x8009`) and MAGICEDIT (`@0x1353`) read it; what for is not read. |
| `G[0x79592d]` | 1 |  | 62 | 1 | 1 when the magic has a book entry: INFO counts these and marks each seen, `G[0x34c522 + magic]` = 1 (`INFO@0x545`..`0x56d`); INFOMA lists them (`@0x988`). |
| `G[0x795991]` | 1 |  | 64 | 10..990 | The book order (INFOMA `@0x956`). |
| `G[0x7959f5]` | 1 |  | 64 | 1×32, 2×5, 3×23, 4×2, 5×2 | The kind: 1 攻撃 attack, 2 回復 healing, 3 補助 support, 4 移動 movement (1 and 68); 5, the summons 98 and 99, has no label. EXECMAGIC ends at once on 0 (`EXECMAGIC@0x13`..`0x28`). Many readers (FIELD, COUNTMAGTARGET, DRAWCMD, BRIEF, RTN_A019, RTN_A103). |
| `G[0x795a59]` | 1 |  | 64 | 1×30, 2×20, 3×10, 4×4 | The side it acts on: 1 敵 enemy, 2 味方 ally, 3 全体 all, 4 特殊 special (`INFOMA@0xe81`). EXECMAGIC, COUNTMAGTARGET, FIELD read it. |
| `G[0x795b21]` | 1 |  | 64 | 1×55, 2×2, 3×7 | How it is aimed: 1 チャージ charge, 2 ドラッグ drag, 3 ライン line (`INFOMA@0xe2c`). With 2 EXECMAGIC picks the units near the dragged point (`EXECMAGIC@0xe4`..`0x19c`) and draws from it (`@0x1048`). |
| `G[0x795b85]` | 1 |  | 62 | 1×41, 2×16, 3, 4, 5×3 | The area: 1 円 circle, 2 全体 all, 5 追尾 homing (`INFOMA@0xe98`); with 5 EXECMAGIC takes the point from the unit `G[0x79edbe]` (`EXECMAGIC@0x6b`..`0xdf`). 3 and 4 have no label. The RTN_A routines test it first (`RTN_A008@0x0`). |
| `G[0x795abd]` | 1 |  | 64 | 1..8 | The cost: FIELD offers the magic only while it is at most the pool `G[0x79e413]` (`FIELD@0xfd7`..`0xfe5`); INFOMA draws as many marks (`@0xf7b`..`0xfbd`), DRAWCMD too. |
| `G[0x795be9]` | 1 |  | 46 | 100..900 | A size: EXECMAGIC takes ± 5 × it around the point (`EXECMAGIC@0x40`..`0x66`); COUNTMAGTARGET `@0x1e`. |
| `G[0x795c4d]` | 6 | 0..4 | 64 | 200..5500 | A value per stage, stages 1..5 in columns 0..4: FIELD counts the stages by the nonzero columns (`FIELD@0x10e8`..`0x1109`) and reads them in the cast (`@0x3142`, `@0x32a2`, `@0xad56`); INFOMA draws a stage's line only where it is nonzero (`@0xecc`). |
| `G[0x795ea5]` | 6 | 1..5 | 50 | -15..9999 | The stage's effect value (column = stage), drawn as four digits (`INFOMA@0xef3`); EXECMAGIC `@0x3b6`, FIELD `@0x2add`. |
| `G[0x7960fd]` | 6 | 1..5 | 35 | 3000..20000 | The stage's duration: INFOMA says 継続 (lasting) when stage 1 has one and 瞬時 (instant) when not (`@0xe59`..`0xe73`), and draws it as five digits (`@0xf20`); FIELD `@0x3a7b`, `@0x99a6`. |
| `G[0x7963b9]` | 1 |  | 18 | 20..60 | When set INFOMA says 一定 (fixed) instead (`@0xe43`..`0xe51`); FIELD `@0x43d9`..`0x4416`. |
| `G[0x79641d]` | 9 | 1..8 | 14 | 1 | Flags in columns 1..8, read at `FIELD@0x2acb`; not read further. |
| `G[0x7967a1]` | 1 |  | 63 | 11..701 | The BTANINIT2 battle animation of the cast: EXECMAGIC puts it in `G[0x601eda]` (`EXECMAGIC@0xd36`..`0xd3d`) before DRAWEFFECT. |
| `G[0x796805]` | 1 |  | 8 | 15104..15112 | A picture (AM043B.AGF..), with a frame size `G[0x796869]`, `G[0x7968cd]`, a sheet `G[0x796931]` × `G[0x796995]` and a frame count `G[0x7969f9]` (4 × 2 = 8, 8 × 2 = 16): an animation FIELD plays at `@0x9610`..`0x9722` and EXECMAGIC loads (`@0x19f`). `G[0x796a5d]` (1) and `G[0x796ac1]` (200) beside them, written for one magic each, are read there too. |
| `G[0x796b25]` | 2 | 0..1 | 4 | 14606..14667 | Two cut-in pictures (CI029A.AGF..) with an x `G[0x796bed]`, a y `G[0x796c51]`, 1 in `G[0x796cb5]` and 20..25 in `G[0x796d7d]`, read at `EXECMAGIC@0x6e2`..`0x758`; a third picture `G[0x796d19]` (15107, 15108 on two magics) at `EXECMAGIC@0x74a`, `@0x80e`. Not read further. |
| `G[0x796de1]` … `G[0x79754d]` | 1 or 2 |  | 1..54 | small | Twelve arrays the cast's internals read: `G[0x796de1]` 10..40 and `G[0x796e45]` 1000..30000 (FIELD `@0x3198`, `@0x38b4`), `G[0x796ea9]` (FIELD `@0x3439`), the pairs `G[0x796f0d]`, `G[0x796fd5]`, `G[0x79709d]`, `G[0x797165]`, `G[0x79722d]`, `G[0x7972f5]` (FIELD `@0x32be`..`0x36e5`) and `G[0x7973bd]`, `G[0x797485]`, `G[0x79754d]` (COUNTMAGTARGET `@0x162`..`0x26e`). `G[0x797165]`, `G[0x79722d]` and `G[0x7972f5]` are written for one magic each, `G[0x79754d]` (3000) for 8, 16 and 85. Not read further. |

Some arrays have too few records for the layout tool to place: it reads `G[0x79722d]` (stride 2, written for magic 3
only, `MAINIT@0xfa`) off the grid as `G[0x79721e]` stride 7, and leaves the cells of `G[0x796355]`, `G[0x796a5d]`,
`G[0x796ac1]`, `G[0x796d19]`, `G[0x797165]`, `G[0x7972f5]` and `G[0x79754d]` outside every array; the leader declares
them. `G[0x796355]` holds -3..5 on 18 magics, read at `FIELD@0x4439`; not read further.

### MAGICACT (the per-magic action chain)

MAGICACT is not a table: it is a hook chain of scripts that do a cast's own work. INIT2 puts MAGICACT in slot 0 of
`G[0x7d1ac2]` (`INIT2@0x1b1`); `$1$AUTORUN` puts `$1$MAGICACT` in slot 1 and `$3$AUTORUN` `$3$MAGICACT` in slot 3
(`$1$AUTORUN@0xcb`, `$3$AUTORUN@0xcb`). EXECMAGIC walks it after DRAWEFFECT has played the animation: slots 0 to 31,
`call-script` on each nonzero (`EXECMAGIC@0x11ca`..`0x1202`). Each script branches on `magic_in_play` `G[0x7958c5]`:

- MAGICACT has cases 1 and 68 (the teleport: when the target unit `G[0x7958c8]` is marked 2 or more it moves it to
  the dragged point `G[0x79ed89 + 2 × side + 1]`, `G[0x79ed8f + …]`, `MAGICACT@0x33`..`0x71`), 2 (a direction from
  the drag, into `G[0x79d290]`, `G[0x79d291]`, `@0x79`..`0x147`), 8, 16 and 73, 17, 18 and 20 (`MAGICACT@0x0`..`0x2e`).
  Cases 8 to 20 walk the units whose `G[0x7a0c68 + unit]` holds the magic (`@0x16c`, `@0x1b0`, `@0x1f4`, `@0x31b`);
  case 17 reads MNINIT's routines `G[0x515f64]` (`@0x2a9`, `@0x2c9`). What each does to them is not read.
- `$1$MAGICACT` has no case. `$3$MAGICACT` has 84 and 86, which set bit 0 or bit 1 of `G[0x79f778 + unit]` on each
  unit whose `G[0x7a0c68 + unit]` holds the magic (`$3$MAGICACT@0x10`..`0x92`).

A magic with no case has only the common work of EXECMAGIC and FIELD.

### RSINIT (ruses)

Leader `GS[0x1bbfc]`, the name, capacity 100. 23 ruses in the base layer: 1..11, 21, 22, 26, 27, 31, 32, 36, 37, 41, 42,
46, 47. A ruse is played on the world map from a card (an ITINIT item 401..447) and costs resources. RUSE lists them,
runs the RUSESEEK chain and charges the cost; RUSEACT ("RUSESEEK and RUSEACT" below) and MAP carry it out.

The arrays lie back to back from `G[0x7bce1e]` to `G[0x7bdc91]`. The strings run from `GS[0x1bbfc]`
to `GS[0x1bdef]`. Most fields describe the animation MAP plays (`MAP@0x246b0`..`0x24778`), the same shape as BTANINIT's
effects: a sheet of columns × rows frames, played over a length.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x1bbfc]` | 1 |  | 23 | 砲撃戦 / 動静偵察 / 巨大岩配置 | The name (INFORS `@0xc4f`, `@0xe4d`). |
| `GS[0x1bc60]` | 4 | 0..3 | 23 | 隣接海域に居る敵勢力に… | Four description lines (INFORS `@0xe5d`.., RUSE `@0x10ff`..). |
| `G[0x7bce1e]` | 1 |  | 23 | 1 | 1 when the ruse has a book entry: INFO counts these and marks each seen, `G[0x34c3f6 + ruse]` = 1 (`INFO@0x40a`..`0x44c`); INFORS lists them (`@0x92d`). |
| `G[0x7bce82]` | 1 |  | 14 | 1, 2, 4, 5, 8 | Bits of what the ruse picks: RUSE masks 0xc, 0x2 and 0x1 into `G[0x7bdc92]` (`RUSE@0x628`..`0x66d`); MAP (`@0x12bd2`..) and RSRTN (`@0x21e`..) read it. The bits are not read further. |
| `G[0x7bcf4a]` | 1 |  | 3 | 10, 20, 30 | A percent: RUSEACT takes it of the zone's `G[0x34321a + zone]` from its `G[0x34327e + zone]`, not below 0 (`RUSEACT@0x52d`..`0x57a`). On 27, 31, 42. |
| `G[0x7bcfae]` | 1 |  | 8 | 1, 3 | The turns the ruse lasts: RUSEACT adds it to the force's `G[0x310d04 + 100 × force + ruse]` (`RUSEACT@0x89b`, `@0x94f`..`0x96c`); a ruse with none gets 1 turn (`RUSEACT@0x976`..`0x981`). |
| `G[0x7bd076]` | 1 |  | 23 | 10 | Not read. |
| `G[0x7bd0da]` | 7 | 0..6 | 22 | 50..900 | The cost in each of the seven resources: RUSE reads it (`RUSE@0x88e`), INFORS draws it (`@0xd82`), RSRTN and RUSEACT read it (`RUSEACT@0x2e`). |
| `G[0x7bd396]` | 1 |  | 23 | 401..447 | The card, an ITINIT item: RUSE offers the ruse only while the player's force holds one, `G[0x2f36b4 + 1000 × G[0xb19a] + card]` (`RUSE@0x72d`..`0x762`); INFORS draws its name (`@0xe71`). |
| `G[0x7bd3fa]` | 3 |  | – | – | Three flags that must be set, `G[0x13b9 + value − 1]` = 1 (`RUSE@0x780`..`0x7b9`). No ruse writes them. |
| `G[0x7bd526]` | 3 |  | – | – | Three flags that must be clear (`RUSE@0x7da`..`0x80b`). No ruse writes them. |
| `G[0x7bd652]` | 1 |  | 23 | 11036..15269 | The animation's picture (AM804A.AGF on 1), loaded as texture 0xa3 (`MAP@0x246b0`..`0x246be`; `@0x243f4`). |
| `G[0x7bd6b6]` | 1 |  | 23 | 2 | Not read. |
| `G[0x7bd71a]` | 1 |  | 31, 32 | 1 | The draw mode, the first operand of `gfx-draw-color` (`MAP@0x24753`). |
| `G[0x7bd77e]`, `G[0x7bd7e2]` | 1 |  | 23 | 80..252, 104..680 | The frame's width and height, drawn centred (`MAP@0x246c5`..`0x246ef`). |
| `G[0x7bd846]`, `G[0x7bd8aa]` | 1 |  | 23 | 3..8, 2..6 | The sheet's columns (`MAP@0x24771`) and rows (not read). |
| `G[0x7bd90e]`, `G[0x7bd972]` | 1 |  | 23 | 10..30, 300..900 | The frame count and the length (`MAP@0x2476a`, `@0x24763`, into `animate-gfx-srcrect-target`). |
| `G[0x7bd9d6]`, `G[0x7bda3a]` | 1 |  | 1, 17 | 30; -290..20 | The x and y offset of the centre (`MAP@0x2473c`..`0x2474a`). |
| `G[0x7bda9e]` | 1 |  | – | – | The scale change, read (`MAP@0x24717`..`0x24733`) and never written. |
| `G[0x7bdb02]`, `G[0x7bdb66]` | 1 |  | 23 | SE075.WAV …; 200 | The sound and its delay (`MAP@0x244d7`..`0x244f8`). |
| `G[0x7bdbca]` | 1 |  | 3, 36 | 2, 1 | On 巨大岩配置 and 竜巻招聘, RUSEACT puts it in the world cell `G[0x1fc33b + G[0x7bdc93]]` (`RUSEACT@0x92e`..`0x94a`); what that cell means is not read. |
| `G[0x7bdc2e]` | 1 |  | 23 | 15220..15271 | The card's picture (RS001.AGF..RS047.AGF): RUSE lists only ruses with one (`RUSE@0x6f9`) and draws it (`@0xf22`). |

RUSE walks the RUSESEEK chain as `G[0x7d1ae2 + 2 × slot]`, slots 0..31 (`RUSE@0x8c7`..`0x904`), so RUSEACT in
`G[0x7d1ae3]` is the second cell of slot 0's pair, not slot 1. The ruse in work is `G[0x7bcdb9]` (`RUSE@0x6a8`,
`@0x846`). The turns a ruse has left for a force are `G[0x310d04 + 100 × force + ruse]`: RUSE does not offer a
ruse that still has some (`RUSE@0x857`..`0x870`), MAP counts them down (`MAP@0x12b73`..`0x12bcd`), and SENSEEVIL reads
ruse 10 危険種呼寄せ's (ELINIT below).

### FOINIT (formations)

Leader `GS[0x18767]`, the name, capacity 10. Six named formations 1..6 (基本陣形, 突撃陣形, 包囲陣形 …) in the base
layer, and formation 0, which each of the three fragments writes alike, with no name and the slots of 6 強襲陣形. A
formation places a side's six units: `G[0x79e3fb + side]` holds each side's (FIELD sets both to 1 at `FIELD@0x22c`,
`@0x231`; MAP, BRIEF and TOURNEY index them too), and FIELD copies the one in work to `G[0x79569e]` (`FIELD@0x1c08`,
`@0x3c47`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x18767]` | 1 |  | 1..6 | 基本陣形 / 突撃陣形 / 包囲陣形 | The name. |
| `G[0x79569f]` | 12 | 0..11 | 0..6 | 2..17 | The slot's column, `12 × formation + 6 × side + slot`: FIELD sets the unit's x to it × 1000 + 500 (`FIELD@0x2180`..`0x21a7`). Side 0's slots lie right (15..17 in 基本陣形), side 1's left. Copied from inline arrays (FOINIT@0x5). |
| `G[0x795717]` | 12 | 0..11 | 0..6 | 4..14 | The slot's row, the unit's y the same way (`FIELD@0x21ae`..`0x21d5`). |
| `G[0x79578f]` | 6 | 0..5 | 0..6 | 1, 2 | The slot's facing: FIELD sets `G[0x79f7f0 + unit]` to it + 2 × side, mod 4 (`FIELD@0x21dc`..`0x21fc`). |
| `G[0x7957cb]` | 6 | 0..5 | 0..6 | 1, 2 | The unit's idle motion: FIELD copies it to `G[0x79f688 + unit]` (`FIELD@0x2203`..`0x2215`), and its idle step takes one of two motions by it (`FIELD@0x69a1`..`0x69f5`). |
| `G[0x795807]` | 10 | 1..6 | 2..6 | 110 | The matchup grid AFINIT writes (above). |
| `G[0x79586b]` | 9 | 1..8 | 2..6 | 80..135 | The stat percents AFINIT writes (above). |

The layout tool reads `G[0x7957cb]` as `G[0x7957d1]` stride 5, off the grid; the leader declares it. The run ends at
`G[0x7958c4]`; `G[0x7958c5]` is MAINIT's `magic_in_play`.

### ELINIT (encounters: a fleet that breaks into a battle)

Leader `G[0x7909be]`, the special fleet, capacity 100. 31 encounters: 1..13, 21..30 and 41..47 in the base layer, 51
from `$3$ELINIT`. An encounter is a chance that an EBINIT fleet joins a battle. FIELD calls SENSEEVIL as a battle
starts (`FIELD@0xb34`); SENSEEVIL walks ids 1..99 and keeps the first whose conditions all hold in `G[0x10806]`
(`SENSEEVIL@0x0`..`0x233`), which lies below the prefix, so a save keeps it. FIELD then sets the fleet up as unit 21
(`FIELD@0xb3e`..`0xb72`) and lets it enter when its time has run (below).

The arrays lie back to back from `G[0x7909be]` to `G[0x791129]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x7909be]` | 1 |  | 31 | 9×13, 10×10, 17×7, 37 | The EBINIT fleet. SENSEEVIL skips an id with none, and one whose fleet has bits 0 and 1 of `G[0x1fee97 + fleet]` set (`SENSEEVIL@0x47`..`0x6a`); FIELD sets `G[0x79112a]` to it (`FIELD@0xb3e`..`0xb45`). |
| `G[0x790a22]` | 1 |  | 31 | 1×30, 26 | The world: when not 0 it must equal `current_world` `G[0x107f7]`, or SENSEEVIL returns (`SENSEEVIL@0x6b`..`0x8e`). |
| `G[0x790a86]` | 1 |  | 30 | 64..173 | Must equal `G[0x10807]` (`SENSEEVIL@0x8f`..`0xb2`), the index MAP uses for the zone's harvest `G[0x60771a + 3 × G[0x10807]]` (`MAP@0x1544c`): the zone. |
| `G[0x790aea]` | 1 |  | 31 | 4..10 | The time it takes: FIELD compares its count (its `local 0xa` / 1000) with it; at half the state `G[0x79edc0]` goes to 1, at the full time to 2, which brings the fleet in (`FIELD@0x2fbe`..`0x3058`; FIELD clears `G[0x10806]` when the count runs back to 0, `@0x303d`). |
| `G[0x790b4e]`, `G[0x790bb2]` | 1 |  | 31 | 640; 290, 291, 390 | The screen x and y where the battle's fleet enters: FIELD copies them to `G[0x3518ae]`, `G[0x3518af]` and checks them against 1280 × 720 (`FIELD@0x307e`..`0x30ab`). |
| `G[0x790c16]` | 1 |  | 31 | 1 | The facing of the fleet's unit `G[0x79f7f0 + unit]` (`FIELD@0x382a`..`0x3838`). |
| `G[0x790c7a]` | 1 |  | 31 | 3, 5, 10, 25 | The chance in percent: SENSEEVIL draws `random-modulo 100` and skips the id when the draw is at least it, unless the player's force has turns of ruse 10 危険種呼寄せ left, `G[0x310d04 + 100 × G[0xb19a] + 10]` (`SENSEEVIL@0xb3`..`0xf4`). |
| `G[0x790cde]` | 1 |  | 21..30 | 118 | The forces that may meet it, as bits: the bit `G[0xb19a]` must be set (`SENSEEVIL@0xf5`..`0x11f`); 118 is forces 1, 2, 4, 5 and 6. |
| `G[0x790d42]`, `G[0x790e6e]` | 3 |  | – | – | Three flags that must be set and three that must be clear, `G[0x13b9 + value − 1]` (`SENSEEVIL@0x17f`..`0x22f`). No encounter writes them. |
| `G[0x790f9a]`, `G[0x790ffe]`, `G[0x791062]` | 1 |  | – | – | Upper bounds of `G[0xb19f]`, `G[0xb19d]` and `G[0xb19e]` (`SENSEEVIL@0x120`..`0x161`). Not written. |
| `G[0x7910c6]` | 1 |  | – | – | An upper bound of the force's ring count `G[0x1fefc4 + G[0xb19a]]` (`SENSEEVIL@0x162`..`0x17e`). Not written. |

### EBINIT (special fleets)

Leader `G[0x79112b]`, the fleet's unit, capacity 100. 42 fleets: 1..4 and 6..35 in the base layer, 36 from
`$1$EBINIT`, 37..43 from `$3$EBINIT`. ELINIT picks one into `special_fleet_in_play` `G[0x79112a]`, the cell just
before (`FIELD@0xb45`); COMMITPARTY, TOURNEY and AFTERMATH read that cell too, and who else sets it is not read.
The arrays lie back to back from `G[0x79112b]` to `G[0x791382]`; INIT2's `G[0x791384]` follows.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x79112b]` | 1 |  | 42 | 14..103 | The fleet's unit, the id SETUN keeps in `G[0x79f3e0 + unit]` (`SETUN@0x71f`..`0x739` copies it for a fleet chosen through `G[0x43e93e]`). FIELD indexes FBINIT's `G[0x784283]` (10 cells an id) with it and copies five cells to `G[0x79e406]` (`FIELD@0xacd`..`0xaf5`). `$3$READY` sets 37's to 90 + `G[0xb19a]` (`$3$READY@0x1c`). |
| `G[0x79118f]` | 1 |  | 42 | 111..1247 | An LBINIT id: FIELD copies `G[0x787bf1 + 6 × it]` to `G[0x79edbf]` (`FIELD@0xb54`..`0xb66`). |
| `G[0x7911f3]` | 1 |  | 9, 10, 15, 37 | 11, 13, 15, 261 | The item won: when the fleet's `G[0x1fee97 + fleet]` & 7 is 3 (bits 0 and 1, which COMMITPARTY sets, and not bit 2), AFTERMATH gives it to the player's force, teaches the magic it carries, and sets bit 2, so it is won once (`AFTERMATH@0x1e8`..`0x29a`). |
| `G[0x791257]` | 1 |  | 42 | 20, 21, 23 | The music of a battle the fleet is in: FIELD copies it to `G[0x79d28c]` (`FIELD@0xac1`..`0xac8`) and plays it, 17 or 18 when 0 (`FIELD@0xc2c`..`0xc59`). |
| `G[0x7912bb]`, `G[0x79131f]` | 1 |  | 42 | 640 or 240..336; 290 or 194..423 | The screen x and y where its fleet appears, turned into the unit's position (`FIELD@0x9e2`..`0xaba`). |

### ESINIT (battle result points)

Leader `GS[0x18839]`, the name, capacity 50 (CALCEST sorts 50 ids, `CALCEST@0x22`). 17 entries in the base layer. At a
battle's end CALCEST scores each side: an entry counts when its point for the side's column is nonzero and its
condition holds, and the side's points `G[0x79f340 + 7 × side + n]`, entries `G[0x79f34e + 7 × side + n]`, total
`G[0x79f33c + side]` and count `G[0x79f33e + side]` collect them (`CALCEST@0x86`..`0x146`). RESULT draws the names
(`RESULT@0x14df`) and the total (`@0x6ea`); MAP reads the total (`@0x14686`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x18839]` | 1 |  | 17 | 軍団戦勝利 / 甲板戦勝利 / 砲撃戦勝利 | The name of the result. |
| `G[0x79768c]` | 1 |  | 17 | 10..170 | The order CALCEST takes them in (`CALCEST@0x22`). |
| `G[0x7976be]` | 8 | 0..7 | 17 | -32..8 | The points, column `2 × battle kind + 1 when the side is not G[0x346160]` (`CALCEST@0x5b`..`0xbf`): the kind `G[0x346168]`, 0 to 2, or 3 when `G[0x346248]` is set. The 勝利 rows fill the even columns and the 敗北 rows the odd ones, so `G[0x346160]` is the winning side; 軍団戦, 甲板戦, 砲撃戦 and 遺跡戦 are kinds 0 to 3 by the names of 1..4. |

CALCEST's conditions (`CALCEST@0x14c`..`0x258`): entries 5, 6 and 11..14 test the side's cells `G[0x34616f + side]`,
`G[0x34616c + side]`, `G[0x346172 + side]` and `G[0x346169 + side]`; 15..17 (覇気Ⅰ..Ⅲ) count only when the side's
force has DVINIT device 4 覇気 at level 1, 2 or 3, `G[0x3408b2 + 100 × force + 4]` (`CALCEST@0x228`..`0x24f`); the
others always count.

### RTINIT (battle routines)

Leader `G[0x5168c8]`, the step's order, capacity 100000 in rows of 100: a cell is `100 × routine + step`. 9 routines,
1 to 9, with 32 steps, in the base layer. A unit's routine `G[0x79f660 + unit]` comes from MNINIT's
`G[0x515f64 + 6 × G[0x515f63] + order]`, the order being the side's `G[0x79e3fe + side]` (`FIELD@0x1ef5`..`0x1f3a`).

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x5168c8]` | 1 |  | 32 | 10..60 | The step's order: UNRTN sorts the routine's 100 steps by it (`UNRTN@0x247`..`0x263`). |
| `G[0x52ef68]` | 1 |  | 32 | 1, 21..23, 31..34, 41, 42, 52, 53, 55, 91, 92 | The rule. UNRTN keeps the script of rule n in `local 0xd8 + n` (`UNRTN@0x0`..`0x50`: 1 RTN_U001, 11 RTN_U011, 21..23 RTN_U021..RTN_U023, 32..34 RTN_U032, 41 and 42 RTN_U041, 51..55 RTN_U051..RTN_U055, 91 RTN_U091, 92 RTN_U092) and runs it (`UNRTN@0x2b8`..`0x2cd`); rule 31 has no script. Then, unless the rule set bit 16 of `routine_step_result` `G[0x5168c7]`, UNRTN acts on the step (`UNRTN@0x2d0`..`0x34c`). A step with rule 0 is skipped (`UNRTN@0x2a5`). Every routine ends with rule 1. |

UNRTN runs from FIELD (`FIELD@0x2c05`) for the unit `G[0x79f367]`; `G[0x5168c5]` is the routine and `G[0x5168c6]` the
step in play (`UNRTN@0x24e`, `@0x290`). Before the steps it runs RTN_U091 (`local 0x133`) when the side's order
`G[0x79e3fe + side]` is 0 and the ratio `100 × G[0x79f480 + unit] / G[0x79f4a8 + unit]` falls below
`G[0x516220 + 2 × G[0x7a0380 + unit]]`, an array of another table (`UNRTN@0x144`..`0x1bf`). The world map's
routines (MVRTN, SMVRTN, RSRTN, SATRTN, the RTN_M, RTN_S and RTN_A rules) read no RTINIT array.

### BTANINIT2 (battle animations)

Leader `G[0x601edd]`, the effects, stride 7, capacity 1000. 63 animations: 59 in the base layer (11..441), 501 from
`$1$`, 601 and 602 from `$2$`, 701 from `$3$`. MAINIT's `G[0x7967a1]` names a magic's. The arrays lie back to back,
from `G[0x601edd]` to `G[0x605974]`; BTANINIT's slots follow.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x601edd]` | 7 | 0..6 | 63 | 11..701 | The effect in each slot 0..6, a BTANINIT effect id; 0 leaves the slot empty. DRAWEFFECT puts it in `G[0x601ed8]` and walks the BTANINIT chain to fill the slot (`DRAWEFFECT@0xf8`..`0x164`). |
| `G[0x603a35]` | 7 | 0..6 | 59 | 100..1000 | The slot's start, in ms after the animation starts: the first operand of `animate-gfx-srcrect-target` (`DRAWEFFECT@0x285`..`0x2ac`) and the sound's delay base (`@0x57e`..`0x597`); with the effect's length it sets when the animation ends (`@0x167`..`0x19c`). |
| `G[0x60558d]` | 1 |  | 61 | 200..1250 | The animation's length: DRAWEFFECT (`@0x61`, 0 when `G[0xa9bd]` bit 2 is set) and EXECMAGIC's fades (`@0x1023`, `@0x1193`, `@0x11a5`). |

Slots 0 and 1 draw at the screen's centre (640, 291), slots 2 and 3 at the point `G[0x601edb]`, `G[0x601edc]` that
EXECMAGIC sets, and slots 4 and up on the units marked in `G[0x6059d7 + unit]`: slots 4 and 5 on each unit marked 1
or more, slot 6 on each marked 2 or more (`DRAWEFFECT@0x1cb`..`0x54c`, the test at `@0x3ca`..`0x3fb`). DRAWEFFECT
plays slots 0 to 5, and slot 6 only when some unit's mark is 3 or more (`DRAWEFFECT@0x6d`..`0xb4`, `@0xea`).

### BTANINIT (battle effects, on demand)

BTANINIT is a hook chain: INIT2 puts BTANINIT in slot 0 of `G[0x7d1a62]` (`INIT2@0x19d`), `$1$AUTORUN`, `$2$AUTORUN`
and `$3$AUTORUN` their fragments in slots 1, 2 and 3 (`@0xb7` each). DRAWEFFECT walks the slots for each effect slot,
until the slot's picture is set (`DRAWEFFECT@0x11a`..`0x164`). Each script tests the effect `G[0x601ed8]` against its
ids in turn (`BTANINIT@0x0`, `@0xa3`, …) and writes the effect slot `G[0x601ed9]`'s cells. The base has 75 effects
(11..441), `$1$` 501 and 502, `$2$` 601 and 602, `$3$` 701.

The record is the effect slot, 0 to 6; DRAWEFFECT clears all fourteen arrays first (`DRAWEFFECT@0x0`..`0x41`). Each
array is 7 cells, from `G[0x605975]` to `G[0x6059d6]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x605975]` | 1 |  | 0..6 | 0x2ab6.. | The picture, loaded as texture 0xb6 + slot (`DRAWEFFECT@0x1a1`..`0x1c4`). |
| `G[0x60597c]` | 1 |  | 0..6 | 2 | Not read. |
| `G[0x605983]` | 1 |  | 0..6 | 1 | The draw mode, the first operand of `gfx-draw-color` (`DRAWEFFECT@0x275`); written by 28 effects. |
| `G[0x60598a]`, `G[0x605991]` | 1 |  | 0..6 | 200, 220 on 11 | The frame's width and height, drawn centred (`DRAWEFFECT@0x1e7`..`0x21f`). |
| `G[0x605998]`, `G[0x60599f]` | 1 |  | 0..6 | 4, 4 on 11 | The sheet's columns (`DRAWEFFECT@0x2a5`) and rows (not read). |
| `G[0x6059a6]` | 1 |  | 0..6 | 16 on 11 | The frame count (`DRAWEFFECT@0x29e`). |
| `G[0x6059ad]` | 1 |  | 0..6 | 480 on 11 | The length in ms (`DRAWEFFECT@0x297`, `@0x167`..`0x19c`). |
| `G[0x6059b4]`, `G[0x6059bb]` | 1 |  | 0..6 | 0, -60 on 11 | The x and y offset of the centre (`DRAWEFFECT@0x25e`..`0x26c`). |
| `G[0x6059c2]` | 1 |  | 0..6 |  | The scale change: drawn at 100 + it percent (`DRAWEFFECT@0x239`..`0x255`); written by 33 effects. |
| `G[0x6059c9]`, `G[0x6059d0]` | 1 |  | 0..6 | 0x2ab7 on 11 | The sound and its delay after the slot's start (`DRAWEFFECT@0x54f`..`0x597`); written by 59 and 11 effects. |

`G[0x6059d7 + unit]` (40 cells, EXECMAGIC clears it at `@0x2f`) is the cast's mark on each unit, not BTANINIT's.

### The battle units

The consumers above index the battle's units, 40 slots (the loops run 1 to 39: `SETSSBONUS@0x88`, `UNRTN@0x1d8`). All
lie above the prefix (from `G[0x79eeca]`), so a save keeps no battle in progress. SETUN fills a unit from its class
(`G[0x79f367]` is the unit in work); FIELD places it from the formation.

| cells | holds | written by | read by |
|---|---|---|---|
| `G[0x79f3b8 + unit]` | the side, 0 or 1 | not read | SETSSBONUS, FIELD, UNRTN |
| `G[0x79f3e0 + unit]` | the unit's id (EBINIT's first field for a special fleet) | SETUN@0x80, @0x732 | DRAWUNITINFO@0xa0e, MAP |
| `G[0x79f610 + unit]`, `G[0x79f638 + unit]` | the SKINIT skill and its level | SETUN@0x2ec..0x37a | FIELD@0x279e, DRAWUNITINFO, BRIEF, CLASSCHANGE |
| `G[0x79eeca + 9 × unit + k]` | nine stats: 1 attack, 2 defence, 4 move speed (by SETSSBONUS's skills 1..3) | SETSSBONUS adds; the fill is not read | FIELD |
| `G[0x79f660 + unit]` | the RTINIT routine | FIELD@0x1f33 | UNRTN@0x247, EXECMAGIC@0x530 |
| `G[0x79f688 + unit]` | the idle motion, FOINIT's | FIELD@0x2215 | FIELD@0x69a1 |
| `G[0x79f7a0 + unit]`, `G[0x79f7c8 + unit]` | x and y, in thousandths of a cell | FIELD@0x21a7, @0x21d5, MAGICACT | DRAWEFFECT, EXECMAGIC |
| `G[0x79f7f0 + unit]` | the facing, 0..3 | FIELD@0x21fc, @0x3838 | FIELD |
| `G[0x79f368 + unit]`, `G[0x79f778 + unit]` | flag words (UNRTN sets and clears bits of the first; bit 2 of the second skips the skill bonus) | UNRTN, `$3$MAGICACT` | FIELD, UNRTN |
| `G[0x7a0c68 + unit]` | the magic acting on the unit | not read | MAGICACT, `$3$MAGICACT`, UNRTN@0x3b3 |
| `G[0x79e3fb + side]` | the side's FOINIT formation | FIELD@0x22c, @0x231 (both 1) | FIELD@0x7ec, @0x2968, MAP, BRIEF, TOURNEY |

### After the battle (RESULT and AFTERMATH)

FIELD starts a battle by setting `battle_winner` `G[0x346160]` to -1 (`FIELD@0x84`..`0x93`) and clearing the
legions' battle cells, `battle_unit_experience_gains` `G[0x79e41d]` and `battle_legion_unit_flags` `G[0x79e8cd]`, both
[200][6] by legion and slot (`FIELD@0x54`..`0x67`). The legions of each side are `battle_side_legions` `G[0x79f0db]`
[2][200], `battle_side_legion_counts` `G[0x79f333]` of them. Once a side has won, FIELD sets the winner: 0 the first
side, 1 the second, 2 neither (`FIELD@0x53d0`..`0x5496`). COMMITPARTY sets each unit's gain from the battle, at most
500, for a unit whose flags have `0x10000`; the flag `0x2` halves it and `0x4` keeps three quarters of it
(`COMMITPARTY@0x4fb`..`0x58c`).

After RESULT (`FIELD@0xcdd3`), which shows each unit's gain, FIELD calls AFTERMATH (`FIELD@0xcf29`); RESULT calls it
too, at its exit (`RESULT@0x2364`), and the debug battle of `port/sankai-debug-battle.steps` ran it once. For each
legion of the first side (row 0 of `battle_side_legions`, `battle_side_legion_counts`' first cell of them), and each
of its units with the flag `0x10000`, AFTERMATH adds the gain to `legion_unit_experience`
`G[0x344798]` [200][6], raises `legion_unit_levels` `G[0x3442e8]` by each 100, up to the class's `class_max_levels`
`G[0x45bdfe]`, and keeps the rest, or 0 at the highest level (`AFTERMATH@0x20`..`0x105`). A won battle's rewards
follow, and need `battle_winner` 0 (`AFTERMATH@0x1da`). The experience, the levels and the winner lie below the
prefix, so a save keeps them; the battle's own cells lie above it.

### What is saved

- **Not saved:** every array of AFINIT, SKINIT, DVINIT, ITINIT, MAINIT, RSINIT, FOINIT, ELINIT, EBINIT, ESINIT, RTINIT
  and BTANINIT2, BTANINIT's slots, the battle units and the cells in work (`G[0x50e196]`, `G[0x50f201]`,
  `G[0x7958c5]`.., `G[0x79112a]`, `G[0x601ed8]`..): all above the prefix, rebuilt at every boot and every load.
- **Saved, fed by these tables** (below the prefix):

| cells | holds | written by | read by |
|---|---|---|---|
| `G[0x2f36b4 + 1000 × force + item]` | the item stock, 0..999 | ADDITEM | RUSE@0x742, SETCC@0x7e, GAMECLEAR@0x14e1 |
| `G[0x1ff08c + 7 × force + k]` | the seven resources, 0..999999 | ADDITEM (kind 5 items) | GAMESTART@0xe11, GAMECLEAR@0x14b3 |
| `G[0x1fefc4 + force]` | the rings held | ADDITEM@0x1f7.. | SENSEEVIL@0x169 |
| `G[0x13b9 + 9000 + item]` | set once a force with `G[0x30be80 + force]` holds a kind 1 or 2 item | ADDITEM@0x1ba, GAMESTART@0xe9e | not read here (`G[0x13b9]` are the flags ELINIT and RSINIT test) |
| `G[0x33b451 + 100 × force + magic]` | the magics learned | AFTERMATH@0x286, GAMESTART@0x11d8, MAP, the scenes (`SC2100@0xfa24` …) | the scenes, MAGICEDIT@0xcbd, GAMECLEAR@0x150f |
| `G[0x3408b2 + 100 × force + device]` | the device levels, 0..3 | SETSHIP@0x4a3..0x4c0 | CALCEST, ADDLEGSTOCK, AFTERMATH |
| `G[0x310d04 + 100 × force + ruse]` | the ruse's turns left | RUSEACT@0x96c, @0x981; MAP@0x12ba2 counts down | RUSE@0x857, SENSEEVIL@0xc1, FIELD@0x28a9 |
| `G[0x9ddf + k]` | the top material grade seen for each resource | MAP@0x154d1 | MAP |
| `G[0x10806]` | the ELINIT encounter on its way | SENSEEVIL@0x233, FIELD@0x303d | FIELD |
| `G[0x1fee97 + fleet]` | an EBINIT fleet's state bits | COMMITPARTY@0xa2 (bit 0), @0xf0 (bit 1); AFTERMATH@0x29a (bit 2) | SENSEEVIL@0x4e, AFTERMATH@0x1ef, FIELD@0x9ba, SETUN@0x79d |
| `G[0x34bc26 + item]` | the item seen; also kept in the shared profile | ADDITEM@0x2fa (with `store-shared-profile-int`) | INFO@0x3b1 (`load-shared-profile-int`), INFOIT |
| `G[0x34c3f6]`, `G[0x34c45a]`, `G[0x34c4be]`, `G[0x34c522]` + id | the ruse, skill, device and magic seen | INFO (all listed ids at once) | INFO, the books |

- **Kept in the shared profile** across playthroughs: the item seen flags (above), and the resources, the stock and
  the learned magics of a cleared game's force (`GAMECLEAR@0x14b3`, `@0x14e1`, `@0x150f`). GAMESTART loads back the
  resources, the stock of only the items with `G[0x50f9d3]`, and the magics (`GAMESTART@0xe11`, `@0xe4d`, `@0xed1`).

## Factions, legion sets and the battle field

INIT2 builds two of these four tables at boot: FBINIT and LBINIT, the 12th and 13th of its 41 calls (`INIT2@0xe6`..
`0x15e`); the appends' `$1$`, `$2$` and `$3$` fragments add records after the base's. The other two are on demand:
FIINIT is in slot 0 of the chain `G[0x7d1962]` (`INIT2@0x175`, `mov … 0x3e6b`) and FMINIT in slot 0 of `G[0x7d1982]`
(`INIT2@0x17a`, `0x3e6c`); `$1$AUTORUN@0x8f`/`0x94` put `0x10000f8` and `0x10000f9` in their slot 1, `$2$AUTORUN` puts
`0x200002e` and `0x200002f` in slot 2, and `$3$AUTORUN` puts `0x30000c2` and `0x30000c3` in slot 3. `$2$FIINIT` and
`$2$FMINIT` hold only an exit.

None of the four is what its file name suggests on its own. FBINIT is the factions (勢力: pirate crews, navies,
merchants, monsters and the bosses); LBINIT is the legion sets (軍団セット) a faction's legions are built from; FIINIT
is a battle field's settings (name, music, a drift, two pictures, weather); FMINIT is the same field's geometry (walls,
exit areas, objects and the cell grid). The screens: SETWORLD and SETFORCE (setting up the world's forces), SETLEG
(building a legion), MAP (the sea map's turn), BRIEF (the battle briefing), FIELD (the real-time battle), RESULT,
OUTBREAK, EXECMAGIC (a magic card's cut-in), EXECSLUG, RUSE, DOCK and the AI routines (`SMVRTN`, `MVRTN`, `SORTN`,
`SATRTN`, `RSRTN`, the `RTN_*` scripts).

**Forces and factions.** A force is a slot 0..99 of the world (`G[0x1fef60]` [100] onward, below the prefix); its
faction is `G[0x1fef60][force]`. SETWORLD's mode 0 (INITGAME@0x0, CHANGEWORLD@0x176) gives each force it places the
faction of its own number (`SETWORLD@0x226`..`0x239`: bit 0 of `G[0x1feefc][force]`, `G[0x1fef60][force] = force`) and
runs SETFORCE on it (`SETWORLD@0x23e`..`0x248`, mode 0). Every reader of FBINIT goes through that cell:
`G[0x1fef60][G[0xb19a]]` for the player's force, `G[0x1fef60][G[0x1feefb]]` for the force in turn,
`G[0x1fef60][G[0x3405f6][ship]]` for a ship's owner, `G[0x79e3f8][side]` for a battle side's faction.

**The battle's cells.** MAP's debug labels (`MAP@0x2c876`..`0x2c90e`, `comment` instructions) name the battle's
globals: ZoneNo `G[0x10807]`, MoorNo `G[0x10808]`, FieldNo `G[0x10805]`, BtMode `G[0x346168]`, BtLeg[2]
`G[0x346164]`, BtShip[2] `G[0x346178]`, BtForce[2] `G[0x346161]`, BtForm[2] `G[0x79e3fb]`, BtGambit[2] `G[0x79e3fe]`
and BtDeck[2][5] `G[0x79e401]`. FieldNo is the selector of FIINIT's and FMINIT's branches.

### FBINIT (factions: name, leader, colour, start, legion sets, deck, pictures and voices)

Leader `GS[0x1863b]` (the name), capacity 200; 100 records, ids 0..103: 70 in the base (0..45, 47, 61..71, 81..91,
101 and 102), 2 from `$1$` (46, 103), 1 from `$2$` (48), and 27 from `$3$` (49..60, 72..80, 92..97). The integer arrays
run from `G[0x7815fb]` to `G[0x786a5a]`, each 200 × its stride after the one before; every image cell lies in one of
them. Names: 0 その他, 1 水の谷海賊団, 2 ダモン海賊団; 50..55 are ☆ copies of earlier factions.

The voices array has 21 cells a faction: every reader indexes it with `lookup-array-2d … 0x15` (MAP@0xbc7,
EXECMAGIC@0x88c, FIELD@0x22b3). `init_layout.py` infers 20 and adds an array at `G[0x785a1a]` that is not one; the
leader names `G[0x7859f3]` with stride 21 in `arrays`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x1863b]` | 1 |  | 100 | その他 / 水の谷海賊団 / ダモン海賊団 | the name |
| `G[0x7815fb]` | 1 |  | 100 | 10..1030 (84 distinct; faction 0 is 990) | the sort key |
| `G[0x7816c3]` | 1 |  | 98 | 1..796 (43 distinct) | the leader, a character id |
| `G[0x78178b]` | 1 |  | 34 | 1 | the starting rank |
| `G[0x781853]` | 1 |  | 33 | 30 | turns per rank gained |
| `G[0x78191b]` | 1 |  | 33 | 5..70 | the units' base level |
| `G[0x7819e3]` | 1 |  | 33 | 5..14 | turns per level gained |
| `G[0x781aab]` | 1 |  | 85 | 1..6 (5 distinct) | the AI policy |
| `G[0x781b73]` | 1 |  | 100 | 0xff0000, 0xffffff, 0xff … (14 distinct) | the colour |
| `G[0x781c3b]` | 1 |  | 81 | 1..95 (80 distinct) | the flagship's ship kind |
| `G[0x781d03]` | 7 | 0..6 | 32 | 20..5000 | the starting resources |
| `G[0x78227b]` | 11 | 0..9 | 94 | 1..1243 | the legion sets (LBINIT ids) |
| `G[0x782b13]` | 10 | none |  |  | unwritten |
| `G[0x7832e3]` | 20 | 0..4, 10..12, 17..19 | 82 | 1..446 | the starting items |
| `G[0x784283]` | 10 | 0..4 | 62 | 1..90 | the deck (MAINIT cards) |
| `G[0x784a53]` | 1 |  | 64 | 210..1005 | the cut-in's x |
| `G[0x784b1b]` | 1 |  | 64 | 70..370 | the cut-in's y |
| `G[0x784be3]` | 1 |  | 51 | 1 | the cut-in's draw mode |
| `G[0x784cab]` | 1 |  | 36 | 1 | legions kept together |
| `G[0x784d73]` | 1 |  | 38 | 1 (ids 21..97) | passed over by the AI |
| `G[0x784e3b]` | 15 | 0..14 | 100 | FE000A.AGF, CT037A.AGF, CB008AA.AGF | the pictures |
| `G[0x7859f3]` | 21 | 0..4, 6..20 | 67 | ARI0889.OGG, SON1006.OGG, GAU0152B.OGG | the voices |

SETFORCE (call-script `0x3d1f`; the force `G[0x7923ca]`, the mode `G[0x7923d0]`; its faction is `G[0x1fef60][force]`)
copies the starting fields into the force's cells in mode 0 (label_74):

- The rank: `G[0x1ff028][force] = G[0x78178b][faction]` (SETFORCE@0x7b). MAP@0x11e47..0x11eb0 adds one to the rank of
  the force in turn whenever the turn count `G[0xb19f]` is a multiple of `G[0x781853][faction]`, up to 10.
- The AI policy: `G[0x313414][force] = G[0x781aab][faction]` (SETFORCE@0x8e). SMVRTN@0x1df..0x2bb, MVRTN@0x172..0x3f8,
  SATRTN@0x115..0x1e1, SORTN@0x142 and RSRTN@0xbd branch on it (0, 1, 1..4, …), and DPINIT reads it for
  `G[0x786a5b]`'s force; what each value does is not read.
- The flagship: SETFORCE@0x9a..0x102 looks for the ship slot k in 1..99 whose kind `G[0x340592][k]` equals
  `G[0x781c3b][faction]`, and sets `G[0x30be1c][force] = k`. `G[0x340592][ship]` is an SBINIT id: FIELD@0x5ee and
  BRIEF@0x1dbc pick the field by `G[0x79095a][G[0x340592][ship]]`.
- The resources: `G[0x1ff08c][force][0..6] = G[0x781d03][faction][0..6]` (SETFORCE@0x119..0x13d). Seven columns match
  INIT2's seven resource names (鉱物, 植物, 財宝, 家畜, 魔品, 木材, 水, `GS[0x17e5a]`..); that they are those is an
  inference.
- `G[0x782b13]` is never written; SETFORCE@0x16e would hand its column to ADDUN. Not read further.
- The items: SETFORCE@0x1b2..0x1e3 calls ADDITEM for each nonzero column, with `G[0x3518a6] = force`,
  `G[0x50f201] = item`, `G[0x50f202] = 1`.
- When the rank `G[0x1ff028][force]` is above 0, SETFORCE@0x1fe..0x253 clears `G[0x786ac0]` (100 × 10) and `G[0x786ea8]`
  (100 × 7), sets `G[0x786a5b] = force` and walks FRINIT's chain `G[0x7d1a02]`; it then copies
  `G[0x786ea8][force][0..6]` into `G[0x313478][force]` when `G[0x30be80][force]` ≤ 0, and builds the legions from
  `G[0x786ac0][force][k]` instead of `G[0x78227b]`. FRINIT has its own section ("FRINIT" below).
- The legions: SETFORCE@0x2a8..0x4c1 gives each nonzero legion set of `G[0x78227b][faction]` a free legion:
  `G[0x3435a0][legion] = force`, `G[0x344c48][legion] = k + 1`, `G[0x3434d8][legion] = set`, `G[0x1ff348][force] += 1`,
  then SETLEG mode 1 ("LBINIT" below). With `G[0x784cab][faction]` set the ten legions take consecutive slots from the
  first free one (SETFORCE@0x2a8); otherwise each takes any free slot. DEBUGMAP reads the flag too.

Mode 1 (label_510) clears the force's cells (`G[0x1feefc]`, `G[0x1fef60]`, `G[0x1fefc4]`, `G[0x1ff028]`, the two
resource rows, `G[0x1ff348]`, `G[0x1ff3ac]`, `G[0x1ff410]`, …); mode 2 (label_6a5) runs SETSHIP mode 2 on its ships
(`G[0x3405f6] == force`) and SETLEG mode 2 on its legions, then clears.

The other fields are read where they are used, never copied:

- The sort key: MAP@0x4eb1, `@0xc864`, `@0xce80` and `@0xd1d2` sort the forces with `sort-indices-by-key-sum … 0x64`
  on it; MATTER@0xff5 too.
- The leader: GAMESTART@0x1248 puts it in `G[0x3518b1]`, the speaker; the voice setting follows from CHINIT's
  `G[0x42d3e5]` and CNINIT/CVINIT's `G[0x42b0bc]` → `G[0x42b4a4]`, the mute `G[0x3b2f]` and volume `G[0xa9ca]`
  (EXECMAGIC@0x7e7..0x815 the same way). FIELD@0x41a, SETDUEL@0x8f..0xad and AFTERMATH@0x10a..0x118 find the leader's
  legion by comparing it with CLINIT's `G[0x4325ee][class]` of each unit.
- The levels: SETLEG@0x31d (and ADDUN@0x310, MAP@0x12491) start a unit at `G[0x78191b][faction]`, and SETLEG@0x3a3..
  0x3f6 (ADDUN@0x36f, MAP@0x12517) add `G[0xb19f] / G[0x7819e3][faction]` once `G[0xb19f]` reaches it.
- The colour: ATLAS@0x999 (`gfx-draw-color`), ATLAS@0xa79, MAP@0x22f73 and MAP@0x26bc4.
- The deck: FIELD@0x23b..0x253, `@0x31c` and `@0xae5` copy its five cards into BtDeck[1] `G[0x79e406]`, the enemy
  side's; MAP@0x11c51..0x11c7a does the same for a side whose deck is not the player's. INITGAME@0x71..0xc3 marks the
  first three cards owned (`G[0x33b451][faction][card] = 1`) and puts them in `G[0x33a899][faction][k]` (25 a
  faction), except for faction 11. A card is a MAINIT record: DRAWCMD@0x133..0x143 and EXECMAGIC@0x88c read its kind
  `G[0x7959f5][card]`.
- The cut-in: EXECMAGIC@0x823..0x872, when the card has no cut-in of its own (MAINIT's `G[0x796b25][card][0]` is 0,
  EXECMAGIC@0x6e2), takes the draw mode `G[0x784be3]`, x `G[0x784a53]` and y `G[0x784b1b]` of the caster's faction
  into locals 0x18..0x1a (drawn at EXECMAGIC@0xa10 and `@0xc76`) and loads picture columns 11 and 12 on textures 0xc2
  and 0xc3.
- `G[0x784d73]`: SORTN@0x39, RTN_S007@0x244, RTN_M004@0x232 and RUSESEEK@0xb25 return early for a force of such a
  faction, and BRIEF@0x1d79..0x1da4 and FIELD@0x596..0x5fd then take the field from the second ship BtShip[1] (as when
  BtShip[0] is 0). What the flag means in the game is not read.

The pictures, by column (all packed resource ids; column 2 holds SYS4INI indices 82..368, such as 82 = BG051BA.AGF):

| column | files | read by |
|---|---|---|
| 0 | FL… | SETMAPTEX@0xfc..0x111 (faction 0's, texture 0xfa), `@0x156`, `@0x168` |
| 1 | FE… | GAMESTART@0x165b, MAP@0x14dc9, OUTBREAK@0x35f (texture 0xc1 + side) |
| 2 | BG… | CLASSCHANGE@0x1594, SHOP@0x128b |
| 3, 4 | FB…AA, FB…AB | OUTBREAK@0x37f..0x386 (column 3 + side, texture 0xc3 + side) |
| 5 | CT…A | DRAWLEGINFO@0x4ff, FIELD@0x7c16, MAP@0x15825 and `@0x1c9a4`, SETMAPTEX@0x44c (texture 0x2bc + k) |
| 6 | CT…B | GAMESTART@0x133a |
| 7 | CT…C | FIELD@0x7c61 and `@0x7cda` (texture 0x5e) |
| 8 | CB…AA | BRIEF@0x19c0, FIELD@0x7bf6, MAP@0xd2c6 and `@0x1e7ea`, SETMAPTEX@0x65c (texture 0x8e) |
| 9, 10 | CB…AB, CB…AC | MAP@0x217d0..0x2195d, RESULT@0x943..0x956 (column 9 + (`G[0x346160]` ≠ 0)) |
| 11, 12 | CI…A, CI…B | EXECMAGIC@0x847 and `@0x860` (textures 0xc2, 0xc3) |
| 13 | CI…C | EXECMAGIC@0xab3 |
| 14 | CI…D | EXECSLUG@0x83 (texture 0xc4) |

The voices, by column (played with the leader as the speaker):

| column | read by |
|---|---|
| 0 | GAMESTART@0x1236 |
| 1 | MAP@0xbc7, when `G[0xb1a0]` is 0x19 |
| 2 | MAP@0x260cf |
| 3, 4 | RUSE@0x185, RUSE@0x525 |
| 5 | DOCK@0x2c7; never written |
| 6 | DOCK@0x3a62 |
| 7, 8 | BRIEF@0x4f2..0x883 |
| 9..13 | EXECMAGIC@0x88c: column 8 + the card's kind `G[0x7959f5][G[0x7958c5]]` |
| 14..19 | FIELD@0x22b3: column 0xe + a situation 0..5 (local 0x6ef), for the faction `G[0x79e3f8]` |
| 20 | EXECSLUG@0x9c |

Not read: what the leader's character id indexes beyond CHINIT and CLINIT's leader check; the AI policy's values;
`G[0x784d73]`'s meaning; what the picture prefixes FL, FE, FB, CT, CB and CI stand for; the situations of voice
columns 14..19.

### LBINIT (legion sets: the classes of a legion's six units)

Leader `G[0x787bf1]` (the first slot's class, stride 6), capacity 2000. A record writes its six class and rank pairs
first (LBINIT@0x0..0x37 for set 1), then `G[0x787421]`, the formation and the role; with `G[0x787421]` as the leader
`init_layout.py` reports 32 writes before a layer's first record, with the class it reports none. `G[0x787421]` is
always id × 10, and SETLEG@0xc2..0xd7 tests it to find the set (else `debugout` 軍団セットがありませんエラー). 581 sets,
ids 1..1247: 439 in the base (1..1068), 12 from `$1$` (351..1107), 3 from `$2$` (1111..1113), and 127 from `$3$`
(1121..1247). The class leader counts 582: LBINIT@0x61e9 and `@0x61ee` set id 980's class column 0 to 312 and rank
column 0 to 1, with no `G[0x787421]`, so SETLEG never finds a set 980.

The arrays lie 2000 × their stride apart from `G[0x787421]`; `G[0x78e181]` [2000] between the formation and the role
is never written; SBINIT's arrays start at `G[0x78f123]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x787421]` | 1 |  | 581 | 10..12470 (id × 10) | the set exists |
| `G[0x787bf1]` | 6 | 0..5 | 582 | 11..9211 (4171, 7901, 4021 most) | the slot's class (CLINIT id) |
| `G[0x78aad1]` | 6 | 0..5 | 581 | 1 in columns 0..2; 1..9 in 3..5 | the rank that opens the slot |
| `G[0x78d9b1]` | 1 |  | 581 | 1..6 | the formation (FOINIT id) |
| `G[0x78e181]` | 1 |  |  |  | unwritten |
| `G[0x78e951]` | 1 |  | 237 | 1..3 | the AI role |

SETLEG (call-script `0x3d1e`; the legion `G[0x34340e]`, the mode `G[0x7923d0]` 0..3) builds a legion from its set
`G[0x3434d8][legion]` in mode 1; its force is `G[0x3435a0][legion]` and the faction `G[0x1fef60][force]`:

- The formation: SETLEG@0xde..0xfa copies a nonzero `G[0x78d9b1][set]` into `G[0x345670][legion]`, which BRIEF@0x13ac
  copies into BtForm[1] `G[0x79e3fc]` and BRIEF@0x1240 changes; LEGEDIT reads it. The values 1..6 match FOINIT's six
  陣形 names (基本陣形, 突撃陣形, …).
- The slots: SETLEG@0x170..0x1b6 takes slot k only when its rank `G[0x78aad1][set][k]` is at most the force's rank
  `G[0x1ff028][force]` (when that is nonzero). MAP@0x123fc..0x12469 later upgrades the units of the force in turn to
  the set's class once its rank reaches the slot's.
- The class: SETLEG label_21a (`@0x21a`..`0x260`) checks CLINIT's `G[0x42fede][class]` > 0, else `debugout`
  クラスがありませんエラー; a class whose `G[0x44857e]` is 0 becomes 11 (海賊アリツ, CLINIT's name
  `GS[0x12eef + class]`). It goes into `G[0x343988][legion][k]`, CLINIT's `G[0x4521be][class]` into
  `G[0x343e38][legion][k]`, and the level into `G[0x3442e8][legion][k]`: the larger of FBINIT's
  `G[0x78191b][faction]` and CLINIT's `G[0x456fde][class]`, plus `G[0x786a5c][force]` when above 0, plus
  `G[0xb19f] / G[0x7819e3][faction]`, kept within `G[0x456fde][class]` and `G[0x45bdfe][class]` (SETLEG@0x31d..0x3f6).
  SETUN then runs with `G[0x7923ca] = class`, `G[0x7923cd] = force`, and bits 1..3 of the legion's flags
  `G[0x344d10]` follow the units' class kinds 2 and 3.
- The role: SORTN@0x4a..0x66 passes over a legion whose set's role is 3; RSRTN@0x31d..0x365 picks one whose role is 2
  (or whose `G[0x343410]` has bit 0x80). RTN_S008@0x6f and `@0xc8` and SMVRTN@0xc48 read it as well. What each role
  means is not read.

FIELD@0xb5b reads `G[0x787bf1][G[0x79118f][G[0x79112a]]][0]`, a set's first class, into `G[0x79edbf]`; `G[0x79118f]`
lies in EBINIT's range ("EBINIT" above).

### The battle field (FIINIT and FMINIT)

Both are walked for the field `G[0x10805]` (FieldNo): each branch of a fragment tests `eq (local-int 0x0)
(global-int 0x10805) N` and writes fixed cells, so a field is a branch, not a record. FIINIT has 217 branches (209 in
the base, field ids 1..331; 3 from `$1$`, 351..353; 5 from `$3$`, 191, 192 and 371..373); FMINIT has 233 (225 in the
base, 0..331, branch 0 writing only the grid; 3 from `$1$`; 5 from `$3$`). The field ids fall in families, by FIINIT's
names: land fields 1..99 (森1, 平原1, 海岸1; 99 is てすと), event fields 151..154, the ship battlefields 193..199 (船戦場
…; 199 総力戦), and ruin floors 201..331, three to a ruin (彷徨いの廊墓, 十二宮, 珊海王の隠れ家). `$1$` adds へタレス's three
floors, `$3$` イグ, ラテン and a town.

The field in play is set by:

- FIELD@0x4c6: `G[0x797bd2][G[0x34617c]]` (DLINIT's, "DLINIT" below), when the battle is a scripted one.
- FIELD@0x540: 199 when BtMode is 2.
- FIELD@0x5ee and BRIEF@0x1dbc..0x1dd1: the ship's `G[0x79095a][G[0x340592][BtShip k]]` (SBINIT's, "SBINIT" above), when
  nonzero; else FIELD@0x5fd and BRIEF@0x1dd9 `G[0x763582][MoorNo]`, filled by SETMOOR@0x345 from MOINIT's chain.
- MAP@0x12ece and BRIEF@0x1d4c: `G[0x7aaca9][G[0x34624a]][G[0x34624b]]` (a ruin's floor) when `G[0x346248]` is set.
- MAP@0x12f74 and BRIEF@0x1df6: `G[0x606392][ZoneNo]`, filled by SETZONE@0xbe from ZOINIT's chain.
- DEBUGFIELD (0x4f) and DEBUGFIELD2 (0x38).

The walkers:

- FIELD@0x216..0x220 clears the wall, area and object counts (`G[0x79d2a0]`, `G[0x79da7a]`, `G[0x79e25e]`, 10 each),
  and FIELD@0x6be..0x72b walks FIINIT's chain, all 32 slots, then FMINIT's.
- BRIEF@0x1e02..0x1e24 clears the grid (19 × 20) and the objects, BRIEF@0x1e38..0x1e76 walks both chains slot by slot,
  and BRIEF@0x1e79..0x1ed1 copies the grid into local 0x3ee.
- MAP@0x12f79..0x13048 clears the grid, walks both chains slot by slot (`@0x12fbd`..`0x12fe3`), and copies the grid
  into local 0x806d4.
- No load walks them: INIT2 does not.

### FIINIT (a battle field's settings)

FIINIT's cells are single cells, `G[0x79d28c]`..`G[0x79d29f]` and `GS[0x18cb7]`; every branch writes all 21.

| cell | cells | branches nonzero | values | holds |
|---|---|---|---|---|
| `GS[0x18cb7]` | 1 | 217 | 十二宮 / 紅狼の里 / 彷徨いの廊墓 | the name |
| `G[0x79d28c]` | 1 | 19 | 18..22 (20 most) | the BGM, 0 for the default |
| `G[0x79d28d]` | 3 | 11, 1, 1 | 50, 60; 50; 200 | the speed percent, by unit kind |
| `G[0x79d290]` | 1 | 38 | −20..12 | the drift's x |
| `G[0x79d291]` | 1 | 44 | −20..12 | the drift's y |
| `G[0x79d292]` | 2 | 208, 136 | FM001A.AGF, FM001B.AGF, `$3$`FM371A.AGF | the ground and its overlay |
| `G[0x79d294]` | 1 | 0 | 0 | a scrolling overlay picture |
| `G[0x79d295]` | 7 | 0 | 0 | the overlay's settings |
| `G[0x79d29c]` | 1 | 0 | 0 | the weather kind |
| `G[0x79d29d]` | 1 | 0 | 0 | the weather amount |
| `G[0x79d29e]` | 2 | 0 | 0 | the weather's pictures or meshes |

- The BGM: FIELD@0xc59 `play-bgm`s it. A 0 becomes 0x11, or 0x12 when the player's `G[0x30be80]` is 0
  (FIELD@0xc2c..0xc50). FIELD@0x73c overrides it with DLINIT's `G[0x797c36][G[0x34617c]]` when `G[0x34617d]` is set,
  and FIELD@0xac8 with `G[0x791257]`.
- The speed percent: FIELD@0x657d..0x6688 takes column `G[0x44857e][class] − 1` for a unit (CLINIT's kind 1..3,
  likely INIT2's 陸, 海 and 空) and, when nonzero, scales the unit's two velocity floats by it / 100; an object whose
  OBINIT `G[0x798c3c][kind][column]` is set scales it again inside its ellipse (FIELD@0x65c9..0x665b).
- The drift: FIELD@0x66c0..0x675b adds `G[0x79d290]` × (100 − `G[0x79f570][unit]`) / 100 to a unit's x velocity, the
  y the same way (FIELD@0xbb49..0xbd83, `@0xc676`). MAGICACT@0x142 and `@0x147` write the two cells, a magic's effect.
- The pictures: FIELD@0x7d02..0x7d33 loads the three on textures 0x66, 0x67 and 0x68. FIELD@0x8233 draws the first
  (z 0x3e8); FIELD@0x829d draws the second twice, the second time at alpha 0x80.
- The overlay: FIELD@0xa1d5 draws the third picture only when set: `G[0x79d298]` 1..4 picks its scroll direction
  (FIELD@0xa1dc..0xa31f), `G[0x79d299]`, `G[0x79d29a]` and `G[0x79d29b]` a periodic change and its mode 1..4
  (FIELD@0xa33a..0xa3c9), and `G[0x79d297]` another (FIELD@0xa3ce). `G[0x79d295]` and `G[0x79d296]` are not read.
- The weather: FIELD@0x7dcf runs it when option `G[0xa9bd]` has bit 3. Kind 2 is snow (the flake `G[0x79d29e]`, or a
  white 10 × 10 square, FIELD@0x7e1e..0x7e4e); 3 is leaves with the meshes `G[0x79d29e]` and `G[0x79d29f]` and light
  0xcc9966 (FIELD@0x7e5f..0x7eb5); 4 is leaves (FIELD@0x7ebf..0x7f0e); any other nonzero kind is rain (FIELD@0x7f31).
  No field sets a weather.

### FMINIT (a battle field's walls, exit areas, objects and cells)

FMINIT's arrays run back to back from `G[0x79d2a0]` to `G[0x79e3f7]`; the battle sides' factions `G[0x79e3f8]` [2]
follow (OUTBREAK@0x353, RESULT@0x943).
The coordinates are the field's units: 1000 to a grid cell; FIELD@0x8342 projects (x, y) to the screen at
((x − 10000) − (y − 9500)) / 20 + 640.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x79d2a0]` | 1 |  | 0, 1 | 5..30 (9, 11, 13 most) | a wall's point count |
| `G[0x79d2aa]` | 100 | 0..34 | 0, 1 | 900..21000 | a wall's x |
| `G[0x79d692]` | 100 | 0..34 | 0, 1 | 1000..20500 | a wall's y |
| `G[0x79da7a]` | 1 |  | 0, 1 | 4, 5 | an exit area's point count |
| `G[0x79da84]` | 100 | 0..4 | 0, 1 | 900..20900 | an exit area's x |
| `G[0x79de6c]` | 100 | 0..4 | 0, 1 | 900..20400 | an exit area's y |
| `G[0x79e254]` | 1 |  | 0, 1 | 1, 2, 0x10001, 0x10003 | an exit area's sides |
| `G[0x79e25e]` | 1 |  | 0..9 | 1..141 (5, 26, 18, 73 most) | an object's kind (OBINIT id) |
| `G[0x79e268]` | 1 |  | 0..9 | −500..22500 | an object's x |
| `G[0x79e272]` | 1 |  | 0..9 | −500..21500 | an object's y |
| `G[0x79e27c]` | 1 | 20 × row + column | 21..358 | 0, 1 | the cell grid |

231 fields write walls (polyline 0 in all, polyline 1 in four), 227 write two exit areas, 111 write objects (585 in
all), and 218 write the grid.

- The walls: polyline k has `G[0x79d2a0][k]` points `(G[0x79d2aa][k][i], G[0x79d692][k][i])`. FIELD label_5b75
  (`@0x5b75`..`0x5c21`) finds the nearest point on each segment, and FIELD@0x6b8d pushes a unit back from it. With
  option `G[0xa9be]` bit 0 FIELD@0x82cf draws them. Polyline 9 is MAGICACT's: MAGICACT@0x376..0x3a4 sets its count to
  2, FIELD@0xc3b3 clears it, FIELD@0x8512 reads `G[0x79d62e]` and `G[0x79da16]`.
- The exit areas: area k is a polygon of `G[0x79da7a][k]` points. Area 0 always has side mask 1; area 1 has 2 (87
  fields), 0x10003 (89) or 0x10001 (1). FIELD@0x6c2a..0x6e0b: a unit with flag 0x40 (0x8000 for an area with bit 16)
  whose side's bit is in the mask and which is inside it (`point-in-polygon`) adds 100 + `G[0x79f0aa]` to
  `G[0x79f890]`; at 5400 its flag bit 2 is cleared and bit 7 set, and it leaves the field. An area with bit 16 sets
  the unit's bit 20; another plays the voice situation 0xe (label_770d). RTN_A006, RTN_A017, RTN_U051, RTN_U052,
  RTN_U091 and TACTICS@0x1920 read the areas too.
- The objects: FIELD@0x7f68 loads OBINIT's picture `G[0x79cea4][kind]` on texture 0x70 + k. The coordinates are cell
  centres (odd multiples of 500). BRIEF@0x1ef1..0x1f58 and MAP@0x13068 put an object in cell (y / 1000, x / 1000)
  and test OBINIT's `G[0x79846c][kind]` and `G[0x799fc4][kind]` (3 marks the eight cells around it in the copy, BRIEF@
  0x1f74..). RTN_A001, RTN_A011, RTN_U053..RTN_U055 and TACTICS@0xc48 read them too.
- The grid: rows 1..17, columns 1..18 of a 20-wide grid; the edges are mostly 1. A 1 is a cell a unit cannot stand
  on: MAP@0x11b43..0x11baa looks up where each slot of the side's formation falls (FOINIT's `G[0x795717]` and
  `G[0x79569f]`, 12 a formation) in its copy, and when a slot with a unit lands on a 1 the side's formation BtForm
  becomes 1 (基本陣形). BRIEF reads its copy where it places units (BRIEF@0x1552, `@0x1fd6`..), after marking the
  cells around objects.

Not read: `G[0x79d28d]`'s kinds as names; polyline 1's role (four fields); bit 16 of an exit area's sides; the
overlay's and the weather's cells, which no field sets.

### What is saved

None of the four tables is saved: all their arrays lie above the prefix, the integers above `0x34f102` (FBINIT at
`G[0x7815fb]`..`G[0x786a5a]`, LBINIT at `G[0x787421]`..`G[0x78f120]`, FIINIT and FMINIT at `G[0x79d28c]`..
`G[0x79e3f7]`) and the strings above `0x3f0` (`GS[0x1863b]`.., `GS[0x18cb7]`). FBINIT and LBINIT are rebuilt at every
boot; FIINIT and FMINIT whenever FIELD, BRIEF or MAP walks them. Their consumers keep these cells below the prefix:

| cell | kept by | what |
|---|---|---|
| `G[0x10805]` | FIELD@0x4c6..0x5fd, BRIEF@0x1d45..0x1dfd, MAP@0x12ece, `@0x12f74` | FieldNo, the field in play |
| `G[0x1fef60]` [100] | SETWORLD@0x232..0x239 | by force, its faction |
| `G[0x1ff028]` [100] | SETFORCE@0x7b, MAP@0x11e47..0x11eb0 | by force, its rank: FBINIT's start, + 1 a period, up to 10 |
| `G[0x313414]` [100] | SETFORCE@0x8e | by force, its AI policy |
| `G[0x30be1c]` [100] | SETFORCE@0x9a..0x102 | by force, its flagship's ship slot |
| `G[0x1ff08c]` [100][7] | SETFORCE@0x119..0x13d | by force, its resources |
| `G[0x313478]` [100][7] | SETFORCE, after FRINIT's chain | by force, FRINIT's seven values |
| `G[0x1ff348]` [100] | SETFORCE@0x3d6..0x4c1 | by force, its legion count |
| `G[0x3435a0]`, `G[0x344c48]`, `G[0x3434d8]` [200] | SETFORCE@0x3d6..0x4c1 | by legion, its force, number in it, LBINIT set |
| `G[0x343988]`, `G[0x3442e8]`, `G[0x343e38]` [200][6] | SETLEG | by legion and slot, the unit's class, level and CLINIT value |
| `G[0x345670]` [200], `G[0x344d10]` [200] | SETLEG@0xde..0xfa, SETLEG | by legion, its formation and its flags |
| `G[0x33b451]` [faction][100], `G[0x33a899]` [faction][25] | INITGAME@0x71..0xc3 | the first three deck cards, owned and in the deck |
| the items | SETFORCE@0x1b2..0x1e3, through ADDITEM | the starting items, where ADDITEM keeps them |
| BtLeg, BtShip, BtForce, BtMode (`G[0x346161]`..`G[0x346179]`) | MAP, BRIEF | the battle's legions, ships, forces and mode |

So a faction's starting values (rank, AI policy, flagship, resources, items, legion sets and their classes, ranks and
formations, the first deck cards) reach a game only when SETWORLD sets its force up, at a new game (INITGAME@0x0) or a
world change (CHANGEWORLD@0x176): a mod that changes them changes new games, not a loaded game's forces. The fields
read where they are used (sort key, leader, colour, levels, rank and level periods, deck in battle, cut-in, AI flag,
pictures and voices) and all of FIINIT and FMINIT take effect at once on a loaded game. BtForm, BtGambit and BtDeck
(`G[0x79e3fb]`..) and the field's cells are above the prefix and live only for a battle.

## The world: scenarios, the sea map, its places, ruins and the world's events

INIT2 builds eight of these tables at boot, in this order: STINIT, DUINIT, RUINIT, REINIT, BLINIT, RFINIT, DBINIT and
OBINIT (among the others, "INIT2" above); `$1$AUTORUN`, `$2$AUTORUN` and `$3$AUTORUN` then add their fragments' records.
Three more are on demand: WRINIT, ZOINIT and MOINIT, the current world's settings, zones and sea areas, which SETWORLD
builds from the hook chains `G[0x7d1902]`, `G[0x7d1922]` and `G[0x7d1942]`. A scenario (STINIT) starts the game in a
world; a world is a sea map of land zones (ZOINIT) and sea areas (MOINIT). On the map, blockades (BLINIT) keep sea
areas shut until their conditions are met, timed obstacles (RFINIT, drawn with DBINIT's markers) come and go on sea
areas, ruins (RUINIT) appear in zones, and a ruin is a dungeon of floors (DUINIT), each a battle. Reinforcements
(REINIT) put fleets and legions on the map. OBINIT holds the kinds of object a battle field holds. The screens: MAP
(the sea map and the turn), BRIEF (before a battle), FIELD (the battle), AFTERMATH, ATLAS and GAMESTART.

All eleven tables lie above the saved prefix (`0x34f102`, `0x3f0` for strings): none is saved ("What is saved" below).

Some conventions run through the world's scripts:

- **A story flag** is `G[0x13b9 + flag − 1] == 1` (SETMOOR@0x291, SETREEF@0x28f, SETRUIN@0x2a2, SETREIN@0x6b6).
- **The helper scripts** (SETWORLD, SETZONE, SETMOOR, SETREEF, SETRUIN, SETREIN) take a mode in `G[0x7923d0]` and an id
  in `G[0x7923ca]`, return a result in `G[0x605b9e]` (1 when a check passes); SETRUIN, for one, sets both inputs back to
  0 on exit (SETRUIN@0x415..0x41a).
- **The world in play** is `current_world` `G[0x107f7]`, the selector of WRINIT, ZOINIT and MOINIT. The scenario in
  play is `current_scenario` `G[0x9df0]`, a STINIT id. The turn is `map_turn` `G[0xb19f]`: INITGAME@0x138 sets it to
  0 and MAP@0xd0a1 adds 1. `player_force` `G[0xb19a]` is the player's force: GAMESTART sets it (GAMESTART@0xc65), and
  MAP sets it again when the player's force changes, to `G[0x1feefb]` while that force is in play, else to the first
  force in play (MAP@0xd1ba..0xd2a0). A fleet's side is `G[0x3405f6][fleet]`, and DRAWZONEPOLY@0x379 compares it
  with `G[0xb19a]`.
- **The conditions.** BLINIT, RFINIT, RUINIT and REINIT test the same kinds of condition, each in its own arrays: the
  world, the earliest turn (the value − 1 must not exceed `G[0xb19f]`), two minima of SETDEED's results `G[0xb19d]`
  and `G[0xb19e]` (SETDEED@0xd2, @0xe5), a minimum of the side's `G[0x1fefc4][side]` (which ADDITEM changes,
  ADDITEM@0x1f7..0x271), up to three required story flags and up to three barring ones. Most of these arrays are never
  written; their readers are listed under each table.

### Building a world (SETWORLD and the world chains)

SETWORLD has three modes (`G[0x7923d0]`): 0 a new world, 1 a rebuild, 2 a clear (DEBUGMAP only). Modes 0 and 1 return
at once when `G[0x107f7]` is 0 or less (`SETWORLD@0x42`, `@0x4e6`).

- **The walk.** `label_641` clears the world's arrays, `G[0x60bd6a]` to `G[0x7b73e1]`. Then, for slots 0 to 31, SETWORLD
  runs the world geometry script `G[0x791383 + 30 × slot + world]` (the WORLDxx scripts INIT2 lists at `G[0x791384]`..)
  and the WRINIT chain slot `G[0x7d1902 + slot]` (`SETWORLD@0x497`..`0x4cc` in mode 0, `@0x515`..`0x54a` in mode 1).
  It then runs SETZONE in mode 0, which clears the ZOINIT arrays and walks the ZOINIT chain, and SETMOOR, which clears
  the MOINIT arrays and walks the MOINIT chain: mode 0 for a new world, which also opens the blockades whose conditions
  hold, and mode 3 for a rebuild, which does not (`SETWORLD@0x4d2`..`0x4df`, `@0x550`..`0x55d`; SETMOOR@0x0..0x113).
  SETADJOIN follows.
- **A new world only.** `label_564` (`SETWORLD@0x51`) runs `label_641` and `label_56b`, which clears the saved
  per-world cells: `G[0x107fa]` … `G[0x10804]`, `G[0x1080b]` and `G[0x104a4b]` [1000][1000], the per-area and
  per-event arrays `G[0x1f8c8b]` … `G[0x1fea4b]` (the blockades, obstacles and reinforcements below), `G[0x7923d1]`,
  `G[0x7927b9]`, the ruin states `G[0x34624e]` and `G[0x346636]`, and the battle cells `G[0x346160]` … `G[0x346178]`
  (`SETWORLD@0x56b`..). Then SETHARVEST runs in modes 0 and 1, SETRUIN in mode 0
  (`SETWORLD@0x57`..`0x6c`), and the starting forces are placed: for each sea area with a starting fleet
  (`G[0x76396a]` > 0, a position in `G[0x769b12]` and an order key), SETWORLD takes the first free fleet slot
  (`G[0x34052e][slot]` ≤ 0), sets its `G[0x340592]` and its side `G[0x3405f6]` from MOINIT, runs SETSHIP in mode 1,
  and sets the fleet's area `G[0x34065a][fleet]` and the area's fleet `G[0x7927b9][area]` (`SETWORLD@0x107`..`0x1f3`).
  The zones' starting legions follow (`SETWORLD@0x29a`..`0x3ef`, ZOINIT below), then SETFORCE (`@0x248`) and SETREIN in
  mode 0 (`@0x457`).
- **The WORLDxx scripts** are not `*INIT` tables, but they write the geometry the tables are read with: per zone a
  position (`G[0x60bd6a]`, `G[0x60c152]`) and a polygon (`G[0x60c53a]` points, `G[0x60c922]` [1000][100] x,
  `G[0x624fc2]` [1000][100] y), per sea area a position (`G[0x769b12]`, `G[0x769efa]`), and per ruin a position
  (`G[0x7b6ff9]`, `G[0x7b73e1]`; WORLD01@0x6676..0x6685). SETRUIN places a ruin in the zone whose polygon holds its
  position (SETRUIN@0x34c..0x3e0, `point-in-polygon`).
- **Who calls it.** INITGAME@0x0..0x5 (a new game, mode 0); CHANGEWORLD@0x167..0x176, which sets the world from
  `world_destination` `G[0x10802]`, the sea area `G[0x10808]` from `world_destination_area` `G[0x10803]`, and runs
  mode 0; INIT2@0x309..0x30e (mode 1, at every boot and load), which then runs SETMAPTEX, SETADJOIN and
  DRAWZONEPOLY while `G[0x4fba]` is set (`INIT2@0x311`..`0x31e`); and DEBUGMAP. On a load the engine copies the
  saved prefix back and runs SYSTEM4 from its entry up to op `0xae continue-save-load-stack-restore`
  (`SYSTEM4@0x28a`, "The boot order" above), so INIT2 runs with the save's cells in place and rebuilds the saved
  world's tables from the saved `G[0x107f7]`. At a fresh boot the world is 0 and nothing is built.
- **Other walkers.** Three other scripts walk a world chain, each over the world in play's records. MAP's
  「…に移動しますか？」 sets `current_world` to the destination's world and walks the WRINIT chain to take that
  world's name (`world_map_name` `GS[0x17e6a]`), then sets the world in play back and walks the chain again
  (`MAP@0x16d09`..`0x16d9c`, below). DEBUGMAP walks it for the world it offers (`DEBUGMAP@0x89`, `@0x138`), and
  DEBUGFIELD walks the ZOINIT and MOINIT chains (`DEBUGFIELD@0x27`, `@0x5f`). sankai-base raises
  `sankai.world.loaded` after each of these walks too, so a data file's world part is written again each time
  ([the patch points](patch-point-reference-sankai.md)).

The chains' slots: slot 0 is INIT2's (`INIT2@0x166` writes WRINIT, call-script id 0x3e68; ZOINIT 0x3e69, MOINIT 0x3e6a),
slot 1 `$1$AUTORUN`'s (0x10000f5, 0x10000f6, 0x10000f7), slot 2 `$2$AUTORUN`'s (0x200002b, 0x200002c, 0x200002d) and
slot 3 `$3$AUTORUN`'s (0x30000bf, 0x30000c0, 0x30000c1; `$3$AUTORUN@0x80`..`0x8a`). `$2$WRINIT`, `$2$ZOINIT` and
`$2$MOINIT` are bare `exit`s: the second append adds no world. Each fragment is a chain of `eq (local) (global-int
0x107f7) world` branches. The base has worlds 1 to 6, 15 and 16, `$1$` world 21 and `$3$` worlds 26 to 29. The values
were taken by running each branch in a small evaluator over the listings.

### STINIT (scenarios)

Leader `G[0x42a37b]` (the starting world), capacity 30; 15 records, ids 1..29: 1 to 10 in the base, 21 from `$1$`, 26
to 29 from `$3$`; `$2$STINIT` writes none. The grid runs from `G[0x42a303]` to `G[0x42a500]`; GAMESTART's menu list
`G[0x42a2ec]` [20] and its count `G[0x42a300]` lie just before it.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x42a303]` | 1 |  | 15 | SO017H.AGF, `$1$SO017O.AGF`, `$3$SO017P.AGF` … | a picture SAVE shows (SAVE@0x2221, @0x2236) |
| `G[0x42a321]` | 3 | 0..2 | 15 | SO021H.AGF, SO022H.AGF, SO023H.AGF … | the start menu's three pictures (GAMESTART@0x15f0 column 0, @0x1476 column 1, @0x169e column 2) |
| `G[0x42a37b]` | 1 |  | 15 | 1..29, 10 distinct | the starting world, a WRINIT branch |
| `G[0x42a399]` | 1 |  | 7 | 1..11 | a bit number GAMESTART tests (GAMESTART@0x8f8, @0x914) and GAMECLEAR reads: not read further |
| `G[0x42a3b7]` | 1 |  | 8 | 1 | read by MAP, BRIEF, FIELD@0xce54, SHOP@0x208, and by GAMESTART@0x9fa with `G[0x9dea]` ≤ 2: not read |
| `G[0x42a3d5]` | 1 |  | 14 | 1 | read at GAMESTART@0x8ea, GAMECLEAR@0x10d2, TUTORIAL@0x7: not read |
| `G[0x42a3f3]` | 1 |  | 8 | 1×6, 6×2 | read by GAMESTART, INITGAME@0xce, MAP@0xa5e4: not read |
| `G[0x42a411]` | 2 | 0..1 | 6 | SON0916.OGG, DAM0554.OGG … | two voices (GAMESTART@0x1551) |
| `G[0x42a44d]` | 5 |  | 0 |  | shared-profile cells that must be nonzero: never written, read at GAMESTART@0xa3b |
| `G[0x42a4e3]` | 1 |  | 14 | 34..265 | read at GAMESTART@0x1142 and GAMECLEAR@0x1055: not read |

The starting worlds: scenario 1 starts in world 3, scenarios 2 to 7 in world 1, 8 in world 6, 9 in 15, 10 in 16, and
21, 26, 27, 28 and 29 each in the world of the same number. These are exactly the WRINIT branches.

- **The scenario menu.** GAMESTART `label_89d` lists the scenarios with a starting world (`GAMESTART@0x8bf`) whose
  conditions hold (`G[0x42a3d5]` at `@0x8ea`, the bit tests at `@0x8f8`, `@0x914`, the unlock cells at `@0xa3b`, read
  with `load-shared-profile-int` from `G[0x346e06 + cell − 1]`) into `scenario_menu_ids` `G[0x42a2ec]` with the count in
  `scenario_menu_count` `G[0x42a300]`, and sets `current_scenario` `G[0x9df0]` from the choice. `GAMESTART@0xbca` reads
  the starting world again. The scenario then decides much: SCJUMP, DPINIT and EVINIT branch on `G[0x9df0]` ("SCJUMP"
  above, "EVINIT" and "DPINIT" below), BLINIT names a scenario, and DEBUGMAP sets `G[0x9df0]` = `G[0xb19a]` + 1
  (DEBUGMAP@0x649).

### WRINIT (the world's settings)

One record, built by SETWORLD from the WRINIT chain (above), for the world `G[0x107f7]`: 13 branches, worlds 1 to 6,
15, 16, 21 and 26 to 29. It writes 33 cells, `GS[0x17e6a]` and `G[0x605ba2]` to `G[0x605bc1]`, which SETWORLD does not
clear (only the world's arrays from `G[0x60bd6a]` on, `label_641`): every branch writes every cell.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x17e6a]` | 1 |  | 13 | ルノーシュ地方, 渦の先, ナス島 | the world's name (MAP@0x16d56) |
| `G[0x605ba2]` | 1 |  | 13 | 0x10×7, 0x14×3, 0×2, 4×1 | bits read at MAP@0x449c: not read |
| `G[0x605ba3]` | 1 |  | 13 | 0×11, 0xb8bbd7, 0xd7b8d6 | a colour MAP passes to its draws (MAP@0x1acbc … 0x2b378): not read further |
| `G[0x605ba4]` | 1 |  | 13 | 1..3 | the map's columns of tiles (MAP@0x1b8, INITGAME@0x18f, ATLAS@0x0, LEGEDIT) |
| `G[0x605ba5]` | 1 |  | 13 | 2..4 | the map's rows of tiles (MAP@0x1bf, INITGAME@0x196, ATLAS@0x7) |
| `G[0x605ba6]` | 12 |  | 13 | AL001A.AGF … AL001L.AGF, 0 past the map's size | the map's tile pictures (SETMAPTEX@0x58) |
| `G[0x605bb2]` | 2 |  | 13 | AT001A.AGF, AT001B.AGF … | two pictures ATLAS (ATLAS@0x771), SETMAPTEX@0x687 and LEGEDIT@0x651d load |
| `G[0x605bb4]` | 1 |  | 13 | FM000F.AGF ×8, FM000G.AGF, 0×4 | a picture MAP@0x1e483 and SETMAPTEX@0xbd load: not read further |
| `G[0x605bb5]`..`G[0x605bbb]` | 1 |  | 13 | 0 | read at MAP@0x1e791 (the first): not read |
| `G[0x605bbc]`..`G[0x605bc0]` | 1 |  | 13 | 4, 8, 32, 960, 300 ×9; 0×4 | parameters of `G[0x605bb4]`'s draw (MAP@0x1e48a..0x1e52b; the last two have no reader) |
| `G[0x605bc1]` | 1 |  | 13 | 1×7, 0×6 | read at MAP@0xd0b6 and ATLAS@0x871: not read |

### ZOINIT (the world's zones: land, towns and islands)

Built by SETZONE in mode 0 for the world `G[0x107f7]`: SETZONE clears its arrays (`label_88`, `SETZONE@0x88`..`0x107`)
and walks the ZOINIT chain (`SETZONE@0x61`..`0x76`). Capacity 1000; 792 records over 13 worlds: world 1 201 (ids
1..218), 2 49, 3 8, 4 27, 5 10, 6 201, 15 17, 16 13, `$1$` 21 78, `$3$` 26 25, 27 74, 28 49, 29 40. The arrays run from
`G[0x605bc2]` to `G[0x60a5f9]`, the names at `GS[0x17e6b]`; the WORLDxx geometry follows at `G[0x60a5fa]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x17e6b]` | 1 |  | 792 | ロヘル海岸領１, ロヘルの街, 角笛の島 | the name (MAP@0x2044e, RUSE@0x173d) |
| `G[0x605bc2]` | 1 |  | 792 | 10 × n | order key; > 0 marks a zone of the world (SETRUIN@0x35a, SETREIN@0x1f1, SETADJOIN, SORTN, ROADSEEK, RUSESEEK@0x518) |
| `G[0x605faa]` | 1 |  | 791 | 1..50, 57 distinct | the zone's group: SETHARVEST counts per group; SETREIN@0x264 picks a zone of a group |
| `G[0x606392]` | 1 |  | 792 | 1..373, 69 distinct | the battle field of a battle in the zone (`G[0x10805]`, BRIEF@0x1df6, MAP@0x12f6d) |
| `G[0x60677a]` | 1 |  | 2 | 104, 103 | a starting legion's set (world 3, zones 3 and 6; `SETWORLD@0x366`..`0x36d`) |
| `G[0x606b62]` | 1 |  | 2 | 12 | the starting legion's side (`SETWORLD@0x29a`..`0x2e5`) |
| `G[0x606f4a]` | 1 |  | 792 | 0..6 | read at MAP@0x15601, LEGEDIT, MATTER: not read |
| `G[0x607332]` | 1 |  | 792 | 8..20; 200..300 in world 26 | read at MAP@0x155d9, MATTER: not read |
| `G[0x60771a]` | 3 | 0 | 654 | 1001..1601, 21 distinct | read by SETHARVEST and MAP: not read |
| `G[0x6082d2]` | 3 | 0 | 605 | −12..4 | SETHARVEST@0xde copies it into the saved `G[0x1f945b][zone][k]` |
| `G[0x608e8a]` | 3 | 0 | 654 | 3×478, 4×176 | read at MAP@0x20764, SETHARVEST@0x864: not read |
| `G[0x609a42]` | 3 | 0 | 654 | 1 | read at SETHARVEST@0x84b: not read |

The starting legions: for a zone with a set in `G[0x60677a]`, SETWORLD takes a free legion, sets its set
`G[0x3434d8][legion]`, runs SETLEG (`SETWORLD@0x398`) and puts the legion in the zone (`G[0x7923d1][zone]`,
`@0x3b3`). The listing's loop at `SETWORLD@0xd4`..`0xf7` also writes 1 into `G[0x763d52 + side]` for each such zone,
where the loop before it (`@0x8c`..`0xaf`) marks the sides in a local array; what it is for is not read.

### MOINIT (sea areas)

Built by SETMOOR in modes 0 and 3 for the world `G[0x107f7]`: SETMOOR `label_30a` (`SETMOOR@0x30a`..`0x3b2`) clears
the arrays, then the walk (`SETMOOR@0x58`..`0x8a`, `@0xd8`..`0x110`) runs the MOINIT chain. Capacity 1000; 773 records
(one name each): world 1 157, 2 71, 3 9, 4 53, 5 28, 6 159, 15 42, 16 8, `$1$` 21 87, `$3$` 26 79, 27 25, 28 11, 29 44.
The arrays run from `G[0x7629ca]` to `G[0x769b11]`, the names at `GS[0x18253]`; the WORLDxx positions follow at
`G[0x769b12]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x18253]` | 1 |  | 773 | ノポラ螺旋湖１, 鯨潮川３, 絹の海航路１ | the name (MAP@0x205c3, RUSE@0x1753) |
| `G[0x7629ca]` | 1 |  | 773 | 10 × n | order key; > 0 marks an area of the world (MAP@0x1da1, SETMAPTEX@0x1bb, SETWORLD@0x13f, LANESEEK@0x92, the RTN_S routines) |
| `G[0x762db2]` | 1 |  | 68 | 1 | a crossing need: an index into the fleet's `G[0x3408b2][fleet][100]` (LANESEEK@0x16..0x3e) |
| `G[0x76319a]` | 1 |  | 68 | 1×36, 2×12, 3×20 | the crossing need's level (LANESEEK@0x37, @0x1ad, @0x1d7) |
| `G[0x763582]` | 1 |  | 773 | 81×649, 82×71, 79×53 | the battle field of a battle in the area (`G[0x10805]`, BRIEF@0x1dd9, FIELD@0x5f6) |
| `G[0x76396a]` | 1 |  | 58 | 1..6 ×9 each, 15, 16, 38, 39 | a starting fleet: its `G[0x340592]` (`SETWORLD@0x1ad`..`0x1bb`) |
| `G[0x763d52]` | 1 |  | 58 | 1..6 ×9 each, 11, 12, 14, 47 | the starting fleet's side, `G[0x3405f6]` (`SETWORLD@0x1c0`..`0x1ce`) |
| `G[0x76413a]` | 1 |  | 88 | 18×53, 2×35 | a marker's test: an index into `G[0x3408b2][fleet]` (MAP@0x26d2f..0x26d49) |
| `G[0x764522]` | 1 |  | 88 | 1×74, 2×9, 3×5 | the marker test's level (MAP@0x26d54) |
| `G[0x76490a]` | 1 |  | 67 | 1×53, 5×14 | taken from the side's `G[0x30bd54][side]`, not below 1 (MAP@0x168e7..0x16934) |
| `G[0x764cf2]` | 7 |  | 84 cells | 10 | taken from the side's seven `G[0x1ff08c][side][k]` (MAP@0x16956..0x1698b): not read further |
| `G[0x76684a]` | 1 |  | 88 | 1 | the marker: a row of texture 0x66, 160 × 160 (MAP@0x26d19, @0x26dc9..0x26dde) |
| `G[0x766c32]` | 1 |  | 88 | 12 | the marker's frame count (MAP@0x26e55) |
| `G[0x76701a]`, `G[0x767402]`, `G[0x7677ea]`, `G[0x767bd2]` | 1 |  | 0 |  | the marker's draw colour, geometry and scale: never written, read at MAP@0x26df8..0x26e3b |
| `G[0x767fba]` | 1 |  | 88 | 360 | the marker's loop time (MAP@0x26e44) |
| `G[0x7683a2]` | 1 |  | 5 | BL01_213.AGF, BL02_047.AGF, `$3$BL29_043.AGF` | the blockade picture drawn over a shut area |
| `G[0x76878a]` | 1 |  | 0 |  | the blockade picture's x offset: never written, read at MAP@0x173ca |
| `G[0x768b72]` | 1 |  | 1 | −160 | the blockade picture's y offset (MAP@0x173e6) |
| `G[0x768f5a]` | 1 |  | 25 | 47×22, 43×3 | the area whose blockade must be open before this one is passable |
| `G[0x769342]` | 2 | 0..1 | 2 | 2, 1 | a way to another world: the world and the area of arrival (area 213 of worlds 1 and 6) |

How the scripts read it:

- **Blockades.** An area with a blockade picture is shut while its `blockade_open_flags` `G[0x1fbf53][area]` is 0, and
  so is an area whose `G[0x768f5a]` names a shut area: LANESEEK refuses it (`LANESEEK@0x10a`..`0x14a`), MAP's own test
  skips it (`MAP@0x1db6`..`0x1e0a`), and SETREIN does not land a fleet there (`SETREIN@0x155`..`0x178`). SETMAPTEX loads
  each shut area's picture as texture 0x12c + n (`SETMAPTEX@0x1d0`..`0x216`); MAP draws it at the area's position plus
  the offsets (`MAP@0x17376`..`0x173f4`). BLINIT (below) opens them.
- **Crossing.** LANESEEK, the route search, reads the fleet's area `G[0x34065a][fleet]` (`LANESEEK@0xa`), and where
  `G[0x762db2]` is set it compares the need and its level with the fleet's `G[0x3408b2 + 100 × fleet + k]`
  (`LANESEEK@0x16`..`0x3e`, `@0x175`..`0x1fc`). DVINIT's devices say they let a fleet cross 『潮流』, then 『潮流』『無風』,
  then 『潮流』『無風』『岩礁』 (`GS[0x158c0]`..`GS[0x158c2]`), which fits the three levels; that reading is not checked.
- **The marker.** For an area with a marker whose fleet falls short of the test (`G[0x3408b2][fleet][G[0x76413a]]`
  below `G[0x764522]`), MAP plays a sound and draws the marker's animated row over the area (`MAP@0x26d19`..`0x26e63`).
- **Another world.** When a fleet reaches an area with a way out (`MAP@0x16cca`..`0x16cee`), MAP walks the WRINIT chain
  for the world in column 0 to name it, asks 「…に移動しますか？」 (`MAP@0x16d3b`..`0x16d5b`), and on yes sets
  `world_destination` `G[0x10802]` and `world_destination_area` `G[0x10803]` from the two columns
  (`MAP@0x16e1c`..`0x16e37`) for CHANGEWORLD.
- **Battles.** BRIEF and FIELD take the battle field `G[0x10805]` from the fleet's ship (`FIELD@0x5c6`..`0x5ee`, through
  SBINIT's `G[0x79095a]`), else from the area in play `G[0x10808]` (`BRIEF@0x1dd9`, `FIELD@0x5f6`), or from the zone in
  play `G[0x10807]` (`BRIEF@0x1df6`). The fields are FIINIT's and FMINIT's ("The battle field" above).

### BLINIT (blockades: when a shut sea area opens)

Leader `G[0x7c855e]` (the world), capacity 1000; 4 records: ids 1 to 3 in the base, 4 from `$3$`. The grid runs from
`G[0x7c855e]` to `G[0x7cbc0d]`: eight arrays of 1000 and two of [1000][3].

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x7c855e]` | 1 |  | 4 | 1, 2, 2, 29 | the world (SETMOOR label_114) |
| `G[0x7c8946]` | 1 |  | 4 | 213, 47, 47, 43 | the sea area it opens, a MOINIT id |
| `G[0x7c8d2e]` | 1 |  | 0 |  | a k for which `G[0x2f36b4 + 1000 × side + k]` must be 0 or less: never written |
| `G[0x7c9116]` | 1 |  | 0 |  | the scenario, `G[0x9df0]`: never written |
| `G[0x7c94fe]` | 1 |  | 0 |  | the earliest turn: never written |
| `G[0x7c98e6]`, `G[0x7c9cce]` | 1 |  | 0 |  | minima of `G[0xb19d]` and `G[0xb19e]`: never written |
| `G[0x7ca0b6]` | 1 |  | 0 |  | a minimum of `G[0x1fefc4][side]`: never written |
| `G[0x7ca49e]` | 3 | 0 | 4 | 8004, 8005, 8008, 8167 | required story flags |
| `G[0x7cb056]` | 3 |  | 0 |  | barring story flags: never written |

SETMOOR `label_114` (`SETMOOR@0x114`..`0x309`, mode 1) checks the blockade `G[0x7923ca]`: its area is above 0 and still
shut (`G[0x1fbf53][area]` = 0), its world is `G[0x107f7]`, and every other condition holds; then `G[0x605b9e]` = 1. In
mode 0, after building MOINIT, SETMOOR checks ids 0 to 999 and opens the area of each that passes
(`G[0x1fbf53][area]` = 1, `SETMOOR@0x90`..`0xd4`). MAP runs mode 1 on its own (`MAP@0x16515`). Ids 2 and 3 open the
same area 47 of world 2 by two flags. SC1000's text tells the player that sea areas are shut (封鎖) and open as ruins
are cleared.

### RFINIT (timed sea obstacles)

Leader `G[0x7cbc0f]` (the kind), capacity 1000; 18 records: ids 1 to 6 in the base (world 2), 7 to 18 from `$3$`
(world 27); `$1$` and `$2$` write none. The grid runs from `G[0x7cbc0f]` to `G[0x7d0a2e]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x7cbc0f]` | 1 |  | 18 | 2×12, 3×1, 4×5 | the kind, a DBINIT id |
| `G[0x7cbff7]` | 1 |  | 18 | 2×6, 27×12 | the world |
| `G[0x7cc3df]` | 1 |  | 18 | 2..60, 17 distinct | the sea area, a MOINIT id |
| `G[0x7cc7c7]` | 1 |  | 18 | 1 | how many times it may come (against `G[0x1fe27b]`) |
| `G[0x7ccbaf]` | 1 |  | 0 |  | the turns between two comings: never written |
| `G[0x7ccf97]` | 1 |  | 0 |  | the earliest turn: never written |
| `G[0x7cd37f]` | 1 |  | 0 |  | a minimum of `G[0x1fefc4][side]`: never written |
| `G[0x7cd767]` | 3 | 0 | 1 | 8009 (id 6) | story flags required to come |
| `G[0x7ce31f]` | 3 | 0 | 6 | 8008 | story flags that bar it from coming |
| `G[0x7ceed7]` | 1 |  | 0 |  | how many turns it stays: never written |
| `G[0x7cf2bf]` | 3 | 0 | 18 | 8030..8166 | story flags that end it |
| `G[0x7cfe77]` | 3 |  | 0 |  | story flags that keep it: never written |

SETREEF has five modes: 0 checks every id and starts those that pass, 1 checks one start (`label_9c`), 2 starts one
(`label_463`), 3 checks one end (`label_308`), 4 ends one (`label_538`). Starting sets the area's
`sea_area_obstacle_kinds` `G[0x1fc33b][area]` to the kind (`SETREEF@0x524`..`0x532`); ending sets it back to 0
(`SETREEF@0x579`). It keeps per id `sea_obstacle_active` `G[0x1fde93]`, `sea_obstacle_counts` `G[0x1fe27b]`,
`sea_obstacle_start_turns` `G[0x1fe663]` and `sea_obstacle_end_turns` `G[0x1fea4b]`. MAP runs modes 1 to 4
(`MAP@0x15bb8`..`0x15c9a`) and plays the coming and going effects (`MAP@0x25f0b`, `@0x25fea`). LANESEEK refuses an area
with an obstacle unless bit 2 of `G[0x7923c9]` is set (`LANESEEK@0x1fd`..`0x227`); RUSESEEK, RUSEACT, RTN_S030 and
RTN_S031 read `G[0x1fc33b]` too, and MAP clears it with the area's other cells (`MAP@0x12dc6`..`0x12de5`). Which
obstacle each kind is (the 潮流, 無風 and 岩礁 of DVINIT's text are candidates) is not read.

### DBINIT (the obstacles' markers)

Leader `G[0x7d0a30]` (the frame count), capacity 100: six arrays of 100 (`G[0x7d0a30]` to `G[0x7d0c87]`), which MAP
indexes 100 apart (`MAP@0x1752b`..`0x175b6`); INFO's `G[0x7d0c88]` follows. 4 records, ids 1 to 4, all in the base.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x7d0a30]` | 1 |  | 4 | 8 | the frame count; animated when 2 or more and bit 1 of `G[0xa9bd]` is clear (MAP@0x17593) |
| `G[0x7d0a94]` | 1 |  | 0 |  | the draw colour argument: never written, read at MAP@0x17575 |
| `G[0x7d0af8]`, `G[0x7d0b5c]` | 1 |  | 0 |  | the `set-gfx-geom3-c` arguments: never written, read at MAP@0x17557 |
| `G[0x7d0bc0]` | 1 |  | 0 |  | a scale, 100 + value percent: never written, read at MAP@0x1752b |
| `G[0x7d0c24]` | 1 |  | 4 | 360 | the loop time; a frame lasts the time over the count (MAP@0x175b6) |

MAP draws an obstacle of kind k from row k − 1 of texture 0x91 (`MAP@0x17489`..`0x174e0`). RFINIT uses kinds 2 to 4;
kind 1 has a record but no obstacle.

### RUINIT (ruins on the world map)

Leader `GS[0x1b42c]` (the name), capacity 1000; 126 records, ids 1..141: 83 in the base, 42 from `$1$`, 1 from `$2$`.
The first write of a record is its name (`RUINIT@0x0`). The grid runs from `G[0x7b77c9]` to `G[0x7bcdb8]`; RSINIT's
first array starts at `G[0x7bcdb9]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x1b42c]` | 1 |  | 126 | 彷徨いの廊墓, 汚染された谷, 紅狼の里 | the name (MAP@0x20956) |
| `G[0x7b77c9]` | 1 |  | 126 | 10..1410 | order key; > 0 marks a ruin (SETRUIN@0x118) |
| `G[0x7b7bb1]` | 1 |  | 126 | 1..99, 81 distinct | the dungeon, a DUINIT row (BRIEF@0x194f, MAP@0x18f23..0x18f41) |
| `G[0x7b7f99]` | 1 |  | 81 | 2, 4, 8, 16, 32, 64 | the sides it appears for: bit `G[0xb19a]` (SETRUIN@0x17d..0x1a0) |
| `G[0x7b8381]` | 1 |  | 10 | 8..197 | a zone the side must hold, `G[0x1fabcb][zone]` = `G[0xb19a]` (SETRUIN@0x12e..0x175) |
| `G[0x7b8769]` | 1 |  | 2 | 15, 30 | the earliest turn (SETRUIN@0x1a8..0x1cb) |
| `G[0x7b8b51]`, `G[0x7b8f39]` | 1 |  | 0 |  | minima of `G[0xb19d]` and `G[0xb19e]`: never written (SETRUIN@0x1d3, @0x1e9) |
| `G[0x7b9321]` | 1 |  | 46 | 2..6 | a minimum of `G[0x1fefc4][side]` (SETRUIN@0x1ff..0x214) |
| `G[0x7b9709]` | 7 |  | 0 |  | minima of the side's seven `G[0x1ff08c][side][k]`: never written (SETRUIN@0x239..0x256) |
| `G[0x7bb261]` | 3 | 0..1 | 93 | 1133..9038 | required story flags (SETRUIN@0x27e..0x2b7) |
| `G[0x7bbe19]` | 3 | 0..2 | 9 | 8008..8057 | barring story flags (SETRUIN@0x2d8..0x311) |
| `G[0x7bc9d1]` | 1 |  | 126 | DI001A.AGF, DI002A.AGF, `$2$DI099A.AGF` | the ruin's map picture (SETMAPTEX@0x607, MAP@0x22a73, BRIEF@0x3d19) |
| `GS[0x1b814]` | 1 |  | 103 | カーリンの導きにより遺跡発見！ … | the line shown when it is found (MAP@0x22caf) |

SETRUIN has three modes, from bits of `G[0x7923d0]`: none set checks every unplaced ruin and places those that pass
(`label_7a`, `SETRUIN@0x7a`..`0xd2`), bit 0 checks one (`label_d3`), bit 2 places one (`label_31b`); bit 1 lets the
check pass a ruin with a zone (`SETRUIN@0x37`, `@0x13c`). The check also needs the ruin's position (`G[0x7b6ff9]`,
`G[0x7b73e1]`, from WORLDxx) to be set. Placing finds the zone whose polygon holds the position, keeps it in
`ruin_zones` `G[0x346636][ruin]` and sets bit 0 of `ruin_states` `G[0x34624e][ruin]` (`SETRUIN@0x32a`..`0x40f`); mode
0 first clears `G[0x346636]` (`SETRUIN@0x7a`). SETWORLD runs mode 0 for a new world; MAP runs a check and a place
(`MAP@0x15d1a`, `@0x15d41`). The ruin in play is `ruin_in_play` `G[0x34624d]` (BRIEF@0x194f).

### DUINIT (a ruin's floors)

Leader `GS[0x18d1c]` (the name), capacity 10000 in rows of 100: id = 100 × row + floor, rows 1 to 99 (a ruin's
`G[0x7b7bb1]`), floors 0 to 9. 274 records, ids 100..9901: 259 in the base, 13 from `$1$` (row 91, へタレ１ …), 2 from
`$2$` (地下遺跡Ａ, 地下遺跡Ｂ). The readers all index `lookup-array-2d (array) row 0x64 floor`. The grid runs from
`G[0x7aaca9]` to `G[0x7b6ff8]`; the WORLDxx ruin positions follow at `G[0x7b6ff9]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x18d1c]` | 1 |  | 274 | 廊墓入口, 廊墓内部, 廊墓最奥 | the floor's name (BRIEF@0x653e, @0x656a) |
| `G[0x7aaca9]` | 1 |  | 274 | 201..353, 129 distinct | the floor's battle field: BRIEF@0x133f sets `G[0x10805]` from it (also MAP@0x12ec3, AFTERMATH@0x38e) |
| `G[0x7ad3b9]` | 1 |  | 274 | 211..1113, 255 distinct | the enemy legion's set: `G[0x3434d8][0xc7]`, then SETLEG in mode 1 (`BRIEF@0x1369`..`0x139d`) |
| `G[0x7afac9]` | 1 |  | 274 | 1..60 | copied into each enemy unit's `G[0x3442e8][0xc7][k]`, likely the level (`BRIEF@0x13da`..`0x1417`; MAP@0xc7f0, @0x16fd5) |
| `G[0x7b21d9]` | 1 |  | 176 | 29..1707, 80 distinct | the item a cleared floor gives: AFTERMATH runs ADDITEM with it, count 1 (`AFTERMATH@0x2df`..`0x30b`) |
| `G[0x7b48e9]` | 1 |  | 28 | 1 | read six times by BRIEF (`BRIEF@0xede` …) beside `G[0x30e5f4]`: not read |

The floor in play is `ruin_dungeon_in_play` `G[0x34624a]` and `ruin_floor_in_play` `G[0x34624b]` (`MAP@0x12ec3`,
`AFTERMATH@0x2df`); BRIEF sets the floor (`BRIEF@0x1338`) before it reads the floor's fields. Legion 0xc7 is the
enemy's in BRIEF's set-up.

### REINIT (reinforcements: fleets and legions that join a side)

Leader `G[0x7bed06]` (the side), with `G[0x7bf4d6]` (a legion's set) and `G[0x7c0c46]` also starting records,
capacity 1000; 206 records, ids 1..251: 173 in the base, 1 from `$1$`, 1 from `$2$`, 31 from `$3$`. A record's first
write is the side for 55 of the base's records, the set for 112 and `G[0x7c0c46]` for 6. The grid runs from
`G[0x7bed06]` to `G[0x7c79a5]`.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `G[0x7bed06]` | 1 |  | 88 | 7..97 | the side it joins: the new fleet's `G[0x3405f6]` (`SETREIN@0x961`, `@0x9e8`..`0x9ef`) |
| `G[0x7bf0ee]` | 1 |  | 77 | 7..96 | a fleet: the new fleet's `G[0x340592]` (`SETREIN@0x9d5`..`0x9e3`); > 0 makes it a sea reinforcement (`@0xfc`) |
| `G[0x7bf4d6]` | 1 |  | 129 | 132..1247 | a legion's set: `G[0x3434d8][legion]` (`SETREIN@0xd39`..`0xd47`) |
| `G[0x7bf8be]` | 1 |  | 129 | 2..70 | the least `G[0x3442e8][legion][k]` of each unit, likely the level (`SETREIN@0xd89`..`0xe19`) |
| `G[0x7bfca6]` | 1 |  | 206 | 1..29 | the world, `G[0x107f7]` (`SETREIN@0x574`..`0x589`, `@0x75e`) |
| `G[0x7c008e]` | 1 |  | 45 | 1..182 | the zone a legion lands in, a ZOINIT id (`SETREIN@0x198`..`0x1ff`) |
| `G[0x7c0476]` | 1 |  | 77 | 1..209 | the sea area a fleet lands in, a MOINIT id (`SETREIN@0x10a`..`0x178`) |
| `G[0x7c085e]` | 1 |  | 84 | 1..20 | a zone group: the legion lands in the first zone of the group with no legion (`SETREIN@0x211`..`0x2a1`) |
| `G[0x7c0c46]` | 1 |  | 13 | 1 | read at SETREIN@0x2bc and @0x1010: not read |
| `G[0x7c102e]` | 1 |  | 140 | 2 | two bits tested against how SETREIN was called (`SETREIN@0x46e`..`0x4c3`): not read further |
| `G[0x7c1416]` | 1 |  | 206 | 5×21, 15×63, 100×122 | the chance in percent (`random-modulo 100`, `SETREIN@0x4d2`..`0x4ec`) |
| `G[0x7c17fe]` | 1 |  | 97 | 1 | how many times it may come, against `G[0x1fd2db]` (`SETREIN@0x4fb`..`0x517`) |
| `G[0x7c1be6]` | 1 |  | 108 | 1..5 | the turns between two comings, against `G[0x1fdaab]` (`SETREIN@0x526`..`0x565`; MAP@0xf6ea) |
| `G[0x7c1fce]` | 1 |  | 2 | 3, 5 | the earliest turn (`SETREIN@0x598`..`0x5b4`) |
| `G[0x7c23b6]`..`G[0x7c4ead]` | 1, 1, 1, 1, 7 |  | 0 |  | a test of `G[0xb19b]` bit 0, minima of `G[0xb19d]`, `G[0xb19e]` and `G[0x1fefc4][side]`, and of the side's seven `G[0x1ff08c]`: never written (`SETREIN@0x5c3`..`0x663`) |
| `G[0x7c4eae]` | 3 | 0..1 | 111 | 2162..8320; 8334..8336 | required story flags (`SETREIN@0x692`..`0x6bd`) |
| `G[0x7c5a66]` | 3 | 0..2 | 18 | 2161..8236; 3312, 8005, 8006; 8045 | barring story flags (`SETREIN@0x6ec`..`0x717`) |
| `G[0x7c661e]` | 1 |  | 0 |  | how many turns it stays, against `G[0x1fd6c3]`: never written (`SETREIN@0x782`..`0x7c1`) |
| `G[0x7c6a06]` | 1 |  | 174 | 1 | it ends with the battle it is in (`SETREIN@0x7d5`..`0x88d`, against `G[0x346178]`, `G[0x346179]`, `G[0x3431b6]`) |
| `G[0x7c6dee]` | 3 | 0..1 | 24 | 2518..8238; 3312 | story flags any of which ends it (`SETREIN@0x8ab`..`0x8e4`) |

SETREIN's modes: 0 (SETWORLD@0x457, a new world) checks every id and lands those that pass, 1 checks one (`label_cd`),
2 lands one (`label_94d`), 3 checks one's end (`label_72f`), 4 ends one, and 5 checks one as mode 0 does
(`SETREIN@0x0`..`0x80`). MAP runs modes 1 to 4 (`MAP@0x1577b`..`0x15b68`). A sea reinforcement needs its area to be of
the world and open (`SETREIN@0x10a`..`0x178`), a land one its zone (`@0x198`..`0x2a1`). It keeps per id
`reinforcement_active` `G[0x1fcef3]`, `reinforcement_counts` `G[0x1fd2db]`, `reinforcement_start_turns` `G[0x1fd6c3]`
and `reinforcement_last_turns` `G[0x1fdaab]`.

### OBINIT (the objects a battle field holds)

Leader `GS[0x188cf]` (the name), capacity 1000; 103 records, ids 1..141, all in the base (`$1$`, `$2$` and `$3$` write
none). The integer arrays run from `G[0x798084]` to `G[0x79d28b]`, 1000 apart; FIINIT's name `GS[0x18cb7]` follows the
names. Three more arrays of the grid, `G[0x79c2ec]`, `G[0x79c6d4]` and `G[0x79cabc]`, are written only for id 42
(2551, 1 and 30000 at `OBINIT@0x7b7`..`0x7c1`); init_layout counts them as cells outside the arrays.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `GS[0x188cf]` | 1 |  | 103 | 魔力柱, 棘, 水溜り | the name: no reader |
| `G[0x798084]` | 1 |  | 103 | 10..1410 | order key: no reader |
| `G[0x79846c]` | 1 |  | 51 | 1 | read at BRIEF@0x1f12, FIELD@0x1b7c, MAP@0x13089, TACTICS@0xc62: not read |
| `G[0x798854]` | 1 |  | 52 | 60×36, 250×16 | read at FIELD@0x5903: not read |
| `G[0x798c3c]` | 3 | 0..2 | 103 | 0, 25, 50, 75, 90 | read at FIELD@0x65d5: not read |
| `G[0x7997f4]` | 1 |  | 38 | 1 | read at FIELD@0x89a0: not read |
| `G[0x799bdc]` | 1 |  | 90 | 1 | no reader |
| `G[0x799fc4]` | 1 |  | 103 | 1×65, 3×38 | read by BRIEF, FIELD, MAP@0x130d6, TACTICS: not read |
| `G[0x79a3ac]` | 1 |  | 103 | 40..384 | a frame's width in the picture (FIELD@0x8962..0x8970) |
| `G[0x79a794]` | 1 |  | 103 | 44..640 | a frame's height (FIELD@0x897e..0x898c) |
| `G[0x79ab7c]` | 1 |  | 4 | 1 | FIELD: not read |
| `G[0x79af64]` | 1 |  | 14 | 4×13, 16 | frames in a row of the picture (FIELD@0x8977..0x897e) |
| `G[0x79b34c]`, `G[0x79b734]` | 1 |  | 14 | 16; 1000 | FIELD: not read (likely the frame count and time) |
| `G[0x79bb1c]`, `G[0x79bf04]` | 1 |  | 9 | 5, 10, 20; 500 | FIELD: not read |
| `G[0x79cea4]` | 1 |  | 103 | MO001A.AGF … | the picture (FIELD@0x7f6f, @0x87c4) |

`G[0x798083]`, cell 0 before the grid, is the object in hand: MAP and BRIEF set it from the field's `G[0x79e25e][k]`
(FMINIT's; `MAP@0x1307d`..`0x13084`, BRIEF@0x1f0d). OBINIT serves the battle field (FIINIT, FMINIT) more than the world.

### RUSESEEK and RUSEACT (a ruse's targets and its action)

These are not tables but the RSINIT ruses' code, on the one chain with two columns: `G[0x7d1ae2]` [32][2], slot × 2 +
column, column 0 RUSESEEK and column 1 RUSEACT (`INIT2@0x1b6`, `@0x1bb`; `$1$AUTORUN@0xd0`, `@0xd5` slot 1;
`$3$AUTORUN@0xd0`, `@0xd5` slot 3; `$2$AUTORUN` sets none).

- **RUSESEEK** (call-script id 15992) switches on the ruse in play `G[0x7bcdb9]`, RSINIT's cell 0 ("RSINIT" above), with
  cases 1 to 11, 21, 22, 26, 27, 31, 32, 36, 37, 41, 42, 46 and 47, and lists the ruse's targets in `G[0x7bdc97]`
  [..][1000] with counts from `G[0x7bec38]`. It sets `G[0x7bed04]` to 1 on entry and 0 on exit (`RUSESEEK@0x1a`,
  `@0x413`), which RSRTN and RUSE test. It reads the zones and the sea obstacles (`G[0x605bc2]`, RUSESEEK@0x518;
  `G[0x1fc33b]`).
- **RUSEACT** (15781, 0x3da5) carries the ruse out, by the same switch.
- **The walkers.** RUSE (`RUSE@0x8e4`, `@0x9cc`) and RSRTN (`RSRTN@0x1fb`, `lookup-array-2d (G[0x7d1ae2]) slot 0x2 0x0`)
  walk column 0. No walker reads column 1: MAP calls RUSEACT itself (`MAP@0x8be8`, `call-script 0x3da5`), so the
  appends' RUSEACT fragments are never run. `$1$RUSESEEK`, `$1$RUSEACT`, `$3$RUSESEEK` and `$3$RUSEACT` are empty
  value switches on `G[0x7bcdb9]` that exit.
- **The ruse in play** is set by MAP (`MAP@0x3174`, `@0x81ba`, `@0x8bf9`; cleared at `@0x8c2a`), RUSE (`@0x6a8`,
  `@0x846`) and RSRTN (`@0x1d9`). It lies above the prefix.

### How MAP uses them

MAP is the sea map and the turn loop. It reads the world's settings for its size and tiles (`G[0x605ba4]`, `G[0x605ba5]`
from `MAP@0x1b8`), the zones' and areas' names when it shows them (`MAP@0x2044e`, `@0x205c3`), and a ruin's name,
picture and discovery line when one is found (`MAP@0x20956`, `@0x22a73`, `@0x22caf`). It draws the shut areas' blockade
pictures (`MAP@0x17334`..`0x173f4`), the obstacles' markers (`MAP@0x17489`..`0x175b6`) and the areas' markers
(`MAP@0x26d19`..`0x26e63`). It counts the turns (`G[0xb19f]` + 1 at `MAP@0xd0a1`), and in one stretch of code
(`MAP@0x1577b`..`0x1651a`) it runs SETREIN in modes 1 to 4, SETREEF in modes 1 to 4, SETRUIN to check and place a ruin,
and SETMOOR's check of a blockade (mode 1): the reinforcements, obstacles, ruins and blockades of the turn. When in the
turn these run is not read. When a fleet moves it routes with LANESEEK, and on entering an area takes the area's costs
from the side (`MAP@0x168e7`..`0x1698b`) and offers the way to another world (`MAP@0x16cca`..`0x16e37`). For a battle it
sets the field from the area, the zone or the ruin's floor (`MAP@0x12ec3`, `@0x12f50`, `@0x12f6d`). It reads STINIT's
`G[0x42a3b7]` and `G[0x42a3f3]` (`MAP@0xa5e4`) and OBINIT's object kinds (`MAP@0x13089`), which are not read here.

### What is saved

None of the eleven tables is saved: all lie above the prefix (`0x34f102`; `0x3f0` for strings). The boot tables are
written at every boot and every load, because INIT2 runs at both (`SYSTEM4@0x243`), on a load with the save's cells
already back; the on-demand ones are rebuilt for the saved world by INIT2's SETWORLD in mode 1 (`INIT2@0x309`). So a
change to any of them reaches an old save at its next load. The cells below the prefix that the world's scripts keep:

| cell | kept by | what |
|---|---|---|
| `G[0x107f7]` | INITGAME, CHANGEWORLD, DEBUGMAP | `current_world`, the world in play |
| `G[0x10802]`, `G[0x10803]` | MAP@0x16e27, @0x16e37 | `world_destination` and `world_destination_area`, CHANGEWORLD's inputs |
| `G[0x10808]`, `G[0x10807]` | CHANGEWORLD@0x16c, MAP | the sea area and the zone in play |
| `G[0x9df0]` | GAMESTART, DEBUGMAP@0x649 | `current_scenario`, a STINIT id |
| `G[0xb19f]`, `G[0xb19a]` | INITGAME@0x138, MAP@0xd0a1; MAP@0xd282 | `map_turn` and `player_force` |
| `G[0x1fbf53]` [1000] | SETMOOR@0xc8 | `blockade_open_flags`: by MOINIT area, 1 once opened |
| `G[0x1fc33b]` [1000] | SETREEF@0x524, @0x579 | `sea_area_obstacle_kinds`: by area, the RFINIT kind on it, or 0 |
| `G[0x1fde93]`, `G[0x1fe27b]`, `G[0x1fe663]`, `G[0x1fea4b]` [1000] | SETREEF | by RFINIT id: active, times come, start turn, end turn |
| `G[0x1fcef3]`, `G[0x1fd2db]`, `G[0x1fd6c3]`, `G[0x1fdaab]` [1000] | SETREIN | by REINIT id: active, times come, start turn, last turn |
| `G[0x34624e]`, `G[0x346636]` [1000] | SETRUIN@0x3fb, @0x40f | `ruin_states` (bit 0 placed) and `ruin_zones` (the zone it is in), by RUINIT id |
| `G[0x34624d]`, `G[0x34624a]`, `G[0x34624b]` | BRIEF, MAP, AFTERMATH | the ruin, the DUINIT row and the floor in play |
| `G[0x1f945b]` [zone][k] | SETHARVEST@0xde | a copy of ZOINIT's `G[0x6082d2]` |
| `G[0x340592]`, `G[0x3405f6]`, `G[0x34065a]` [fleet] | SETWORLD, SETREIN | a fleet's ship, side and area, set from MOINIT and REINIT (the fleets' cells) |
| `G[0x3434d8]`, `G[0x3442e8]` [legion] | SETWORLD, SETREIN, BRIEF | a legion's set and its units' levels, set from ZOINIT, REINIT and DUINIT |

`label_564` of SETWORLD clears the per-world saved cells for a new world (`SETWORLD@0x51`, `@0x56b`..), so the
blockade, obstacle, reinforcement and ruin states start again in each world. Some cells the scripts keep lie above the
prefix and are not in a save: the area's fleet `G[0x7927b9]` and the zone's legion `G[0x7923d1]` (SETWORLD@0x1ec,
@0x3b3), the ruse in play `G[0x7bcdb9]`, RUSESEEK's lists and the scenario menu `G[0x42a2ec]`. SETWORLD's rebuild
(mode 1) does not set the first two; whether something else does after a load is not read.

## Duels and the on-demand tables

This part reads DLINIT, a boot table, and six on-demand `*INIT` tables: DCINIT, FRINIT, EVINIT, DPINIT, SHINIT and
DDINIT. It also reads three chain scripts that are not tables: TUMES, READY and SETSSBONUS. INIT2 puts each on-demand
script in slot 0 of a hook chain, and `$1$AUTORUN`, `$2$AUTORUN` and `$3$AUTORUN` put their fragments in slots 1, 2 and
3 ("Hook chains" above). None of them is in the boot image, so what follows is read from the listings and from the
screens that walk the chains. The values were taken by running each branch of each script and fragment in a small
evaluator over the listings (a scratch script the project does not keep), with the selector set to the branch's value.

Several cells recur, most of them named by other parts of this document:

- **Forces.** A force is 0 to 99. `player_force` `G[0xb19a]` is the player's force, and `G[0x1feefb]` the force a
  walk is about (MAP@0xd2a0 and @0xd2f1 copy one to the other). A force's cells are `force_factions`
  `G[0x1fef60 + force]` (its FBINIT faction), `force_ranks` `G[0x1ff028 + force]` (1 to 10; MAP@0x11dbf caps it at
  10), `force_resources` `G[0x1ff08c + 7 × force + k]` and `force_flagships` `G[0x30be1c + force]`.
- **More force cells.** `G[0x30be80 + force]` is 1 for a force the player controls: GAMESTART@0xc83 sets it for
  `player_force`. `G[0x1fefc4 + force]` holds the force's rings, which DOCK names 所持円環. `G[0x30bd54 + force]` is
  read here as its 支配力. MAP@0xb6f9..0xb75c and DOCK@0x34fc..0x355f keep it between 0 and `G[0x30bdb8 + force]`, the
  支配力上限 that DCINIT raises. A battle's loser survives while both are above 0 (MAP@0x13fca..0x13ff4).
- **Resources.** Resource k is one of the seven names INIT2 writes at `GS[0x17e5d]`: 鉱物, 植物, 財宝, 家畜, 魔品,
  木材, 水 (SHOP@0x1857 draws them).
- **Flags.** Flag n is `scene_played_flags` `G[0x13b9 + n − 1]`, true when 1.
- **The turn and the scenario.** `map_turn` `G[0xb19f]` is the turn count (MAP@0xd0a1 adds 1). `current_scenario`
  `G[0x9df0]` is the STINIT scenario: GAMESTART sets it from the chosen start (GAMESTART@0x879), and DEBUGMAP sets it
  to `player_force` + 1 (DEBUGMAP@0x649).
- **Fallen main forces.** `G[0xb1a1]` counts them. After a battle, when the loser has no 支配力 left and its faction
  is 1 to 6, MAP gives the loser's items 1 to 6 to the winner and adds 1 (MAP@0x13fca..0x140fe).

### DLINIT (duels)

Leader `GS[0x1886b]` (the name), capacity 100; 6 records, ids 1 to 6, all in the base (`$1$DLINIT`, `$2$DLINIT` and
`$3$DLINIT` are an `exit` each). The integer arrays are back to back from `G[0x79784e]` to `G[0x798081]`, 100 cells
per column.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `duel_kinds` `G[0x79784e]` | 1 |  | 6 | 1×3, 2×3 | Where the duel is offered, a mask of `duel_context`: 1 the map, 2 shop 1 (SETDUEL@0x156..0x172). |
| `duel_factions` `G[0x7978b2]` | 2 | 0..1 | 6 | 9×3, 19×2, 102 | Side k's faction; 0 is the player's, `force_factions` of `player_force` (SETDUEL@0x1c8..0x1f4). FIELD copies it to the battle side's faction `G[0x79e3f8 + k]` (FIELD@0x2af..0x2c6). |
| `duel_legion_sets` `G[0x79797a]` | 2 | 0..1 | 6 | 301..307 | Side k's LBINIT legion set. FIELD puts it in `legion_sets` `G[0x3434d8 + 0xc6 + k]` (FIELD@0x2de..0x2f0). |
| `duel_formations` `G[0x797a42]` | 2 | 0..1 | 6 | 1×12 | Side k's formation, copied to `battle_side_formations` `G[0x79e3fb + k]` (FIELD@0x4a5..0x4b7). |
| `duel_voices` `G[0x797b0a]` | 1 |  | 6 | SON1029.OGG.. (14219..14224) | A voice per duel. No reader was found. |
| `G[0x797b6e]` | 1 |  | 6 | 1×1, 2×1, 3×2, 4×1, 5×1 | No reader was found. |
| `duel_fields` `G[0x797bd2]` | 1 |  | 6 | 151×3, 152, 153, 154 | The battle field, copied to `field_id` `G[0x10805]` (FIELD@0x4bf..0x4c6). 0 would mean no battle (SYSTEM4@0x347). |
| `duel_bgms` `G[0x797c36]` | 1 |  | 6 | 19×6 | The battle's music, copied over `field_bgm` `G[0x79d28c]` in a duel (FIELD@0x72e..0x73c). |
| `duel_scenes` `G[0x797c9a]` | 4 | 0..3 | 6 | 1320..5000, 16 distinct | Scene numbers. Column 0 plays before the battle (SYSTEM4@0x2f5..0x317), column 1 + result after it (SYSTEM4@0x377..0x3a7). |
| `duel_required_flags` `G[0x797e2a]` | 3 | 0 | 6 | 2122, 2341, 3101, 3401, 3501, 7063 | Flags that must all be true (SETDUEL@0x22f..0x268). |
| `duel_barring_flags` `G[0x797f56]` | 3 | 0 | 6 | 21×2, 23×2, 24, 25 | Flags that must all be false (SETDUEL@0x289..0x2c2). |
| `duel_names` `GS[0x1886b]` | 1 |  | 6 | 魔術師と見張り / ルェアイを襲う / 魔術師の反乱 | The name. No reader was found. |

How the duels run:

- **SETDUEL lists them.** MAP sets `duel_context` `G[0x34617d]` to 1 (MAP@0x5a08) and runs SETDUEL (MAP@0x5a0d). SHOP
  sets it to 2 for shop 1, or to 0 for any other shop, runs SETDUEL and clears it (SHOP@0x57..0x75).
- **The test.** SETDUEL runs only when `G[0x9dee]` is 0. It first finds, for each faction, a legion where the faction's
  leader serves (SETDUEL@0x18..0xe8, through FBINIT's `faction_leaders` `G[0x7816c3]`). For each id it keeps
  `duel_states` `G[0x34617e + id]` when bit 4 is set. Otherwise it clears the state and tests the duel
  (SETDUEL@0x116..0x13e). A side with no legion set needs its faction's leader in a legion (SETDUEL@0x1af..0x20e).
  The flags must hold. Then it sets bit 0 (SETDUEL@0x2cd).
- **The list.** A duel whose state is exactly 1 and whose kind matches `duel_context` goes into `duel_list`
  `G[0x3461e2 + n]`, counted by `duel_list_count` `G[0x346246]` (SETDUEL@0x141..0x185).
- **The map plays them.** When the list is not empty, MAP starts the duel sequence (MAP@0x5a10..0x5a48). SYSTEM4's
  mode loop takes the listed duels in turn, by `duel_list_position` `G[0x346247]`, and sets `duel_in_play`
  `G[0x34617c]` (SYSTEM4@0x2b1..0x2d4). Each duel takes three passes (SYSTEM4@0x2f5..0x3cb):
  - The first pass plays scene column 0 (`system_mode` `G[0x0]` = 1, `current_scene_id` `G[0x3f1d]` = the scene) and
    sets bit 1.
  - The second pass starts the battle when `duel_fields` is nonzero (`G[0x0]` = 2) and sets bit 2.
  - The third pass plays the result's scene, sets bit 4 + `G[0x346160]` and bit 3, and moves on to the next duel.
  FIELD builds the two sides from `duel_factions`, `duel_legion_sets` and `duel_formations` (FIELD@0x28f..0x4b7).
- **The result.** `G[0x346160]` is 0 when the first side won: MAP then takes the second side as the loser
  (MAP@0x13f97..0x13faf). So bit 4 marks a duel the first side won, and SETDUEL keeps it for good. A lost duel is
  cleared and tested again on the next call.

### The demand chains

The chains are the `<table>_chain_script_ids` that INIT2 and the appends' drivers fill at boot ("Hook chains"). Each
walker indexes its chain with a counter of its own, 0 to 31, and runs every nonzero slot. SETSSBONUS's walker is the
exception: it calls one slot (below).

| chain | script | walker | selector |
|---|---|---|---|
| `ready_chain_script_ids` `G[0x7d1882]` | READY | SETADVFLAG@0x1d (from DEAL@0x148 and MAP@0x2ca03) | none |
| `shinit_chain_script_ids` `G[0x7d19a2]` | SHINIT | DEAL@0xfe | `shop_in_play` `G[0x346249]` |
| `ddinit_chain_script_ids` `G[0x7d19c2]` | DDINIT | SETDEED@0x4a | `player_force` `G[0xb19a]` |
| `dcinit_chain_script_ids` `G[0x7d19e2]` | DCINIT | SETDOCK@0x61 | `dock_ship_kind` `G[0x7a9d6c]` |
| `frinit_chain_script_ids` `G[0x7d1a02]` | FRINIT | SETFORCE@0x238, ADDUN@0x2f0, MAP@0x11e27, @0x121d5, @0x129bf, @0x12a81 | `force_chain_force` `G[0x786a5b]` |
| `evinit_chain_script_ids` `G[0x7d1a22]` | EVINIT | MAP@0xd318, @0x11d98 | `force_chain_force` |
| `dpinit_chain_script_ids` `G[0x7d1a42]` | DPINIT | MAP@0x12b18 | `force_chain_force` |
| `tumes_chain_script_ids` `G[0x7d1a82]` | TUMES | TUTORIAL@0x416 | `tutorial_current` `G[0x605b9f]`, `tutorial_page` `G[0x605ba0]` |
| `setssbonus_chain_script_ids` `G[0x7d1aa2]` | SETSSBONUS | FIELD@0x2803 | `G[0x50e196]`, a skill |

These fragments carry something:

- `$1$DCINIT` (one ship kind), `$2$SHINIT` and `$3$SHINIT` (one shop each).
- `$1$FRINIT`, `$3$FRINIT`, `$1$EVINIT`, `$3$EVINIT`, `$1$DPINIT` and `$3$DPINIT` (the appends' factions).
- `$1$READY`, `$3$READY` and `$3$SETSSBONUS`.

The rest are an `exit`: `$2$DCINIT`, `$3$DCINIT`, `$1$DDINIT`, `$2$DDINIT`, `$3$DDINIT`, `$1$SHINIT`, `$2$FRINIT`,
`$2$EVINIT`, `$2$DPINIT`, `$2$READY`, `$1$SETSSBONUS` and the three `$n$TUMES`. Slot 2 of the SETSSBONUS chain is never
set.

`force_chain_force` `G[0x786a5b]` selects three chains: FRINIT, EVINIT and DPINIT. Each MAP walker sets it to
`G[0x1feefb]` and sets it back to 0 afterwards. In MAP's sequence for a force's turn, EVINIT runs first, at MAP@0xca9c
(label_11d37). DPINIT follows at MAP@0xca9f (label_12ad9), then FRINIT's allowance step at MAP@0xcaa5 (label_1292a).
MAP@0xc9f2..0xca0c runs a shorter form without EVINIT and DPINIT. EVINIT also runs at MAP@0xd2f6..0xd333.

### DCINIT (a ship kind's dock investments)

No leader. The selector is `dock_ship_kind` `G[0x7a9d6c]`, a ship kind (SBINIT id). A record is an investment: capacity
100. SETDOCK does the walk. In mode 0 (`G[0x7923d0]` = 0) with a kind `G[0x7923ca]` above 0, it clears the arrays
(label_82, SETDOCK@0x82..0x132), sets the selector and walks the chain (SETDOCK@0x2d..0x81). Mode 1 only clears them.
The callers pass a ship's `ship_kinds` `G[0x340592 + ship]` (SETSHIP@0x23c..0x246, DOCK@0x191c..0x1932,
DEBUGMAP@0xbe9). The arrays are back to back from `G[0x7a9d6d]` to `G[0x7aaca8]`, right after the selector.

The base has kinds 1 to 6 (96, 95, 94, 94, 98 and 95 records), 7 (10), 15 (2) and 38 (10). `$1$DCINIT` adds kind 51
(10 records, all named 敵専用成長). `$2$` and `$3$` are empty. SBINIT names the kinds `GS[0x18703 + kind]`: 1 is
ディベード・コンパニロ, 7 バレンティア・ソール, 15 and 38 ギルティニア号.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `dock_investment_names` `GS[0x18cb8]` | 1 |  | 1..98, 604 records | 鉱石2000投資 / 鉱石4000投資 / 敵専用成長 | The name (DOCK@0x2f58, @0x38d6). |
| `dock_investment_sort_keys` `G[0x7a9d6d]` | 1 |  | all | 10..1750 | DOCK sorts the list by it (DOCK@0xbff). Nonzero marks a record (DOCK@0x1060, SETSHIP@0x266). |
| `dock_investment_ranks` `G[0x7a9dd1]` | 1 |  | 385 records | 1..10 | A force rank. An AI owner gets the record when 0 < value ≤ its rank (SETSHIP@0x29a..0x2c4). |
| `dock_investment_ship_level_gains` `G[0x7a9e35]` | 1 |  | all | 1×574, 3×10, 5×2, 6×18 | Added to the ship's level `G[0x342fc2 + ship]`, which SBINIT's `G[0x78f1ea + kind]` starts (SETSHIP@0xbe, @0x36d). |
| `dock_investment_stat_gains` `G[0x7a9e99]` | 8 | 0..7 | 487 records | 1..100 | 0 移動 to the ship's `G[0x343026]`; 1 軍団数 to the owner's `G[0x1ff3ac]`; 2 予備部隊数 to the owner's `G[0x318554]`; 3 支配力上限 to the owner's `G[0x30bdb8]`; 4 砲撃, 5 充填, 6 収奪 and 7 耐久 to the ship's `G[0x3407ea]`, `G[0x34084e]`, `G[0x343152]` and `G[0x34321a]` (SETSHIP@0x37b..0x474; labels DOCK@0x29f1..0x2c77). |
| `dock_investment_items` `G[0x7aa1b9]` | 1 |  | 90..94 | 7, 8, 9, 26, 174 | An ITINIT item given on investing (ADDITEM, DOCK@0x37da..0x37e9). DOCK draws its picture `G[0x515793 + item]` and name `GS[0x15aaf + item]`; 174 is 投石機設計図. |
| `dock_investment_devices` `G[0x7aa21d]` | 1 |  | 1..20, 112 records | 1..17 | A DVINIT id. DOCK shows `GS[0x15857 + id]` and "LV＋1". SETSHIP adds 1 to `G[0x3408b2 + 100 × ship + id]`, at most 3, when `G[0x50e5e5 + id]` is set (SETSHIP@0x47b..0x4cb). |
| `G[0x7aa281]` | 1 |  | none | | Cleared by SETDOCK, never written, no reader. |
| `dock_investment_costs` `G[0x7aa2e5]` | 7 | 0..6 | 1..94, 537 records | 100..126500 | What the force's deposit in each resource must reach (DOCK@0x154e..0x15a4). |
| `dock_investment_required_flags` `G[0x7aa5a1]` | 3 | 0 | 7 records | 2152..7050 | Flags needed to invest (DOCK@0x16ab). |
| `dock_investment_barring_flags` `G[0x7aa6cd]` | 3 |  | none | | Flags that bar investing (DOCK@0x16ef). Unwritten. |
| `dock_investment_minimum_turns` `G[0x7aa7f9]` | 1 |  | none | | The least `map_turn` (DOCK@0x15a8..). Unwritten. |
| `dock_investment_minimum_first_deed_scores` `G[0x7aa85d]` | 1 |  | none | | The least `deed_first_score_total` `G[0xb19d]`. Unwritten. |
| `dock_investment_minimum_second_deed_scores` `G[0x7aa8c1]` | 1 |  | none | | The least `deed_second_score_total` `G[0xb19e]` (..DOCK@0x1646). Unwritten. |
| `dock_investment_rings` `G[0x7aa925]` | 1 |  | 89..97, 30 records | 2..6 | Rings needed, `G[0x1fefc4 + force]` ≥ value (DOCK@0x1647); the names read 所持円環N個. |
| `dock_investment_prerequisites` `G[0x7aa989]` | 1 |  | 1..97, 555 records | 1..96 | A record that must be invested first; until then this one is not listed (DOCK@0x1095..0x10c8). |
| `dock_investment_required_items` `G[0x7aa9ed]` | 1 |  | none | | An item the force must hold, `G[0x2f36b4 + 1000 × force + item]` > 0 (DOCK@0x10c9). Unwritten. |
| `dock_investment_listing_required_flags` `G[0x7aaa51]` | 3 | 0 | 8..94, 223 records | 8001×218, 2152, 2217 | Flags needed for the record to be listed (DOCK@0x111a). GAMESTART@0x1224 sets flag 8001. |
| `dock_investment_listing_barring_flags` `G[0x7aab7d]` | 3 |  | none | | Flags that hide the record (DOCK@0x1174). Unwritten. |

How the investments work:

- **The deposit.** DOCK moves a force's resources from its stock to `force_dock_deposits` `G[0x340271 + 7 × force + k]`,
  100 at a time (DOCK@0x9d3..0xa22). A second action fills the deposit up to a chosen record's cost, taking the
  difference from the stock (DOCK@0xa6d..0xb7e). Costs are thresholds of the deposit, and an investment does not use
  the deposit up.
- **Investing.** After each change DOCK goes through ids 1 to 99 (label_3235, DOCK@0x3235..0x32a6). A record that is
  listed (label_105b) and whose conditions hold (label_14fa) becomes invested: `force_dock_investments`
  `G[0x33db61 + 100 × force + id]` = 1 (DOCK@0x3291..0x329c).
- **Cancelling.** DOCK copies the deposit, the stock and the investments when it opens (DOCK@0x11f..0x174).
  Cancelling puts them back (label_1744, DOCK@0x1744..0x17f8, from DOCK@0x905), along with the force's 支配力
  (DOCK@0x180d..0x1814). An investment is keyed by the force and the record id, not by the ship kind (DOCK@0x1076
  reads it the same way).
- **What SETSHIP applies.** DOCK reruns SETSHIP in mode 0 for its ship `G[0x34052d]` when cancelling and when closing
  (DOCK@0x1800..0x180a, @0x1e95..0x1e9f). An AI owner (`G[0x30be80]` = 0) gets every record whose rank it has reached.
  A player owner gets the records it invested in, read through `G[0x33db61 + 100 × G[0x3405f6 + ship] + id]`, where
  `G[0x3405f6 + ship]` is the ship's owner.

### FRINIT (a force's growth, by faction and rank)

No leader. The selector is `force_chain_force` `G[0x786a5b]`, the force. A record is the force: capacity 100. Each
branch tests the force's faction `force_factions` `G[0x1fef60 + force]`, then its rank `force_ranks` from 1 to 10, and
writes that force's row. The base has 14 factions (1 to 7, 47, 67 to 71 and 101), `$1$FRINIT` one (46) and
`$3$FRINIT` 18 (50 to 55, 57, 58, 60 and 72 to 80). `$2$FRINIT` is empty. A force of any other faction gets no row.

The walkers set the selector, walk, and set it back to 0. Each clears only the arrays it uses:

- SETFORCE, as it sets a force up, clears the legion sets and the allowances (SETFORCE@0x1fe..0x253).
- ADDUN, when the level argument `G[0x7923cb]` is 0, clears the level bonuses (ADDUN@0x2c9..0x30b).
- MAP clears the bonuses at MAP@0x11e05, the legion sets at MAP@0x121b3, the allowances and `G[0x313478]` at
  MAP@0x1297a..0x12995, and the spoils at MAP@0x12a5f.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `force_growth_unit_level_bonuses` `G[0x786a5c]` | 1 |  | the force | rank − 1 in all 330 branches (0 to 9) | Added to a new unit's level (ADDUN@0x347..0x36a). MAP adds the change to the force's units when the rank changes (MAP@0x11efe, @0x12046..0x12078). |
| `force_growth_legion_sets` `G[0x786ac0]` | 10 | 0..9, 3 to 10 per row | the force | 1..1243, 213 distinct | LBINIT legion sets for the force's legions. MAP and SETFORCE copy them to `legion_sets` `G[0x3434d8 + legion]` and run SETLEG in mode 1 (MAP@0x12276..0x122cc, SETFORCE@0x377..0x3cb). |
| `force_growth_recovery_allowances` `G[0x786ea8]` | 7 | 0..6 | the force | 25..950 | Per resource. Copied to `force_recovery_allowances` `G[0x313478 + 7 × force + k]`: by MAP for the force in turn (MAP@0x129fc..0x12a12), and by SETFORCE for an AI force (SETFORCE@0x258..0x2a5). |
| `force_growth_spoils` `G[0x787164]` | 7 | 0..6 | the force | 300..900, one value a row but in one branch | What a defeated force yields: the winner's `force_resources` get it (MAP@0x167dc..0x16819, @0x16843..). |

- **The allowance.** CALCRECOVERY pays a force's recovery cost in each resource. For the player's force it takes the
  cost from `force_resources` alone (CALCRECOVERY@0x815..0x847). For any other force it takes the cost from
  `force_recovery_allowances` first and the rest from `force_resources` (CALCRECOVERY@0x84a..0x8de).
- **The pattern.** Faction 1's legion sets are 1 to 10, faction 2's 11 to 20, and so on. Factions 46 and 47 use 351
  to 355 and 361 to 365. The append factions run up to 1243. A row grows from 3 or 4 legions at rank 1 to 10 at the
  top ranks.

### EVINIT (rank-up events)

No leader and no record table: EVINIT is a list of rules. The selector is `force_chain_force`. Each rule tests the
faction, often `current_scenario`, and a condition. When the rule's step k has not fired yet, it adds 1 to the force's
`force_ranks` and sets bit 0 of `force_rank_rule_flags` `G[0x313734 + 100 × force + k]`. A step has not fired while
that bit is clear (EVINIT@0x0..0x71 is the first rule). Those two cells are all EVINIT writes. MAP runs it at
MAP@0xd2f6..0xd333 and in its rank step (MAP@0x11d76..0x11db3). The rank step then caps the rank at 10 and refreshes
the force when the rank changed (MAP@0x11db8..0x11df1).

- **The base**, 215 rules. Factions 1 to 6 each have one block for every scenario from 2 to 7 but f + 1, the one in
  which faction f is the player's, and a default block for any other scenario (EVINIT@0x942.. for faction 1). Each
  block has five steps: k = 1 to 4 when `G[0xb1a1]` = k, and k = 5 when `G[0xb1a1]` = 4 and the force's 支配力
  `G[0x30bd54 + force]` is at most 20 (EVINIT@0x0..0x1d2). Factions 7 (in scenario 5), 47 (in 9) and 67 to 71 (in 8)
  have five steps on 支配力 alone, at most 80, 60, 40, 20 and 5.
- **`$1$EVINIT`**, five rules: faction 46 in scenario 21, the same 支配力 steps.
- **`$3$EVINIT`**, 170 rules: factions 50 to 60 and 72 to 80 in scenarios 26 to 29. They have up to ten steps on
  支配力 thresholds from 980 down to 5. One rule tests flag 8134 `G[0x337e]` instead (`$3$EVINIT@0x1d3f`).
- Every step fires once, since the flags are saved and nothing clears them.

### DPINIT (a force's AI policy)

No leader and no record table, like EVINIT. MAP runs it in its turn sequence (label_12ad9, MAP@0x12ad9..0x12b38).

- **A rule.** Each rule tests the faction and the scenario, and sometimes `G[0xb1a1]` or the force's 支配力. It sets
  `force_ai_policies` `G[0x313414 + force]` to a value, and bit 0 of `force_policy_rule_flags`
  `G[0x315e44 + 100 × force + k]` (DPINIT@0x0..0x3a is the first rule).
- **No rule tests the flag.** A rule that holds sets the policy again every turn, and the last such rule of the walk
  wins. No script reads `G[0x315e44]`.
- **The base**, 297 rules: factions 1 to 7, 47 and 67 to 71, in scenarios 2 to 9. The policies set are 1×8, 2×34,
  3×73, 4×181 and 6×1. A block often starts with an unconditional rule. Later rules raise the policy as 支配力 falls
  (at most 60, then 20, and the like) or as `G[0xb1a1]` grows.
- **`$1$DPINIT`**: faction 46 in scenario 21. The policy is 3, then 4 once 支配力 is at most 50
  (`$1$DPINIT@0x0..0x6b`).
- **`$3$DPINIT`**, 28 rules: factions 50 to 55, 60 and 72 to 80, in scenarios 26, 27 and 29, policies 2, 3 and 4.
- **Where the policy comes from.** SETFORCE sets it from FBINIT's `faction_ai_policies` (SETFORCE@0x87..0x95) and
  clears it when it removes a force (SETFORCE@0x698). The maps part lists its readers, the enemy routines MVRTN,
  SORTN, SATRTN, SMVRTN and RSRTN. What each value does was not read.

### SHINIT (the shops' offers)

No leader. The selector is `shop_in_play` `G[0x346249]`. MAP@0x71b7 and TITLE@0x77e set it, and SCJUMP tests it. The
base writes shops 1 and 2, `$2$SHINIT` shop 3 and `$3$SHINIT` shop 4; `$1$SHINIT` is empty. A record is an offer slot:
capacity 1000. DEAL clears the arrays from `G[0x7a10cc]` to the end of `G[0x7a9984]` (DEAL@0x78..0xdc). It walks the
chain with the index `G[0x34f12b]` (DEAL@0xe1..0x116) and then calls SHOP. It does not clear the header or
`shop_offer_sort_keys`. Shop 1 has 124 offers, shop 2 53, shop 3 11 and shop 4 56: 244 in all, ids 1 to 155.

The header is four cells, one shop at a time:

| array | values | holds |
|---|---|---|
| `shop_keeper_picture` `G[0x7a0ce0]` | shops 1 and 4: CS019BA.AGF (15401); shop 2: 3261; shop 3: an append-2 picture | The keeper's picture, texture 0x4b (SHOP@0x12e7). |
| `shop_keeper_character` `G[0x7a0ce1]` | 19 (shops 1, 2, 4), 42 (shop 3) | The keeper (SHOP@0xd9, @0x2478). |
| `shop_keeper_voices` `G[0x7a0ce2]` | shop 1: LOU0229.OGG, LOU0230.OGG | 0 on opening (SHOP@0x188), 1 on leaving (SHOP@0x2527). |

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `shop_offer_sort_keys` `G[0x7a0ce4]` | 1 |  | 244 | 10..1460 | The order of the list (SHOP@0xae0). |
| `shop_offer_kinds` `G[0x7a10cc]` | 1 |  | 244 | 1×70, 2×139, 3 to 9 ×5 each | What is bought, which also picks the tab (SHOP@0xb23..0xb87). 1 is an ITINIT item, given with ADDITEM (SHOP@0x7ea..0x815) and refused while the force holds it (`G[0x2f36b4 + 1000 × force + item]`, SHOP@0x76e). 2 is a unit, added with ADDUN with `G[0x7923ca]` the thing and `G[0x7923cb]` the amount (SHOP@0x81b..0x84d), and refused once the force has `G[0x318554 + force]` units. 3 to 9 buy the amount of resource kind − 3 (SHOP@0x1195..0x11cd). |
| `shop_offer_things` `G[0x7a14b4]` | 1 |  | 209 | items 24..447; classes 2201..9161 | The item (kind 1) or the unit's CLINIT class (kind 2). ADDUN resolves the class through CLINIT's `G[0x43c22e + class]` (ADDUN@0x4c..0x82). |
| `shop_offer_amounts` `G[0x7a189c]` | 1 |  | 174 | units 3..22; resources 100 | A unit's level, or the amount of a resource (SHOP@0x841, @0x11c6). |
| `shop_offer_price_resources` `G[0x7a1c84]` | 7 | 0..5 | 244 | 1..7 | The resource of each price column, plus 1 (SHOP@0xef1..0xfdf). |
| `shop_offer_price_amounts` `G[0x7a37dc]` | 7 | 0..5 | 244 | 40..8880 | The amount, times the shop's percent / 100, paid from `force_resources`. |
| `shop_offer_price_options` `G[0x7a5334]` | 7 | 0..5 | 244 | 1×362, 2 to 6 ×35 each | The option number: the columns that share one are one way to pay. |
| `shop_offer_force_masks` `G[0x7a6e8c]` | 1 |  | 28 | 2..64, one bit each | Bit `player_force` must be set (SHOP@0xbe5). |
| `shop_offer_required_flags` `G[0x7a7274]` | 3 | 0..2 | 174 | 2442..9186 | Flags that must be true (SHOP@0xcec). |
| `shop_offer_barring_flags` `G[0x7a7e2c]` | 3 | 0..2 | 80 | 8003×62, 8052..8057 | Flags that must be false (SHOP@0xd46). |
| `shop_offer_minimum_turns` `G[0x7a89e4]` | 1 |  | 9 | 10, 20, 30 | The least `map_turn` (SHOP@0xc10). |
| `shop_offer_minimum_first_deed_scores` `G[0x7a8dcc]` | 1 |  | none | | The least `deed_first_score_total` (SHOP@0xc26). Unwritten. |
| `shop_offer_minimum_second_deed_scores` `G[0x7a91b4]` | 1 |  | none | | The least `deed_second_score_total` (SHOP@0xc3c). Unwritten. |
| `shop_offer_rings` `G[0x7a959c]` | 1 |  | 27 | 2×19, 3×5, 6×3 | Rings needed, `G[0x1fefc4 + force]` ≥ value (SHOP@0xc52..0xc67). |
| `shop_offer_minimum_resources` `G[0x7a9984]` | 1 |  | none | | The least sum of `force_resources` (SHOP@0xc6f..0xcb9). Unwritten. |

- **The percent.** It starts at 100 and drops by 10 for each level of device 17 on the player's flagship,
  `G[0x3408b2 + 100 × force_flagships + 17]` (SHOP@0x96f..0x9a4).
- **Duels.** As shop 1 opens, it lists its duels (DLINIT above).
- **What is kept.** SHOP keeps no record of a purchase. It changes `force_resources`, and ADDITEM and ADDUN add the
  thing bought. So every offer is offered again on the next visit.

### DDINIT (deeds, by player force)

No leader. The selector is `player_force` `G[0xb19a]`. The base has six branches, 1 to 6, of 11 records each (ids 1
to 11). `$1$`, `$2$` and `$3$DDINIT` are empty. A record is a deed: capacity 1000.

How SETDEED runs:

- It runs only when `G[0x9dee]` is 0. It zeroes the two totals and sorts the ids by `deed_done_orders`
  (SETDEED@0x18).
- It walks the chain (SETDEED@0x4a..0x5f). It never clears the arrays.
- It goes through ids 1 to 999 (SETDEED@0x65..0xea). A deed that has a score and is not done yet is tested
  (label_f0). A done deed adds its two scores to the totals (SETDEED@0xc4..0xe5).
- DEED@0x66f, LEGEDIT@0x72b0, MAP@0x1518a and MAP@0x1f036 call it.

| array | cells per id | columns written | ids | values | holds |
|---|---|---|---|---|---|
| `deed_names` `GS[0x16ab3]` | 1 |  | 66 | アリツを主人公で開始した / ボルハを解放した / アルヴィドの鎌を手に入れた | The name (DEED@0xaf2). |
| `deed_first_scores` `G[0x5f2473]` | 1 |  | 1..6, 33 | 5×3, 10×30 | Added to `deed_first_score_total` `G[0xb19d]`. |
| `deed_second_scores` `G[0x5f285b]` | 1 |  | 1..11, 33 | 5×3, 10×30 | Added to `deed_second_score_total` `G[0xb19e]`. |
| `deed_required_bits` `G[0x5f2c43]` | 2 |  | none | | Column k names a cell: bit k of `G[0xd8b2 + value]` must be set (SETDEED@0x123..0x15c). Unwritten. |
| `deed_minimum_counts` `G[0x5f3413]` | 1 |  | none | | The least `G[0xffc2]`, a count LEGEDIT raises (LEGEDIT@0x24cc, @0x3288; SETDEED@0xf0..0x105). Unwritten. |
| `deed_required_cells` `G[0x5f37fb]` | 1 |  | none | | `G[0xffc3 + value]` must be nonzero (SETDEED@0x160..0x18a). Unwritten. |
| `deed_required_flags` `G[0x5f3be3]` | 3 | 0 | 2..11, 60 | 7001..7060 | Flags that must be true (SETDEED@0x1a8..0x1e1). |
| `deed_barring_flags` `G[0x5f479b]` | 3 |  | none | | Flags that must be false (SETDEED@0x202..0x23b). Unwritten. |

- **A deed done.** When all its conditions hold, SETDEED sets `deed_done_orders` `G[0x10027 + id]` to the next order
  number and `deed_done_turns` `G[0x1040f + id]` to `map_turn` (SETDEED@0x23f..0x259).
- **The branches.** Id 1 is the branch's start deed (アリツを主人公で開始した). It has no flag, so it is done on the
  first call. Branches 1 to 3 score it in the first column, 4 to 6 in the second. Ids 2 to 11 come in pairs on flags
  7001 to 7060, each deed with one score of 10 (5 for a few).
- **The totals.** DEED draws both totals and a bar of their ratio (DEED@0x871..0x911). DCINIT and SHINIT have
  minimums on them that no record uses, and BLINIT, RFINIT, RUINIT and REINIT read them too (the world part). What the
  two columns stand for was not read.

### TUMES (tutorial pages)

Not a table: TUMES draws the tutorial pages that TUINIT's boxes frame (TUINIT above). TUTORIAL walks the chain while
`tutorial_page_marks` `G[0x605ba1]` is 0 (TUTORIAL@0x3eb..0x42e).

- **The pages.** The base TUMES branches on `tutorial_current` `G[0x605b9f]`, 1 to 45, then on `tutorial_page`
  `G[0x605ba0]`, up to 15 pages. Each page draws its pictures and text, plays voices, and sets bit 0 of
  `tutorial_page_marks`: 178 pages in all (TUMES@0x1d6 is the first).
- **The last page.** A tutorial's last page also sets bit 1, 45 times in all. That bit stops TUTORIAL paging forward
  (TUTORIAL@0x387, @0x43b).
- **The fragments.** The three `$n$TUMES` are empty, so the appends add no tutorial page.
- **Callers and seen flags.** Who calls TUTORIAL and how `tutorial_shown_flags` works are in "TUINIT" above.

### READY (story flags set from the game's state)

Not a table: READY turns the game's state into story flags. SETADVFLAG walks the chain (SETADVFLAG@0x0..0x35). It then
sets `scjump_queue_reset` `G[0x34f195]` to 0x7fffffff, clears `G[0x76cc]` and zeroes 10,000 cells of
`scjump_group_taken` `G[0x34f196]` (SETADVFLAG@0x38..0x42). DEAL calls it after a shop (DEAL@0x148). MAP's turn
sequence calls it through label_2ca03 (MAP@0xcac0, @0x2ca03).

- **The base** writes 133 flags, numbers 7074 to 8337. It reads `player_force`, `current_world` `G[0x107f7]`,
  `map_turn`, and the force's rows `G[0x30bee4 + 100 × force + k]`, `G[0x30be1c]` and `G[0x34065a]`. For example,
  flag 8118 `G[0x336e]` is 1 while `G[0x30bee4 + 100 × force + 2]` is above 0 (READY@0x9f..0xc0).
- **The base's turn counter.** When `G[0x3426]` differs from `map_turn`, READY adds 1 to `G[0x3427]` and `G[0x3442]`
  (READY@0x0..0x1f). The three flags `G[0x3443]`..`G[0x3445]` cycle with `G[0x3442]` (READY@0xeb..0x15a).
- **`$1$READY`** sets flag 8007 in world 0x15, and flag 8043 from `G[0x30bee4 + 100 × force + 0x5b]`
  (`$1$READY@0x0..0x34`).
- **`$3$READY`** writes flags 8134 to 8174 in worlds 0x1a and 0x1b. It also writes cells of other tables:
  `G[0x791150]` = 90 + `player_force` (`$3$READY@0x1c`), `G[0x1fabcc]`..`G[0x1fabce]` = `player_force`
  (`$3$READY@0x16c`..`0x176`), and force 59's rank `G[0x1ff063]` = 2 (`$3$READY@0x43f`).

### SETSSBONUS (skill bonuses in battle)

Not a table: SETSSBONUS applies a skill's bonus to a battle's units.

- **The call.** FIELD goes through battle units 1 to 39 (FIELD@0x2765..0x2824). It takes a unit that is in play (bit
  0 of `G[0x79f368 + unit]` set, bit 2 of `G[0x79f778 + unit]` clear) and has a skill `G[0x79f610 + unit]` and level
  `G[0x79f638 + unit]`. It copies the two into `G[0x50e196]` and `G[0x50e197]` and sets `G[0x79f367]` to the unit.
- **One slot.** FIELD then calls slot `G[0x50e198 + skill]` of the chain, a SKINIT cell. It is 0 for skills 1 to 23,
  and 3 for the skills `$3$SKINIT` adds, 24 to 34. So the skill's own layer handles it.
- **The base** switches on the skill, cases 1 to 22 (SETSSBONUS@0x5..0x74). Case 1, for example, adds SKINIT's
  per-level value `G[0x50e328 + 5 × skill + level − 1]` to column 4 of each unit on the same side,
  `G[0x79eeca + 9 × unit + 4]`. It also marks bits 0 and 1 of `G[0x79eea2 + unit]` (SETSSBONUS@0x79..0xf9).
- **`$3$SETSSBONUS`** has cases 24 to 34.
- **The cells.** It reads the units' sides `G[0x79f3b8 + unit]`. It writes the units' battle cells `G[0x79eeca]`,
  `G[0x79eea2]` and `G[0x79f032]`..`G[0x79f0aa]`, all above the prefix.

### What is saved

- **Not saved: the tables.** Every array of DLINIT, DCINIT, FRINIT, SHINIT and DDINIT lies above the prefix (integers
  from `G[0x5f2473]`, strings from `GS[0x16ab3]`). So do the selectors `dock_ship_kind` and `force_chain_force`, the
  chains, and `tutorial_current`, `tutorial_page` and `tutorial_page_marks`. DLINIT is written at every boot and load.
  The on-demand tables are written each time their screen walks the chain. So a change reaches old saves at once.
- **None of these tables lies below the prefix**, so the order of a load's restore against INIT2 does not matter
  here.
- **Saved: DLINIT's cells.** `duel_states` `G[0x34617e + id]` (a won duel stays done), `duel_list`, `duel_list_count`,
  `duel_list_position`, `duel_in_play` and `duel_context`.
- **Saved: DCINIT's cells.**
  - `force_dock_investments` and `force_dock_deposits`. Investments are keyed by record id, not by ship kind, so a
    mod that renumbers a kind's records changes what an old save's investments mean.
  - What SETSHIP applies: the ship's level `G[0x342fc2]` and stats `G[0x343026]`, `G[0x3407ea]`, `G[0x34084e]`,
    `G[0x343152]`, `G[0x34321a]`; its device levels `G[0x3408b2]`; and the owner's `G[0x1ff3ac]`, `G[0x318554]` and
    `G[0x30bdb8]`.
- **Saved: FRINIT's cells.** `force_recovery_allowances`, the legion sets copied to `legion_sets`, the units' levels,
  and the `force_resources` the spoils go to.
- **Saved: EVINIT's and DPINIT's cells.** These two write only saved cells: `force_ranks`, `force_rank_rule_flags`,
  `force_ai_policies` and `force_policy_rule_flags`.
- **Saved: DDINIT's cells.** `deed_done_orders`, `deed_done_turns` and the two totals.
- **Saved: the rest.** READY's flags and `G[0x3426]`..`G[0x3445]`; `tutorial_shown_flags`, which the shared profile
  also holds; and `shop_in_play`.

## What is not decoded

**Boot, scenes and extras**

- INIT's `G[0x3f1f]` … `G[0x3f27]` (MENU's, `MENU@0x50`, `@0x104d`); the charm cells `G[0x13b0]` … +8 (INITCHARM,
  CHARMEDIT, SETCHARM, DRAWCHARM); `G[0x3f17]`; the readers of `speaker_full_name_option` `G[0xa9c9]` past the name
  plate's, and of
  `system_base_mode` `G[0x2]`. The meaning of `system_effects_off`, `battle_switches` and `effects_off_bits` rests on
  the option items' names (CONFIG1's mapping), not on their readers.
- INIT2's gauge positions `G[0x79ed95]` … `G[0x79edbc]` (read as `[k][10]` by DRAWGAUGE, EXECMAGIC, FIELD) and
  `G[0x79f35d]` … (AFTERMATH).
- Two chains every scene walks, `G[0x7d18c2]` (`SC0000@0x1503`) and `G[0x7d18e2]` (`SC0000@0x175e`), have no writer, so
  their walks run nothing; what they were for is not read. The SO038 list `G[0x7d1862]` (FIELD, MAGICEDIT, texture
  0x2a) and the single cell `G[0x7d1841]` = `$1$SO058` (SETMAPTEX texture 0x94) are not decoded further.
- No script reads column 1 of `ruse_chain_script_ids` (RUSEACT) by a base: its caller is not found.
- `G[0x356a34]` (SCINIT's third array) and `cg_gallery_alt_unlocks` `G[0x368b44]` are not written;
  `cg_gallery_alt_unlocks`'s meaning is only by rhapsody's layout (low).
- The SCJUMP rules' tests are counted, not listed rule by rule; the tested cells are mostly the world's.
- The scenes' titles exist only as `▼Gnnnn` comments (no title array); 885 comments name numbers SCINIT lacks.
- `tutorial_shown_flags`' extent past tutorial 45 is not read (typed int[1000] after TUINIT's capacity).
- Played-flag cell 7103 `G[0x2f78]` (the extra mode, 535 SCJUMP rules require it ≠ 1) is described in
  `scene_played_flags`' usage, not given its own entry, since it lies inside that array; it has no name of its own.
- `init_layout.py` cannot place OPINIT1's stride-200 arrays (keyed 200 × page + item, not a multiple of the
  100 × page + item record): its output lists them off the grid. I modelled them as a second table, `option_control`
  (records 8000).

**People**

- **ADV cells.** The hook chains `G[0x7d18c2]` and `G[0x7d18e2]` are walked by about 185 scripts but written by none: no
  table fills them. The chain-walk details (slot counters `G[0x34f12b]`, `G[0x34f12f]`) are summarised from SC2100 and
  SC0000, not decoded op by op.
- **Voice options.** Op 0x2ff and its argument `G[0xa9ca]` (10000 per setting, likely a volume) are not decoded; nor
  are the text colour options `G[0xa9c4] & 2` and `G[0xa9c5]` (`CONFIG@0x610`..`0x656`), or what the SP scripts that set
  `G[0x4fbb]` are. CONFIG2 and CONFIGCV were read only where they touch CVINIT.
- **CLINIT, not decoded:** `G[0x43e93e]` (1..43 on bosses), the flags `G[0x44104e]` and `G[0x44375e]`, the panel number
  `G[0x44ac8e]`, `G[0x4548ce]`, the seven-column `G[0x48a42e]` and `G[0x49b59e]`, the cost-like `G[0x4ac70e]`, and base
  stat columns 1..3, 5, 6 and 8. `G[0x4aee1e]` has no reader. What `G[0x2f36b4][side][1000][id]` counts, which the
  two requirement ids test, is not tied (an item probably).
- **MNINIT:** `G[0x515f64]`, `G[0x5161bc]`, `G[0x5162e8]`, `G[0x516414]` and column 1 of `G[0x516220]` are not decoded.
- **SBINIT:** `G[0x78f1ea]`, `G[0x78fbae]`, `G[0x78fe6a]`, `G[0x78fece]`, `G[0x78ff32]` and `G[0x78ff96]` are not
  decoded; the stat names come from DOCK's facility bonus labels added in the same order, not from a label on the
  stat itself.
- **CAINIT:** the cells it compares with, `G[0xb19a]` (the player's force), `G[0xb19f]` (the turn), `G[0x9df0]`,
  `G[0xb19b]`, `G[0xb19d]`, `G[0xb19e]` and `G[0x1fefc4]`, are named by their use only. The effect routines after
  `label_1623c` (`label_1a8b5`, `label_1bc3d`, `label_1e7a7`) and the seven resource kinds were not read. Four arrays
  (`G[0x5f5b24]`, `G[0x5fa944]`, `G[0x5fad2c]`, `G[0x6012bc]`) and `G[0x5fb4fc]` are read but written by no layer.
- **Shared-profile flags.** `class_seen_flags` `G[0x349516]`: its writer and size were not read (registered int[10000],
  low). `G[0x346e06]` (scene seen) was used, not registered here.
- **Unchecked cells:** `G[0x42cc14]`..`G[0x42cffb]` (1000 cells, no writer or reader found) and `G[0x42cffc]`.
- **Names held back:** no voice-actor name is quoted, and the lines of CIINIT, VIINIT and CAINIT are not.

**Skills, items, magic and the battle**

- SETSSBONUS: cases 1 to 4 are read for the column of `G[0x79eeca]` [40][9] they add SKINIT's value to: case 1
  column 4 (move speed), case 2 column 1 (attack) and case 3 column 2 (defence) of its own side's units, case 4 column
  2 of the other side's (`SETSSBONUS@0x79`..`0x28e`). What cases 5..22 and `$3$SETSSBONUS`'s 24..34 change is not
  read. Skill 23 has no case in either script.
- The stat columns of `G[0x79eeca]` beyond 1, 2 and 4, and how SETUN fills them, are not read; so the formation
  grid's other columns (stat 8 on 射撃陣形 5) are unnamed.
- Arrays written but read by no script: SKINIT `G[0x50e2c4]` (kind), AFINIT `G[0x601e74]` (attack type percents),
  RSINIT `G[0x7bd076]` (10 on all) and `G[0x7bd6b6]` (2 on all), BTANINIT `G[0x60597c]` and `G[0x60599f]`, RSINIT
  `G[0x7bd8aa]`. In the runs, cells with no write and no reader: DVINIT `G[0x50e51d]`, RSINIT `G[0x7bcee6]` and
  `G[0x7bd012]`, SKINIT's `G[0x50e51c]`.
- Arrays read but never written: RSINIT's required and forbidding flags and scale change; ELINIT's flags, its three
  upper bounds (`G[0x790f9a]`, `G[0x790ffe]`, `G[0x791062]` against `G[0xb19f]`, `G[0xb19d]`, `G[0xb19e]`) and its
  ring bound. What `G[0xb19d]`..`G[0xb19f]` count is not read.
- MAINIT: the meaning of the stage values `G[0x795c4d]`, the flags `G[0x79641d]`, `G[0x796355]`, the size
  `G[0x795be9]` (low confidence) and twelve internal arrays FIELD and COUNTMAGTARGET read; what `G[0x7958c9]` (the
  append) is checked for; what MAGICACT's cases 8 to 20 do to the units they walk.
- Seven scene tests of `item_magics` (items 19, 1103, 1105, 1405, 1501, 1505, 1605; `SC2100@0xf9eb` …) read cells the
  boot leaves 0 and no script was found to write: as shipped they never pass. Worth a native check.
- RSINIT `G[0x7bce82]`'s bits and the world cell `G[0x1fc33b + zone]` that `G[0x7bdbca]` feeds are not read.
- Special fleets: what COMMITPARTY's bits 0 and 1 of `G[0x1fee97]` record, the id space of `G[0x79112b]` (it indexes
  FBINIT's `G[0x784283]`), and SETUN's chooser `G[0x43e93e]` are not read. Who besides FIELD sets
  `G[0x79112a]` is not read.
- ESINIT: the battle kinds 0..3 (軍団戦, 甲板戦, 砲撃戦, 遺跡戦) are read from the names of results 1..4; the
  condition cells `G[0x346169]`..`G[0x346172]` are not named.
- RTINIT: the rule scripts RTN_U001..RTN_U092 and UNRTN's common action (`label_355`) are not read; the bits of
  `G[0x5168c7]` beyond 0, 1, 16 and 17 are not read.
- `race_names` capacity 20 is a guess (INIT2's strings start at `GS[0x17e5a]`).

**Factions, legion sets and the battle field**

- FBINIT `G[0x781aab]` (→ `G[0x313414]`): the AI policy's values 1..6; the routines branch on it, what each does is
  not read.
- FBINIT `G[0x784d73]`: what the flag means (the AI routines skip its forces; the field comes from the second ship).
- FBINIT `G[0x784be3]`: what draw mode 1 selects in `gfx-draw-color` (EXECMAGIC@0xa10).
- FBINIT `G[0x782b13]` [200][10]: never written; SETFORCE@0x16e would hand it to ADDUN.
- FBINIT `G[0x781d03]`: that the seven columns are INIT2's seven resources is an inference.
- FBINIT pictures: what the prefixes FL, FE, FB, CT, CB and CI stand for; only each column's readers are known.
- FBINIT voices: the situations of columns 14..19 (FIELD local 0x6ef); columns 1..8's occasions beyond their
  readers. Column 5 is read (DOCK@0x2c7) but never written.
- FBINIT `G[0x7816c3]`: checked as a character id through CHINIT `G[0x42d3e5]` and CLINIT `G[0x4325ee]`; which table's
  ids exactly (CHINIT or CNINIT) is not settled.
- LBINIT `G[0x78e951]`: the AI roles 1..3 (SORTN passes over 3, RSRTN picks 2).
- LBINIT: the stray id 980 (a class and a rank, no marker): a leftover in the data, harmless as SETLEG never finds it.
- FIINIT `G[0x79d28d]` [3]: the unit kinds are CLINIT's `G[0x44857e]` 1..3; that they are 陸, 海, 空 is likely, not read.
- FIINIT `G[0x79d294]`..`G[0x79d29f]`: the scrolling overlay and the weather are never set; `G[0x79d295]` and
  `G[0x79d296]` are not read, `G[0x79d29d]` (the amount) only by name.
- FMINIT: polyline 1's role (four fields write it); bit 16 of an exit area's sides (unit flag 0x8000, sets bit 20).

**The world**

- **STINIT**: `G[0x42a399]` (a bit number GAMESTART and GAMECLEAR test), `G[0x42a3b7]` (read heavily by MAP, BRIEF,
  FIELD, SHOP), `G[0x42a3d5]`, `G[0x42a3f3]` and `G[0x42a4e3]`: readers listed, meanings not read.
- **WRINIT**: `G[0x605ba2]` (bits), `G[0x605ba3]` (a colour), `G[0x605bb4]` (FM000F/G) and its parameters
  `G[0x605bbc]`..`G[0x605bc0]`, `G[0x605bb5]`.., `G[0x605bc1]`: unnamed.
- **ZOINIT**: `G[0x606f4a]`, `G[0x607332]` and the harvest arrays `G[0x60771a]`, `G[0x6082d2]`, `G[0x608e8a]`,
  `G[0x609a42]` (SETHARVEST was not read; `G[0x60771a]`'s 1001..1601 are not resource ids). The write at
  `SETWORLD@0xf0` into `G[0x763d52 + side]` (a global where the loop before uses a local) is unexplained.
- **MOINIT**: what `G[0x3408b2][fleet][k]` is (the crossing and marker tests compare with it); the crossing levels
  1..3 against DVINIT's 潮流/無風/岩礁 is an inference; `G[0x76490a]`, `G[0x764cf2]` [7] (costs taken from the side's
  `G[0x30bd54]` and `G[0x1ff08c]`) not read further; what `G[0x76396a]` (the fleet's `G[0x340592]`) names: probably an
  SBINIT id (FIELD@0x5cd looks it up in `G[0x79095a]`, an SBINIT array), not confirmed.
- **RFINIT**: which obstacle each kind (2..4) is; the per-field SETREEF offsets are cited by label only.
- **DBINIT**: the never-written draw arguments (`G[0x7d0a94]`, `G[0x7d0af8]`, `G[0x7d0b5c]`).
- **DUINIT**: `G[0x7b48e9]` (BRIEF only, beside `G[0x30e5f4]`); `ruin_floor_unit_levels` as "level" is a guess.
- **RUINIT/BLINIT/RFINIT/REINIT conditions**: `G[0xb19d]`, `G[0xb19e]` (SETDEED's results), `G[0x1fefc4][side]`
  (changed by ADDITEM), `G[0x1ff08c][side][7]`, `G[0x2f36b4]` (BLINIT's k test) are not identified; the arrays that
  test them are never written and left unnamed.
- **REINIT**: `G[0x7c0c46]`, `G[0x7c102e]` (bits tested against the call mode), `reinforcement_battle_end_flags` (low).
- **OBINIT**: most fields (`G[0x79846c]`, `G[0x798854]`, `G[0x798c3c]` [3], `G[0x7997f4]`, `G[0x799bdc]`,
  `G[0x799fc4]`, `G[0x79ab7c]`, `G[0x79b34c]`, `G[0x79b734]`, `G[0x79bb1c]`, `G[0x79bf04]`); FIELD not read in depth.
- **MAP**: when in the turn the SETREIN/SETREEF/SETRUIN/SETMOOR calls run (`MAP@0x1577b`..`0x1651a`); who sets
  `current_zone` `G[0x10807]`; whether `G[0x7927b9]`/`G[0x7923d1]` (above the prefix) are rebuilt after a load.
- **RUSESEEK/RUSEACT**: the ruse cases themselves were not read.

**Duels and the on-demand tables**

- **DLINIT.** `G[0x797b6e]` (1 to 5) and `duel_voices` have no reader that was found. The scene played after the
  battle is column 1 + `G[0x346160]`, which MAP reads only as 0 or 1 (MAP@0x13f97..0x13fc5), so column 3 is not tied
  to an outcome. Nor was the meaning of `G[0x9dee]` read, which stops SETDUEL and SETDEED when nonzero.
- **DCINIT.** `G[0x7aa281]` is cleared but never written or read. The barring flags, the three minimums, the required
  item and the listing barring flags are read but never written.
- **FRINIT.** Reading `force_growth_recovery_allowances` as a recovery allowance rests on CALCRECOVERY alone. What
  "recovery" pays for was not read.
- **EVINIT.** `G[0xb1a1]` is read here as the count of fallen main forces, from MAP@0x13fca..0x140fe. The cell is
  also below the prefix, and no other writer was found. `G[0x30bd54]` is read as 支配力 from DOCK's 支配力上限 cap and
  MAP's survival test; no screen label was found for it.
- **DPINIT.** What each policy value does in the enemy routines was not read; its readers are listed under FBINIT above.
- **SHINIT.** The append-2 keeper picture of shop 3 was not resolved to a file name. Nor were the barring flags 8003
  and 8052 to 8057, or why DEAL leaves `shop_offer_sort_keys` uncleared.
- **DDINIT.** What the two score columns stand for was not read; DEED's bar shows their ratio. `G[0xd8b2]`,
  `G[0xffc2]` and `G[0xffc3]` are read only as the targets of conditions that no deed uses.
- **READY.** Each flag was not tied to its meaning. The cells `G[0x30bee4]` [100][100] and `G[0x34065a]` it reads are
  the forces' and the fleets' cells. `$3$READY`'s `G[0x1fabcc]`..`G[0x1fabce]` were not read further.
- **SETSSBONUS.** Cases 5 to 22 and 24 to 34 were not read: their targets, the other columns of `G[0x79eeca]`
  [40][9] and the bits of `G[0x79eea2]`, are not mapped to stats.
