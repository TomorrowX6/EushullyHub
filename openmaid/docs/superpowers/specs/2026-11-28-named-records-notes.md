# Named records: notes

**Date:** 2026-11-28
**Status:** notes from a discussion with the user (2026-11-25 and 2026-11-26). This is not a design: nothing here is
accepted, and nothing is built. The proposal in §3 is the user's. The user called it "not a priority now", and asked
for these notes so that it can be picked up later. A design spec would start from them and settle the questions in
§10.
**Checked against:** the working tree of `feature/rhapsody-append2` at `649c66c3`. Each claim names the document it
was read in. The figures in §2 come from one local export, which §2 names. One claim is from memory and says so
(§4). Paths are relative to `age-reimpl/`.
**The question:** two mods that each add a record to one table must each pick an id by hand, and nothing keeps them
apart. Could a mod name its record, and have the port give it a number?

## 1. The short answer

Yes, and the project already does the same thing once, for the selectors of append catalogs (§4).

- A mod names a new record `<mod id>:<name>` in place of a number.
- The port gives each name a free id of its table, once for a profile, and keeps it for as long as the profile
  lasts.
- A data file, a script and a Lua mod refer to the record by its name. The number is filled in for them.
- The game facts stay in the base mod: which tables take new records, and which ids are free.

What is not settled is where the allocation lives: in the base mod's Lua, which is the user's lean, or in the loader
(§5).

## 2. The problem

- **A data file names a record by number.** `[unit.12]` is unit 12, and the id is decimal and inside the table
  (`docs/modding/data-files.md`, "The record tables").
- **New records are outside the contract.** The data patches design says: "A file can fill an unused id's fields.
  Whether the game then lists the record is that table's own business, and no rule here hands out free ids between
  mods" (`2026-11-17-data-patches-design.md` §1.5).
- **Two files that write one id overwrite each other.** Every edit is an assignment, and the later mod in the load
  order wins (`docs/modding/data-files.md`). For an edit of the game's own record that is the intent. For two new
  records it means one mod's record replaces the other's.
- **The user's point (2026-11-25):** the games were made for appends that one company kept track of. Two authors who
  work apart have no such list, which is the same trouble native modding has.

**How much room there is.** Kamidori's registry gives its tables fixed sizes (`vm-map/globals-kamidori.toml`,
`[[table]]`). The records in use were counted in the local export of the clean install: `games/kamidori`, game
version 2.00.0019, revision `0294c8eafacf`, exported 2026-11-23 (`build/games/kamidori/export/`).

| Table | Slots | Records | Ids in use | Ids above the highest | Ids from 1 with no record |
|---|---:|---:|---|---:|---:|
| `unit` | 1,000 | 445 | 1 to 996 | 3 | 554 |
| `item` | 2,000 | 1,318 | 1 to 1,998 | 1 | 681 |
| `skill` | 1,000 | 452 | 1 to 799 | 200 | 547 |

- The ids are sparse. The room is in the gaps, not above the highest id.
- "No record" is the export's reading of that install. It does not show that a gap is safe to use (§7).

## 3. The user's proposal (2026-11-25)

- A data declaration may give a string in place of an integer id: a name the author sets and keeps unique.
- The base mod looks the name up in state it keeps for the whole profile.
  - A name it has seen keeps the id it was given.
  - A new name gets the next free id of its table.
- The user's caveats:
  - The name must stay the same. A changed name is a new record, and nothing can prevent that.
  - A removed mod leaves a gap. Removing a mod that added records is already doubtful, since the game's own
    screens may still hold the id.
  - The base mod should stop with a reason when a table is full, and name the mod that asked last.

## 4. What is already built that it resembles

- **Selectors are allocated this way** (`2026-11-03-mod-loader-design.md` §6.2).
  - The loader keeps `mods/selectors.toml` in the profile's data root, from mod id to selector.
  - A mod keeps its selector on every later link, whatever the load order.
  - Removing the package does not free it, so reinstalling the mod restores its saves. Only `--forget-mod ID`
    frees it.
  - When none is free, the link fails with an error that lists the allocations.
- **A save records the allocation.** `SAVEnn.mods.toml` beside each save holds the stack and the selector
  allocation. A load compares it with the current stack, and "warns and never blocks" (loader spec §8).
- **A script names what the linker numbers.** `run "mod.id:NAME"` and `asset "NAME"` stay symbolic in the compiled
  script, as a `Resource` operand, and the linker writes the packed id after allocation (loader spec §6.2;
  `docs/modding/oms-language.md`, "Calling scripts and naming resources").
- **Lua mod state is per save.** `maid.state` is written beside each numbered save. State for a whole profile is
  future work (`2026-11-10-lua-scripting-design.md` §8.3 and §16, "Profile state and mod settings"). So the store
  the proposal needs for the base mod does not exist yet.
- **Outside the project.** Stardew Valley's Json Assets mod gave mod items numbers in this way, and the game later
  moved to string ids. This is from memory and was not checked.

The engine extension notes' port cells (`2026-11-25-engine-extension-notes.md` §6) make the same move for global
cells. One difference matters: the game stores a record id as a value in its own saved cells, so a record's number
must last as long as the saves do.

## 5. Where the allocation lives

Not decided.

**The user's lean (2026-11-26)** is the base mod: anything about scripts, game knowledge or game records belongs in
the base mod, as the adapter that gives modders a better interface, with no assumption on the C# side. This is the
data patches rule: "What a data patch means belongs to the game's base mod. The engine only delivers it" (data
patches spec §1.2).

**What both versions keep in the base mod:**

- which tables take new records, and which of their ids are free (§7);
- which fields hold another table's id (§8);
- what else a new record needs before the game lists it;
- the refusal when an id it was given already holds a record.

**What differs** is who keeps the table of names and numbers.

| | In the base mod's Lua | In the loader |
|---|---|---|
| Engine change | state for a whole profile, for Lua | a named space of numbers that a kind declares, and a file beside `mods/selectors.toml` |
| When a full table is found | during the boot, when the first file arrives | at the link: in `omp check` and in the launcher's check |
| A number inside a compiled script | not possible: scripts cannot call Lua | the linker fills it in, as it does for assets |
| Which ids are free | seen in the built tables at the boot's event | declared by the base mod, ahead of the game |
| The save stamp, the forget command, the report | the base mod's own copies | the selectors' own |

The reasons behind each row:

- **The link runs no mod code** (Lua spec §5.5: "The link runs no mod code"). A Lua allocator can only fail once the
  game runs.
- **A script needs the number.** A new unit does nothing until a script or another record refers to it, and a
  mod's script is compiled before the number exists. "Calling Lua from bytecode" is future work (Lua spec §16). The
  user had not weighed this point and called it a good one (2026-11-26).
- **Every name has to be known before one is used.** A data file reaches its owner one document at a time, at the
  event (data patches spec §4, "Delivery"). The design turned down an owner that asks for every file of its kind
  (§10 there, "Pull"). A Lua mod that asks for an id before the file arrives would find nothing. The link has read
  every package before the game starts (loader spec §6.1).
- **The base mod sees the real install.** At `<game>.data.layered` every layer has written its tables, so the base
  mod can test whether a slot is empty. The loader can only trust what the base mod declared. This is why both
  versions keep the base mod's refusal.

**Whether the loader version breaks the rule.** The data patches design turned down "the engine applies records
itself", because "records keyed by id, built at boot" would become an engine concept (§10 there). The loader
version would have to stay short of that: the loader would see a kind's named space of numbers and a free range,
from a description the base mod ships, and never a record. The shape check is the precedent: the loader checks a
file against a schema the base mod generates, and knows no game (data patches spec §1.4 and §7).

**When the base mod version is enough.** A mod whose new records are named only in data files and in Lua needs no
number in a script. If the engine extension notes' functions a script can call are built (§4 there), a script could
ask the base mod for the id while it runs, and the version would be complete. What would remain is that a full
table is found during the boot, and the ordering above.

My recommendation is the loader, because adding a character usually means a script that names it. How often a mod's
own scripts need the number is not known.

## 6. The name

- **The form is `<mod id>:<name>`,** as resource names are (loader spec §6.2). The user's proposal leaves the string
  to the author and to convention. With the mod id as its first part, two mods cannot take one name.
- **Only the owning mod makes the record.** Another mod edits it, or refers to it, by its full name, and requires
  the owner. That covers the user's "mod-dependent edits".
- **A changed name is a new record.** The user's caveat stands. A deliberate rename could keep the old name in a
  list on the record, as a renamed table or field keeps its old name (`mods/ome-records/README.md`, "Old names").
- **A name used while authoring uses up a slot** in the author's own profile. A command that forgets a mod's
  names, as `--forget-mod` forgets a selector, would give the slots back, with the same warning about saves.

## 7. Which ids are free

- **Not "the highest id plus one".** The table in §2 shows why: units would have 3 ids and items 1.
- **A declared range for each table,** checked by hand and kept in the game's registry, from which the base mod's
  record map and shape are generated (`tools/base_mod_build.py`). A table without one takes no new record by name.
  That declaration is also the statement the contract lacks today: this table takes new records.
- **A gap is not known to be safe.** A range of ids may mean something to the game's scripts, and a screen may walk
  a table by a count or by a fixed bound. None of this was checked for any table.
- **The install matters.** Kamidori's two installs hold different loose append records
  (`docs/modding/games/kamidori.md`), so the ids in use may differ between them. That was not measured. The base
  mod's refusal at apply time (§5) covers an id that an install already fills.
- **A fixed order.** Giving new names their ids in load order, then by name, lets two players who install the same
  mods in a new profile get the same numbers.
- **Never reused.** An id whose mod is gone stays taken until the user forgets the mod.

A sketch of the declaration, with invented key names and placeholder numbers:

```toml
[[table]]
name = "unit"
records = 1000
additions = [[FIRST, LAST]]       # the ids a mod's new record may take
```

## 8. Where a name is used

**In a data file.** A sketch, not a format:

```toml
[unit."example.knights:paladin"]                        # new: it is given a free id
default_attack_item_id = "example.knights:holy-lance"   # a field that holds an item's id takes a name

[unit."other.mod:squire"]                               # an edit of another mod's record
stats.max_hp = 150
```

- The registry's `[table.refs]` already says which fields hold another table's id (`vm-map/globals-kamidori.toml`;
  export spec §5.3). It was written for the game data export, and would tell the shape which fields take a name.
- The shape is generated from the registry and has a keyword of the project's own, `x-ome-decimal-keys`
  (`mods/<game>-base/shapes/tables.schema.json`), so it can carry what a name needs.
- In the loader version, the loader would put the numbers in before delivery, and `ome-records` would see ids as it
  does today.
- The data patches design already lists two neighbours as future work: records chosen by the game's own names, and
  a file that names a script or an asset of its own package (§11 there).

**In a script.** Compiled bytecode holds opcodes, numbers and cell addresses, and that would not change. The
knowledge of records is in the compiler:

- `unit[761].stats.max_hp` compiles to the cell `G[0x2c1524]`, from the table's layout in the registry (OMS spec
  §5.3 and §7.6).
- The backlog's "Record keys and field values by name" plans a key kind for each table and a value kind for each
  field, for the game's own records. A mod's record would be one more name of that kind.

A name appears in two places. The syntax is invented:

```text
joining_unit_id = unit_id "example.knights:paladin"    // as a value
unit["example.knights:paladin"].stats.max_hp = 150     // as a cell
```

- **As a value** it works as `asset "NAME"` does: the operand holds the name, and the linker writes the id.
  This is probably the common case, since a data file sets the record's fields.
- **As a cell** the compiler knows the array's start, the row's width and the column, and not the id. It would
  leave those three with the name, and the linker would work out the address. This is new: a `Resource` operand
  holds only a name.
- After the link the script is what the author would have got by writing the number. No opcode is added.
- Arithmetic on a name would be computed when the script runs, as `a[760 + 1]` is today (OMS spec §7.6).

**In Lua.** A function of the base mod, from a table and a name to the id.

## 9. What stays hard

- **An id can never be renumbered.** The game keeps ids as plain integers in saved cells, and nothing can find
  them all. So an id is given once and kept.
- **A save moved to another profile** would carry numbers that mean other records there. The stamp can show it.
  A stamp only warns today, and whether this case should block is the user's to decide.
- **Per-table checks remain.** A name solves which number. It does not show that the game lists the record, or
  that its screens, its glossary and its saves cope with it.
- **A removed mod's records.** The user's caveat stands: the id stays taken, and the game may still hold it in
  saved state.
- **Order in the game's lists.** A list the game sorts by id would show a mod's records where their ids fall, and
  not where the author would place them. Not checked.

## 10. Questions a design would settle

1. The base mod or the loader (§5).
2. Which tables take new records, in which games, and how a range is checked before it is declared.
3. How the loader learns a file's names without knowing the format, in the loader version: from the shape, or from
   a list in the manifest.
4. Whether a save whose allocation differs is refused or only reported.
5. The form of a name in OMS, and whether the cell form is worth its new placeholder.
6. The command that forgets a mod's names, and what it says about saves.
7. Whether a mod pack may ship its allocation, so that its players share numbers.

## 11. If it is picked up

1. Show by hand that a new record works at all: one table of one game, an id picked by hand, and the game's
   screens checked. The user expects a Kamidori unit to work (2026-11-25). Nothing else is worth building first.
2. Declare that table's free range, and add the base mod's refusal for a filled slot.
3. Names in data files, with the allocation and its file.
4. Names in Lua, then in scripts.

## 12. Read for these notes

- `docs/modding/data-files.md`; `docs/modding/oms-language.md`; `docs/modding/games/kamidori.md`
- `docs/superpowers/specs/2026-11-17-data-patches-design.md` §1.2, §1.4, §1.5, §4, §7, §10, §11
- `docs/superpowers/specs/2026-11-03-mod-loader-design.md` §6.1, §6.2, §8
- `docs/superpowers/specs/2026-11-10-lua-scripting-design.md` §5.5, §8.3, §16
- `docs/superpowers/specs/2026-10-06-open-maid-script-design.md` §5.3, §7.6
- `docs/superpowers/specs/2026-11-25-engine-extension-notes.md` §4, §6
- `mods/ome-records/README.md`; `mods/kamidori-base/README.md`, `lua/tables.lua`, `lua/generated/tables.lua`,
  `shapes/tables.schema.json`, `manifest.toml`
- `vm-map/globals-kamidori.toml` (`[[table]]`, `[table.refs]`); `docs/kamidori-data-tables.md`, "Table inventory"
- `docs/backlog.md`, "Record keys and field values by name" and "Mod-owned globals"
- `build/games/kamidori/export/0294c8eafacf.sqlite` and its `manifest.json`, read only
