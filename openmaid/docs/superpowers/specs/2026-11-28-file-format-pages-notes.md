# File formats on the site: notes

**Date:** 2026-11-28
**Status:** notes on a request of the user's (2026-11-26). This is not a design: nothing here is accepted, and nothing
is built. The user wants it "at some point", and asked for these notes so that it can be picked up later. A design
would start from them and settle the questions in §7.
**Checked against:** the working tree of `feature/rhapsody-append2` at `649c66c3`, and the site design in the
`ome-site` repository beside this one. §3 says where each format is written down. It repeats those documents' own
marks and does not check them again. Paths are relative to `age-reimpl/` unless they start with `ome-site/`.
**The request:** "I'd like to add documentation to the site about file formats, so some stuff like alf, append
files, etc can be documented outside of a modding perspective."

## 1. The short answer

The knowledge exists, in working notes that were written for the port. The site cannot show them as they are, for
two reasons:

- They are dated findings with native addresses and confidence marks, written game by game. They are not pages for
  a reader.
- The site reads only the game export and the reference bundle, and the bundle carries no format documentation.

So the work has three parts: pages written for a reader, the bundle carrying them, and a section of the site that
shows them.

## 2. What the site holds today

- **Its inputs are fixed.** "The export and the reference bundle are the only inputs. The site reads no game file
  and runs no engine code" (`ome-site/docs/specs/2026-11-21-site-design.md` §3.2).
- **Its reference section** is the modding guides, as the bundle carries `docs/modding/`, and one page for each
  entry of the registries: opcodes, globals, record tables, patch points and events, game scripts (site design §7).
  The site never edits a guide (§7.1).
- **The bundle's contents** are `docs/modding/**`, `opcodes.json`, each game's globals, layout, events, shape and
  script index, and the games' support levels (`2026-11-21-game-data-export-design.md` §8.1). Everything in it
  builds from the repository alone, with no game file.
- **The modding guides touch the formats only where a modder needs them.** That is the gap the user named.

## 3. What is known, and where

| Format | What it is | Where it is written down |
|---|---|---|
| `SYS4INI.BIN` (`S4IC` and the build's digits) | the catalog: an LZSS stream with the archive names, an 80-byte record for each file, a metadata block and the game's settings; its header holds the sizes of the script memory | `docs/sys4-format-notes.md`, "SYS4INI directory and per-game settings trailer" and "SYS4INI file header: VM bank dimensions", both marked confirmed; the records in `docs/asset-resolution-re.md` |
| `.ALF` | an archive read through its catalog: a file is the bytes at the offset and size its catalog record gives | `docs/asset-resolution-re.md`, "Runtime asset-VFS track" |
| `.AAI` (`S4AC`) and `APPENDnn.ALF` | an append catalog: a selector, and the same directory layout as the catalog; a packed resource id is the selector and a record number | `docs/engine-re.md`, "S4AC append catalogs and packed resource ids" |
| Loose files | a file in the game's folder that is read in place of a catalog record of its name, `$n$` append records among them | `docs/asset-resolution-re.md`; `docs/modding/games/kamidori.md` |
| Script `.BIN` (`SYS4422 ` in Himegari) | a 60-byte header, the code with its strings and inline arrays, and three tables of offsets into it | `docs/sys4-format-notes.md`, "Header", "Section layout", "Strings" and "Inline integer arrays", marked confirmed; its "Instruction stream" is still headed partial, with a later note that it is resolved |
| Opcodes | each instruction's operands and meaning, by build | `vm-map/opcodes.toml`, which the site already shows |
| Saves | the `.DAT` container (`S3SD`, `S4SD`), the shared `SAVE.DAT`, `RT.DAT` (`S3RT`), the numbered `SAVEnn.DAT` and its `.STH` thumbnail | `docs/sys4-format-notes.md`, "Native persistence files", which calls itself the specification for Himegari's; `docs/engine-re.md`, "Kamidori numbered-save graphics extension" and "Save identity and native read checks" |
| `SYS4REG.INI` | the engine's options | `docs/sys4-format-notes.md`, "Native `SYS4REG.INI` engine options", marked confirmed |
| `.AGF` images | AGE's picture format | no notes: only the decoder, `engine/Ome.Engine/Sys4/AgfDecoder.cs`, ported from GARbro (`THIRD_PARTY_NOTICES.md`) |
| Movies | MPEG program streams under `.AGF` names | `docs/asset-resolution-re.md`, "SC0000 movie payload and presentation" |
| Audio | `.OGG` and `.WAV`, with trailing bytes after some WAV files | `docs/asset-resolution-re.md`, "Native SFX resource proof" |
| `.X` meshes | DirectX text meshes of the title's leaf effect | `2026-11-20-title-leaves-design.md` |
| `AGERC.DLL` | a Windows library: the game's menus and dialogs as resources, and functions that scripts call | `2026-11-09-engine-shell-design.md`; `docs/sys4-format-notes.md`, on Verita's catalog |

- **The formats differ by build.** The catalog's magic alone runs `S4IC415`, `S4IC422`, `S4IC424`, `S4IC438`,
  `S4IC443` and `S4IC445` across the games the notes cover, and its settings differ with it
  (`docs/sys4-format-notes.md`; `docs/asset-resolution-re.md` for Himegari's `S4IC422`). The opcode pages already
  show each build's facts side by side (site design §7.2).
- **The notes were written Himegari first.** What they say of a later build is often a difference from Himegari's,
  where the difference was met.
- **Open Maid's own files have homes already:** the modding guides cover packages, the link report and the stamp
  beside a save, and the designs hold the rest. Whether a formats section takes them in is a question for the
  design (§7).

## 4. What it would take

- **Pages written for a reader, kept in this repository.** The site edits no page of OME's, and OME edits a page in
  the same change as the code it describes (site design §7.1).
- **The reference bundle carrying them.** `tools/reference_bundle.py` builds the bundle, its `--check` is a core
  gate, and its contents are the export design's (§8.1), so this is a change to that design first.
- **A section of the site.** The URL map (site design §4) has no place for it. Game ids, `docs` and `api` share the
  first path segment, so a section of its own would reserve one more name there. A place under `/docs/` would not.
- **Each page saying which builds it holds for,** and how sure each part is.
- **Credit.** The opcode decoding and the AGF decoder rest on public research that `THIRD_PARTY_NOTICES.md` names. A
  page should name what it rests on.

## 5. One fact, one home

`AGENTS.md` gives every kind of knowledge one home. `docs/sys4-format-notes.md` is the home of the container and
script byte format today. Reader pages beside it would state the same facts twice, unless one of these holds:

- the pages become the formats' home, and the notes keep the evidence: how each fact was found, and the native
  functions behind it;
- or the pages are generated from a structured source, as the opcode pages are from `vm-map/opcodes.toml`.

The second fits a layout that is a table of fields. It fits prose poorly.

## 6. What may be published

- A format page describes a layout, and holds no game data.
- The user's rule for the site is no scene text (export design §5.5), and no extracted string is committed to
  either repository (§9 there). A hex dump of a real script's strings would break both.
- So a page's examples come from made-up files. The tests already build synthetic catalogs and scripts (export
  design §9).

## 7. Questions a design would settle

1. Who the pages are for: a person writing a tool that reads the files, or a curious reader. It decides the depth.
2. Which formats come first. The user named the archives and the append files.
3. Where the pages live in this repository, and which of §5's two answers holds.
4. How a page shows the builds.
5. Where the section sits on the site.
6. Whether Open Maid's own formats are part of it.
7. Whether the AGF format gets notes of its own first, since only code describes it now.

## 8. If it is picked up

1. Decide §5: it shapes everything after it.
2. Write one page by hand, for the catalog and the archives, and read it as a stranger would.
3. Change the export design's bundle and the site design's map, then build the section.
4. The remaining formats, in the order the design sets.

## 9. Read for these notes

- `ome-site/docs/specs/2026-11-21-site-design.md` §3.2, §4, §7
- `docs/superpowers/specs/2026-11-21-game-data-export-design.md` §5.5, §8.1, §9
- `docs/sys4-format-notes.md`: its section headings, and the opening of the catalog, header and persistence
  sections
- `docs/asset-resolution-re.md`: "Findings", "Native SFX resource proof", "Runtime asset-VFS track", "SC0000 movie
  payload and presentation"
- `docs/engine-re.md`, "S4AC append catalogs and packed resource ids"
- `docs/modding/games/kamidori.md`, on the loose append records
- `THIRD_PARTY_NOTICES.md`
- `AGENTS.md`, the canonical documents map
