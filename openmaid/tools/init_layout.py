#!/usr/bin/env python3
"""Layouts of a game's `*INIT` data tables, inferred from how the scripts write them.

The tables of 創刻のアテリアル and 戦女神VERITA are flat scripts of constant writes, record after record
(docs/arterial-data-tables.md, docs/verita-data-tables.md). Each field of a record lives in an array of its own: a
cell is `base + stride * id + column`. This tool finds those arrays without a hand-written schema per table:

1. A record starts at each write into the table's *leader* array (LEADERS below, per game: the array every record
   writes first, and its capacity). The record's id is the cell's address less the leader's base.
2. Every other write is tried at each stride, for the record before it and for the record after it (a record may
   write a field before its leader: the appends stamp their number so): its key is the address less stride times
   the id. The record and stride whose key the most records share are the field's, and the key is the field's
   base plus its column.
3. Keys of one bank and stride that lie within one stride of each other are one array. Every cell the boot
   wrote (the executed image, tools/init_image.py) is then placed in the array whose range holds it, so the
   append layers' edits of existing records are counted too.
4. A table's arrays lie back to back, each a whole number of capacities long, so their bases agree modulo the
   capacity. An array whose base does not agree with most of its bank's is marked off the grid (`†`): another
   table's cells lie between, or the array is not indexed by the record's id (one cell a card row, say) and its
   base and ids here are not to be trusted.

A leader may also declare arrays the method cannot find (`arrays`): ones the script writes through local pointers,
whose cells follow no record, or ones with too few records for their stride to win. Each holds the cells in its range.

  py -3.11 -X utf8 tools/init_layout.py --game arterial              # every table: summary lines
  py -3.11 -X utf8 tools/init_layout.py --game arterial CHINIT       # one table's arrays, column by column
  py -3.11 -X utf8 tools/init_layout.py --game arterial --write      # build/games/arterial/data/<T>.layout.json
  py -3.11 -X utf8 tools/init_layout.py --game arterial CHINIT --markdown   # the arrays as a Markdown table
  py -3.11 -X utf8 tools/init_layout.py --game arterial ARINIT --leader GS:0x1265c:13   # try a leader

It reads build/games/<game>/init-image.json and build/games/<game>/disasm/*.asm (tools/extract_phase2.py), and
counts each array's consumers from the corpus's lookup-array instructions. A table with no leader (bulk arrays, or
a shape the method does not fit) is listed with the cells it wrote and nothing more.

A game may also run tables for one area at a time (AREAS below; Arterial's MPINIT, ROINIT and UNINIT). They are not
in the boot image. Each opens by clearing its arrays, which gives their bases and sizes exactly, and then fills them
in one branch per area; they are listed from the listings alone, with the areas, slots and values each array gets:

  py -3.11 -X utf8 tools/init_layout.py --game arterial MPINIT [--markdown]
"""
from __future__ import annotations

import json
import os
import re
import sys
from bisect import bisect_right
from collections import Counter, defaultdict
from dataclasses import dataclass, field
from functools import cache

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import paths

IMAGE = paths.BUILD / "init-image.json"
DISASM = paths.BUILD / "disasm"
DATA = paths.BUILD / "data"

# The strides a field is tried at. A stride the list lacks reads as stride-1 fields that no two records share.
STRIDES = (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 15, 16, 20, 22, 24, 25, 30, 32, 40, 48, 50, 60, 64, 90, 100, 120, 150,
           160, 200, 300)
BANKS = {"global-int": "G", "global-string": "GS"}
WRITE = re.compile(r"^\s+0x[0-9a-f]+:\s+(\S+) \((global-int|global-string) 0x([0-9a-f]+)\)")
LOOKUP = re.compile(r"lookup-array \([^)]*\) \((global-int|global-string) 0x([0-9a-f]+)\)")
LOOKUP_2D = re.compile(r"lookup-array-2d \([^)]*\) \((global-int|global-string) 0x([0-9a-f]+)\) (?:\([^)]*\)|\S+) "
                       r"(0x[0-9a-f]+)")

INSTRUCTION = re.compile(r"^\s+0x[0-9a-f]+:\s+(.*)$")
CLEAR = re.compile(r"copy-to-global \(global-int 0x([0-9a-f]+)\) (0x[0-9a-f]+|\(local-int 0x0\))$")
TIMES = re.compile(r"mul \(local-int 0x0\) 0x([0-9a-f]+) 0x([0-9a-f]+)$")
CONSTANT = re.compile(r"(mov|set-string) \((global-int|global-string) 0x([0-9a-f]+)\) (.+)$")


@dataclass(frozen=True)
class AreaRule:
    """The tables a game runs for one area at a time: each array holds `slots` slots, cleared at the script's start
    and filled in the branch whose test compares the area global `selector` with the area's id."""
    tables: tuple[str, ...]
    selector: int
    slots: int

    @property
    def test(self) -> re.Pattern:
        return re.compile(rf"eq \(local-int 0x0\) \(global-int {self.selector:#x}\) 0x([0-9a-f]+)$")


AREAS: dict[str, AreaRule] = {
    # Arterial's area in play is global 0x9883 (current_area_id); its area arrays hold 200 slots.
    "arterial": AreaRule(("MPINIT", "ROINIT", "UNINIT"), 0x9883, 0xc8),
}


@dataclass(frozen=True)
class Leader:
    """The array each record of a table writes first: its bank and base, and how many ids the table's arrays
    hold (0 to capacity - 1). `group` says the id is a row and a slot of that many per row (a card is slot 1 to
    29 of a unit)."""
    bank: str
    base: int
    capacity: int
    group: int | None = None
    stride: int = 1   # the leader's own stride, where a record's first write is one of several cells per id
    also: tuple[int, ...] = ()   # other arrays that start a record, where records of several kinds share the ids
    # Arrays the inference cannot find, as (bank, base, stride): written through local pointers, which leaves their
    # cells outside every record, or with too few records for their stride to win. Each holds every cell in its range.
    arrays: tuple[tuple[str, int, int], ...] = ()

    @property
    def bases(self) -> tuple[int, ...]:
        return (self.base, *self.also)


# Per game, one entry per boot table, in INIT2's order. A table without one is reported by its cells only.
ARTERIAL: dict[str, Leader] = {
    "SCINIT": Leader("G", 0x214b71, 10000),   # scene ids start at 0 (SC0000); the scripts index this base
    "CHINIT": Leader("G", 0x297db9, 1000),
    "CFINIT": Leader("G", 0x266c91, 100000, group=100),
    "CCINIT": Leader("G", 0x29fa46, 100, stride=4),
    "CDINIT": Leader("GS", 0x7d7c, 6000, group=30),
    "TAINIT": Leader("GS", 0xdb3c, 1000),
    "COINIT": Leader("GS", 0xe30c, 100),
    "SKINIT": Leader("GS", 0xef28, 1000),
    "ITINIT": Leader("GS", 0xfec8, 2000),
    "ILINIT": Leader("GS", 0x11e08, 32),
    "AMINIT": Leader("G", 0x32fbc5, 300),
    "DEINIT": Leader("GS", 0x1201c, 1000),
    "REINIT": Leader("G", 0x3718e6, 100, stride=5),
    "ALINIT": Leader("G", 0x372ba6, 2000, also=(0x373376,)),   # a recipe makes an item, or a card (its row)
    "SHINIT": Leader("G", 0x3873c6, 1000, also=(0x3877ae,)),   # an entry sells an item, or a card (its row)
    "ARINIT": Leader("GS", 0x1268e, 1000),   # the opponents; the ten arenas' own arrays come out off the grid
    "FAINIT": Leader("GS", 0x29e4, 1000),
    "CVINIT": Leader("G", 0x2979d1, 1000),
    "CIINIT": Leader("GS", 0x6864, 200),
    "VIINIT": Leader("GS", 0x647c, 1000),
    "TIINIT": Leader("GS", 0x75ac, 1000),
    "CGINIT": Leader("G", 0x2283f1, 3000, stride=2),
    "SPINIT": Leader("G", 0x25fec6, 1000),
    "MUINIT": Leader("G", 0x260667, 50),
}

VERITA: dict[str, Leader] = {
    "OBINIT2": Leader("G", 0x5f371b, 1000),
    "MUINIT": Leader("G", 0x275334, 50),
    "CBINIT": Leader("G", 0x36fa06, 100, stride=7),
    "EBINIT": Leader("GS", 0x12a4, 1000),
    "CNINIT": Leader("GS", 0x1b6, 1000),
    "CHINIT": Leader("G", 0xc1a671, 100),
    "ITINIT": Leader("GS", 0x2f78, 10000),
    "ILINIT": Leader("G", 0x9f3103, 60),
    "SSINIT": Leader("G", 0x9f3d71, 600),
    "RTINIT": Leader("G", 0xa26f6c, 50000, group=50),
    "TIINIT": Leader("GS", 0xdedc, 2000),
    "AMINIT2": Leader("G", 0x42a588, 100),
    "ALINIT": Leader("G", 0x42ab61, 1000),
    "ARINIT": Leader("GS", 0x22c6, 100),
    "MPINIT": Leader("G", 0x5d901f, 50),
    "LAINIT": Leader("G", 0x5f2073, 100, also=(0x5f200f, 0x5f20d7, 0x5f213b, 0x5f219f, 0x5f232f)),
    "OBINIT": Leader("G", 0x5f2b63, 1000),
    "SOINIT": Leader("GS", 0x10cb0, 50),
    "TPINIT": Leader("GS", 0x10ce2, 30),
    "CAINIT": Leader("GS", 0x10d00, 200),
    "RUINIT": Leader("GS", 0x10dc8, 100),
    "SRINIT": Leader("G", 0xc4bbdb, 20000, group=20),   # war routines: 20 steps a routine
    "GRINIT": Leader("GS", 0x10e90, 10),
    "CGINIT": Leader("G", 0x269b32, 2000, stride=2),
    "SPINIT": Leader("G", 0x27513d, 150, group=15),
    "CIINIT": Leader("G", 0xc48eff, 200),
    "CVINIT": Leader("G", 0x269744, 1000),
    "VIINIT": Leader("GS", 0x108c8, 1000),
    "FAINIT": Leader("GS", 0xf860, 2000),
    "BTANINIT2": Leader("G", 0xc25a1a, 10000, stride=6),
    "SCINIT": Leader("G", 0x4256a0, 10000),
}

# 戦女神ZERO's boot tables (docs/bg0-data-tables.md). Each base is the one the scripts index (lookup-array operands),
# and each capacity the distance between a record's arrays.
BG0: dict[str, Leader] = {
    "CBINIT": Leader("G", 0x95376, 10),
    "EBINIT": Leader("GS", 0x616, 1000),
    "CNINIT": Leader("GS", 0xe0, 1000),
    "ITINIT": Leader("GS", 0x2e70, 10000),
    "ILINIT": Leader("GS", 0x7c90, 40, stride=5),   # a condition's five level names (CALCILL loops over 40)
    "SSINIT": Leader("GS", 0x7ee8, 100),
    "RTINIT": Leader("G", 0x35a787, 20000, group=20),
    "MPINIT": Leader("G", 0xc214d, 50),
    "ARINIT": Leader("GS", 0x1a20, 40),   # a round is 10 x rank + round, from 0
    "TRINIT": Leader("G", 0x10cc93, 10000, stride=5, also=(0x118fe3,)),   # money-only treasures write no item
    "LAINIT": Leader("G", 0xd9cf2, 100, also=(0xd9c8e, 0xd9d56, 0xd9dba, 0xd9e1e, 0xd9e82, 0xd9fae)),
    "OBINIT": Leader("G", 0xda7e2, 1000, also=(0xda012, 0xda3fa)),
    "CPINIT": Leader("G", 0xc5447, 10, stride=30),   # the field character's sheets, a row of 30 for each lead_unit_id (セリカ's form), by land
    "CGINIT": Leader("G", 0x9186b, 2000, stride=2),
    "SPINIT": Leader("G", 0x94f1b, 75, group=15),   # five pages of 15 (HMODE@0x88e)
    "CIINIT": Leader("G", 0x3acd41, 100),
    "VIINIT": Leader("GS", 0x81db, 200),
    "CVINIT": Leader("G", 0x91847, 30),   # 30 apart: ADDEXP reads G[0x91865] as its input
    "SCINIT": Leader("G", 0xbc8f6, 10000),
    "BTANINIT2": Leader("G", 0x38a9fa, 10000, stride=6),
    "OBINIT2": Leader("G", 0xdafb2, 1000),
}

# 魔導巧殻's boot tables (docs/koukaku-data-tables.md), in INIT2's order. Each leader is the array a record writes
# first. RFINIT, ANINIT2, NAINIT and the empty tables need none; MPINIT, DUINIT and SHINIT are not in the boot image.
KOUKAKU: dict[str, Leader] = {
    "SCINIT": Leader("G", 0x214263, 10000),   # scene ids start at 0 (SC0000)
    "CHINIT": Leader("G", 0x22ab40, 1000),   # the base character, each record's first write
    "CLINIT": Leader("GS", 0x3666, 1000),   # the title's name
    "TRINIT": Leader("GS", 0x4dd6, 1000),   # troop types, ids 46..729
    "ITINIT": Leader("GS", 0x5d76, 2000),   # the name; the arguments G[0x2597db..dc] lie just ahead
    "FOINIT": Leader("GS", 0x9e4e, 100),   # formations, ids 0..53 (無陣 is 0)
    "SKINIT": Leader("GS", 0x8c56, 400),   # the active skills; the passive ones are a second id space (GS[0x9296], 1000)
    "ARINIT": Leader("GS", 0x809e, 1000),
    "COINIT": Leader("G", 0x267a6e, 100, stride=2),   # costumes: no string; each record's first write is a pair
    "PTINIT": Leader("GS", 0x74e6, 1000),   # costumes 1..62 and parts 101..525
    "RTINIT": Leader("G", 0x2beb7b, 100000, group=100),   # routine × 100 + step: block A of four
    "CNINIT": Leader("GS", 0xa1ff, 30),   # nations, ids 0..16
    "RGINIT": Leader("GS", 0xa21d, 200),   # regions, ids 1..100
    "ROINIT": Leader("G", 0x8e2019, 200),   # routes: the kind
    "CRINIT": Leader("G", 0x8e32d9, 1000),   # production sets, 200 × kind + set
    "USINIT": Leader("G", 0x8eb3c2, 2000),   # starting units: the nation
    "LAINIT": Leader("GS", 0xa795, 100),
    "OBINIT": Leader("GS", 0xa7f9, 1000, arrays=(   # map objects
        ("G", 0x8f4bea, 500), ("G", 0x987f62, 110),   # written through local pointers
        ("G", 0x9c9e12, 50))),   # eight records: stride 48 fits their cells as well as 50
    "DPINIT": Leader("GS", 0xf82b, 100),   # object kinds; the nation matrices stay outside
    "RUINIT": Leader("GS", 0xb3b1, 100),
    "QUINIT": Leader("GS", 0xb98d, 1000),
    "HAINIT": Leader("GS", 0xe09d, 30),
    "BRINIT": Leader("G", 0xa24cf0, 1000),   # the facility type, written by every record
    "ALINIT": Leader("G", 0xa2f101, 2000),   # the product's type, written by every recipe
    "CVINIT": Leader("G", 0x22a757, 1000),   # the name colour
    "CGINIT": Leader("G", 0x2253d3, 3000, stride=2),   # a CG writes its picture first
    "SPINIT": Leader("G", 0x22a5ef, 240, group=12),   # 20 pages of 12 (HMODE@0x522)
    "MUINIT": Leader("G", 0x22a6f3, 50),
    "TUINIT": Leader("G", 0xa46e08, 1000),
    "TIINIT": Leader("GS", 0xfcdb, 1000),   # a tip writes its title first
    "CIINIT": Leader("G", 0xa4d780, 1000),   # the sort key
    "VIINIT": Leader("G", 0xa5ecd8, 1000),   # the sort key
    "ANINIT": Leader("G", 0xa43756, 1000),   # the file
    "SAINIT": Leader("G", 0x2b26f9, 20),   # the area's picture
}

# 天秤のLa DEA。's boot tables (docs/ladea-data-tables.md), in INIT2's order. Each leader is the array a record writes
# first. COINIT (one record at a time, chosen by a selector), AFINIT (lists by kind), FMINIT (boards of rows) and EEINIT
# (five inline rows) need none; the on-demand tables are not in the boot image.
LADEA: dict[str, Leader] = {
    "SCINIT": Leader("G", 0xe7d7f, 10000),   # scene ids start at 0 (SC0000)
    "CHINIT": Leader("G", 0x15765f, 1000, arrays=(   # characters: the base character, each record's first write
        ("G", 0x15d80a, 500), ("G", 0x1dee5a, 18), ("G", 0x1e34aa, 14))),   # skill ranks, stats, growth: too sparse to win
    "SSINIT": Leader("G", 0x2fcc97, 500, arrays=(("G", 0x301cab, 300),)),   # special skills: the kind; the conditions
    #   matrix (300 cells a family) is declared, else its cells fall outside
    "FAINIT": Leader("GS", 0x1fee4, 1000),   # unlocks (解放), ids 1..992: the name first
    "ILINIT": Leader("G", 0x3286a5, 60, arrays=tuple(("G", 0x326a85 + 300 * n, 5) for n in range(24))),   # conditions:
    #   the polarity first; the 24 level arrays are declared, since stride 5 on a grid of 60 is otherwise misread. The
    #   level names come out at GS[0x110cb], one record low: their true base is GS[0x110d0] (ILINIT@0xa)
    "ITINIT": Leader("GS", 0x111fc, 20000),   # the name; one id space: items, equipment, stones, spells, skills, actions
    "DPINIT": Leader("G", 0x6f4277, 20000, stride=2),   # the stones 1001..1640, keyed by item id: the two pictures lead
    "IMINIT": Leader("G", 0xa76977, 20000, stride=11),   # improvement, keyed by item id: the points per level lead
    "RTINIT": Leader("G", 0x1effcd, 100000, group=100),   # routine × 100 + step
    "BLINIT": Leader("GS", 0x229dc, 300, arrays=(   # buildings: the name first
        ("G", 0xbf39ae, 18),)),   # the pictures, 18 a building (3 variants × 6)
    "QUINIT": Leader("G", 0xbf6c76, 1000, arrays=(   # quests: the sort key first
        ("G", 0xbfb2c6, 3),)),   # the failure's forbidding flags: one record is too few for its stride to win
    "ALINIT": Leader("G", 0xc05099, 1000),   # alchemy recipes 1..224: the product
    "NUINIT": Leader("GS", 0x26988, 10, arrays=(   # the inn's rites, ids 1..5: the name first
        ("GS", 0x26992, 6),)),   # five lines a rite, columns 1..5
    "MPINIT": Leader("GS", 0x26a96, 1000, arrays=(   # map blocks, 10 × floor + n: the name first; the floors'
        ("GS", 0x26a32, 1), ("G", 0xc9ee85, 1), ("G", 0xc9eee9, 1), ("G", 0xc9ef4d, 1), ("G", 0xc9efb1, 1))),   # arrays (100)
    "OBINIT": Leader("G", 0xc2e5bd, 1000),   # object kinds: the picture first
    "OBINIT2": Leader("G", 0xc2f945, 1000),   # the same kinds: the depth offset first
    "LAINIT": Leader("G", 0xc2b421, 100),   # lands: the walking sheet first
    "PZINIT": Leader("G", 0xc92045, 100, arrays=(   # block puzzles: the reset rule first
        ("G", 0xc92171, 484),)),   # the 22 × 22 grid, written with copy-inline-int-array
    "ATINIT": Leader("G", 0xc9f141, 100, stride=2),   # the floors' atlases: the two scales first
    "ELINIT": Leader("G", 0xd0a1e3, 100),   # special encounters
    "CGINIT": Leader("G", 0xf42f1, 4000, group=200),   # 200 × page + 10 × thumbnail + k (CGMODE@0x9e8)
    "SPINIT": Leader("G", 0xf6245, 240, group=12),   # 20 pages of 12 (HMODE@0x97a)
    "MUINIT": Leader("G", 0xf6349, 50),   # music
    "CVINIT": Leader("G", 0x157276, 1000, arrays=(   # voice settings: the name colour
        ("G", 0x157a47, 1),)),   # each character's setting, keyed by character id
    "FTINIT": Leader("G", 0xf63ae, 1000),   # fates (運命): the sort key
    "CIINIT": Leader("G", 0xfade6, 1000, arrays=(   # the 人物 book's profiles: the sort key
        ("G", 0xfc93e, 18),)),   # the lines' later conditions: too few records for stride 18 to win
    "CFINIT": Leader("GS", 0x5f14, 1000, stride=10, arrays=(   # character forms, 10 a character: the name
        ("G", 0x100f8e, 30), ("G", 0x10abce, 250))),   # 3 conditions and 25 pictures a form: too sparse to win
    "VIINIT": Leader("G", 0x14a36e, 1000, arrays=(   # the 用語 glossary: the sort key
        ("G", 0x14a756, 39), ("GS", 0x8df4, 13))),   # 13 lines and their conditions: too sparse to win
    "TUINIT": Leader("G", 0x154396, 1000),   # tutorials: the TUMES slot first
    "BTANINIT2": Leader("G", 0xef8696, 20000, stride=6),   # battle animations, six effect slots an id
}

RHAPSODY: dict[str, Leader] = {
    "SCINIT": Leader("G", 0xb9066, 10000),   # scene ids start at 0 (SC0000); 597 scenes, 0 to 6053, 43 from $1$
    "CNINIT": Leader("G", 0x18a854, 4000, arrays=(   # characters: the base character, ids 1..3352
        ("G", 0x1c80b5, 1),)),   # a picture on 49 ids, else left outside every array
    "SKINIT": Leader("GS", 0x18da9, 4000, arrays=(   # skills, one id space 11..3902: the name first
        ("G", 0x1f881c, 1), ("G", 0x21ba9c, 1))),   # the form's silence (one record) and the shields' open sides
    #   (15): too few records to win, else their cells fall outside
    "CCINIT": Leader("G", 0x23607c, 3000, group=30),   # a character's boards, 30 × character + board: the character
    "BOINIT": Leader("G", 0x239b49, 30, arrays=(   # boards 1..12: the picture first
        ("G", 0x239b67, 3), ("G", 0x239bc1, 3))),   # the locks' quests and the cap gains; id 0's three caps come
    #   before board 1's picture (BOINIT@0x0), and the scripts index G[0x239bc1] (SETUN@0x208, @0x50f)
    "RTINIT": Leader("G", 0x239c1e, 50000, group=50),   # routine × 50 + step: the rule kind leads
    "ZOINIT": Leader("G", 0x2f028b, 1000),   # world places: the kind first (1 zone, 2 hex); ids 1..728
    "SIINIT": Leader("G", 0x2f7ba5, 30),   # town sites: the kind first
    "QUINIT": Leader("G", 0x2f393c, 1000),   # quests: the sort key first; G[0x2f3554] (= 1) is written last
    "LAINIT": Leader("GS", 0x1c99b, 100, arrays=(("G", 0x35c024, 1),)),   # lands: the name first; only land 91
    #   writes its outside cell
    "OBINIT": Leader("GS", 0x1c9ff, 1000),   # object kinds: the name first
    "STINIT": Leader("GS", 0x1d9d1, 1000),   # stages: the name first; ids 11..425
    "CGINIT": Leader("G", 0xca1d6, 3000, stride=3),   # an entry writes its CG, thumbnail and save picture first
    #   (CGVIEWER@0x104f)
    "SPINIT": Leader("G", 0xdcabb, 240, group=6),   # 40 pages of 6 (HMODE@0x907, SETMEMOIR@0x1a4)
    "MUINIT": Leader("G", 0xdcdb6, 100),   # 37 tracks; SETMEMOIR loops ids 1 to 99 (SETMEMOIR@0x245)
    "CVINIT": Leader("G", 0x1898b3, 4000, arrays=(   # voice settings 0..43: the name colour
        ("G", 0x18b7f4, 1),)),   # each character's setting, keyed by character id
    "BIINIT": Leader("G", 0xdd0ed, 100),   # 34 battle topics; the sort key leads (INFOBA@0x9e0 sorts 100)
    "VIINIT": Leader("G", 0xdd1b5, 1000),   # the glossary: the sort key
    "CIINIT": Leader("G", 0xe4acd, 1000),   # the 人物 book's profiles, keyed by character id: the sort key
    "CFINIT": Leader("GS", 0x7c39, 1000, stride=20, arrays=(   # character forms, 20 a character: the name
        ("G", 0xecbb5, 60), ("G", 0x105255, 500))),   # the form conditions (sparse) and the gallery, 25 a form
    "FTINIT": Leader("G", 0x184196, 1000),   # fates: the sort key, one cell past CFINIT's grid
    "TUINIT": Leader("G", 0x188c33, 100),   # 27 tutorials: the kind leads; the parts' arrays are stride 3, 300 apart
    "EUINIT": Leader("G", 0xdd011, 10, arrays=(   # three guides of the extras room (ROOM@0x14 loops 0 to 9)
        ("G", 0xdd025, 10), ("G", 0xdd089, 10), ("GS", 0x2c89, 30))),   # pages of 10 and lines of 30: stride 8
    #   wins otherwise
    "EXINIT": Leader("G", 0xdcee5, 100, arrays=(   # one extra, id 1: the record writes its unread cell first
        ("G", 0xdcf49, 1), ("G", 0xdcfad, 1))),   # the script and thumbnail: one record is too few to place them
    "BTANINIT2": Leader("G", 0x2ef023, 2000, stride=2),   # battle animations, nine effect slots an id: the
    #   attacker's two frame times lead
}

SANKAI: dict[str, Leader] = {
    "SCINIT": Leader("G", 0x351c14, 10000),   # scene ids start at 0 (SC0000); 602 scenes, 0 to 5734, 16 from $1$, 16
    #   from $3$; the third array (G[0x356a34]) is neither written nor read
    "CHINIT": Leader("GS", 0x12b07, 1000),   # characters 1..921: the name; 36 nameless ids start at the sort key
    "CNINIT": Leader("GS", 0x1000f, 1000),   # the speakers' names and voices, keyed by character id: the full name
    "CLINIT": Leader("GS", 0x12eef, 10000, arrays=(   # classes, 10 x character + k: the name
        ("G", 0x4dfb5e, 19),)),   # the class voices, columns 3..18 written; else two pieces off the grid
    # AFINIT: no leader. Three short lists (attack types 1..3, races 1..15) and FOINIT's two grids G[0x795807] and
    #   G[0x79586b], written cell by cell (AFINIT@0x0..0xbe); its cells are reported alone
    "SKINIT": Leader("GS", 0x155ff, 100),   # unit skills: the name first; 23 base, 24..34 from $3$
    "MNINIT": Leader("GS", 0x16a4f, 100),   # personalities 1..99: the name
    "ITINIT": Leader("GS", 0x15aaf, 2000, arrays=(   # items, ids 1..1707: the name first
        ("G", 0x514fc3, 1),)),   # the magic taught: 14 records, too few to win its place
    "RTINIT": Leader("G", 0x5168c8, 100000, group=100),   # routine × 100 + step: the step's order leads
    "CAINIT": Leader("GS", 0x16e9b, 1000, arrays=(   # world map events 1..806: the title, written before the order
        ("G", 0x5fa174, 1), ("G", 0x5fa55c, 1))),   # the first turn (ids 701, 702) and a one-record flag, off the grid
    "STINIT": Leader("G", 0x42a37b, 30),   # scenarios: the starting world first; 15 records, ids 1..29 (base 1..10,
    #   $1$ 21, $3$ 26..29)
    "FBINIT": Leader("GS", 0x1863b, 200, arrays=(   # factions: the name first; 100 records, ids 0..103
        ("G", 0x7859f3, 21),)),   # the voices: 21 cells a faction (lookup-array-2d … 0x15 at MAP@0xbc7,
    #   FIELD@0x22b3); the inference takes stride 20 and adds a stray array at G[0x785a1a]. G[0x782b13] (10 an id,
    #   between the legion sets and the items) is never written, so it is not reported
    "LBINIT": Leader("G", 0x787bf1, 2000, stride=6),   # legion sets: a set writes its six class and rank pairs
    #   before G[0x787421] (id × 10, which SETLEG tests), so the first slot's class leads; 582 records with the
    #   stray id 980 (LBINIT@0x61e9, a class and a rank and no G[0x787421]); G[0x78e181] [2000] is never written
    "SBINIT": Leader("GS", 0x18703, 100),   # ship types 1..96: the name
    "ELINIT": Leader("G", 0x7909be, 100),   # encounters: the special fleet first; 51 from $3$
    "DVINIT": Leader("GS", 0x15857, 100),   # ship devices 1..18: the name first
    "DUINIT": Leader("GS", 0x18d1c, 10000, group=100),   # ruin floors, id = 100 x dungeon row + floor: the name
    #   first; 274 records, rows 1..99
    "RUINIT": Leader("GS", 0x1b42c, 1000),   # ruins: the name first; 126 records, ids 1..141 (base 83, $1$ 42, $2$ 1)
    "RSINIT": Leader("GS", 0x1bbfc, 100, arrays=(   # ruses: the name first; 23 ids 1..47
        ("G", 0x7bd71a, 1), ("G", 0x7bd9d6, 1))),   # the draw mode (2 records) and the x offset (1)
    "REINIT": Leader("G", 0x7bed06, 1000, also=(0x7bf4d6, 0x7c0c46)),   # reinforcements: the side first, else a
    #   legion's set, else G[0x7c0c46] (55, 112 and 6 of the base's records); 206 records, ids 1..251
    "BLINIT": Leader("G", 0x7c855e, 1000),   # blockades: the world first; 4 records (base 1..3, $3$ 4)
    "RFINIT": Leader("G", 0x7cbc0f, 1000),   # sea obstacles: the kind first; 18 records (base 1..6, $3$ 7..18); id
    #   6's start flag G[0x7cd779] is the one cell outside
    "DBINIT": Leader("G", 0x7d0a30, 100),   # obstacle markers: the frame count first; arrays 100 apart
    #   (MAP@0x1752b..0x175b6); 4 records
    "EBINIT": Leader("G", 0x79112b, 100),   # special fleets: the unit first; 36 from $1$, 37..43 from $3$
    "FOINIT": Leader("GS", 0x18767, 10, arrays=(   # formations 1..6: the name first
        ("G", 0x7957cb, 6),)),   # the idle motions, read otherwise as G[0x7957d1] stride 5; formation 0 has no
    #   name, so each fragment's 77 writes of it come before a layer's first record (231 in all)
    "OBINIT": Leader("GS", 0x188cf, 1000),   # field objects: the name first; 103 records, ids 1..141, base only; 3
    #   cells outside: id 42 of three arrays at G[0x79c2ec], G[0x79c6d4], G[0x79cabc] (OBINIT@0x7b7..0x7c1)
    "MAINIT": Leader("GS", 0x18771, 100, arrays=(   # magics: the name first; each fragment writes G[0x7958c9]
        ("G", 0x796355, 1), ("G", 0x796a5d, 1), ("G", 0x796ac1, 1), ("G", 0x796d19, 1),   # (its append) before
        ("G", 0x797165, 2), ("G", 0x79722d, 2), ("G", 0x7972f5, 2), ("G", 0x79754d, 2))),   # the name: 3 writes
    #   before a layer's first record. The arrays declared have 1 to 18 records: G[0x79722d] reads as G[0x79721e]
    #   stride 7 otherwise, the rest fall outside every array
    "ESINIT": Leader("GS", 0x18839, 50),   # battle results: the name first; CALCEST sorts 50 ids (CALCEST@0x22)
    "DLINIT": Leader("GS", 0x1886b, 100),   # duels 1..6, base only: the name first; the inference finds all eleven
    #   integer arrays with it (G[0x79784e]..G[0x798081], 100 cells per column, the factions, legion sets and
    #   formations two a duel, the scenes four, the flags three)
    "CVINIT": Leader("G", 0x42acd1, 1000, arrays=(   # voice settings 0..24: the name colour
        ("G", 0x42b4a4, 1),)),   # each character's setting, keyed by character id
    "OPINIT1": Leader("G", 0x375c0a, 4000, group=100),   # options items, 100 x page + item: the tab first; the five
    #   control arrays from G[0x377b4a] are keyed 200 x page + item (CONFIG1@0x12d5), which no stride expresses, so
    #   the tool lists them off the grid
    "OPINIT2": Leader("G", 0x38178a, 40),   # the option pages' order, pages 1 to 13 (CONFIG1@0x115e)
    "CGINIT": Leader("G", 0x362d84, 3000, stride=3),   # an entry writes its CG, thumbnail and save picture first
    #   (CGVIEWER, SAVE@0xfee); 1120 entries, 12 from $1$
    "SPINIT": Leader("G", 0x375669, 360, group=9),   # 40 pages of 9 (HMODE@0x870, SETMEMOIR@0x17a)
    "MUINIT": Leader("G", 0x375acc, 100),   # 31 tracks; SETMEMOIR loops ids 1 to 99 (SETMEMOIR@0x245)
    "VIINIT": Leader("G", 0x3817b2, 1000, arrays=(   # the glossary: the sort key
        ("G", 0x381b9a, 36),)),   # six conditions for each of six lines; else read at stride 24
    "CIINIT": Leader("G", 0x38ac23, 1000, arrays=(   # the 人物 book's profiles, keyed by character id: the sort key
        ("G", 0x38cb63, 21),)),   # three conditions for each of seven lines (sparse)
    "CFINIT": Leader("GS", 0x9697, 1000, stride=20, arrays=(   # character forms, 20 a character: the name
        ("G", 0x3a07cc, 20), ("G", 0x3aa40c, 500))),   # the picture's y offset (3 ids) and the gallery, 25 a form
    "TUINIT": Leader("G", 0x429b1c, 1000),   # 45 tutorials: the text box's x first (TUTORIAL@0x41)
    "TIINIT": Leader("G", 0x42934c, 1000),   # 64 tips: the sort key first (INFOTU@0x910 sorts 1000)
    "BTANINIT2": Leader("G", 0x601edd, 1000, stride=7),   # battle animations, seven effect slots an id: the effects
    #   lead
}

AMAYUI: dict[str, Leader] = {
    "SCINIT": Leader("G", 0xf8fa9, 10000),   # scene ids start at 0 (SC0000); 884 scenes, 0 to 6876, from all five
    #   layers; the third array (G[0xfddc9]) is neither written nor read
    "CTINIT": Leader("G", 0x703e10, 30),   # castle regions 1..27 (26: base 1..16, 18, 24..26; $1$ 23; $3$ 19..22;
    #   $5$ 27): the picture leads, as a record writes its item or its facility first; the four writes before a
    #   layer's first record are those. The four 34 x 34 board grids (G[0x702b4b], G[0x702fcf], G[0x703453],
    #   G[0x7038d7], 1156 cells each, copied a row at a time) read as pieces off the region grid and 2238 cells
    #   outside every array
    "PLINIT": Leader("GS", 0x1f5ba, 300, arrays=(   # facilities 1..143 (113: base 83, $1$ 11, $2$ 126, $3$ 11,
        ("G", 0x70440d, 1),)),   # $5$ 7): the name first; the kind's argument has 2 records, too few to win its place
    "AMINIT2": Leader("GS", 0x1210a, 100),   # world areas: the name first; 45 records, ids 1..71 (base 39, $1$ 61,
    #   62, $3$ 66..68, $5$ 71; $2$ and $4$ empty). The grid is seven arrays of 100 from G[0x14c963]: AMINIT2 writes
    #   the picture, kind and map x, y; AMINIT writes the sort key G[0x14c9c7], the destination G[0x14ca8f] and
    #   G[0x14cbbb] on each ALLMAP walk
    "WDINIT": Leader("G", 0x14cc1f, 100, arrays=(   # world map ornaments 1..61 (41: base 37, $2$..$5$ one each): the
        ("G", 0x14d327, 5), ("G", 0x14d51b, 5))),   # picture first; the required and hiding flags (2 and 3 records)
    "LKINIT": Leader("GS", 0x1fc5e, 30, arrays=(   # 結陣 formations 1..6: the name first; three arrays back to back
        ("G", 0x707dde, 13), ("G", 0x707f64, 1), ("G", 0x707f82, 4))),   # with too few records to find their strides
    "DPINIT": Leader("GS", 0x1fb96, 100),   # the facility kinds' names, keyed by PLINIT's kind (1..6, $3$ 7): the name
    "ALINIT": Leader("G", 0x6ba756, 1000),   # recipes 1..986 (458): the kind first; the bit-sets of bit 3 into the
    #   item source bits G[0x50effa] at each fragment's end read as an array at G[0x50e858] stride 5
    "IMINIT": Leader("G", 0x5ccaa5, 4000, stride=11, arrays=(   # equipment growth by item id (315, 1001..2930): a
        ("G", 0x625885, 130), ("G", 0x6a47c5, 10), ("G", 0x6ae405, 10))),   # record writes its levels' 1s first;
    #   the thirteen values a level are written through a local pointer (lookup-array-2d … 0x82), the other two
    #   arrays have too few records for their stride
    "RCINIT": Leader("G", 0x6c533d, 100),   # the training ground's pupils, by character id (50..53, 55, 56): the
    #   picture first
    "EBINIT": Leader("G", 0x5298e4, 1000, arrays=(   # units 1..998: the sort key leads (every record writes it); the
        ("G", 0x523b24, 17), ("G", 0x532d54, 13), ("G", 0x53601c, 13), ("G", 0x5392e4, 13))),   # pictures, stats,
    #   growth and caps, which the inference splits into stride-16 and stride-12/15 pieces off the grid otherwise. The
    #   story units write their CT picture G[0x14a509 + id] (CNINIT's grid, 969 mod 1000) before the sort key; the
    #   tail's bit-set writes (EBINIT@0x18015 on) are an item array INFOIT reads at G[0x50effa], reported as two
    #   pieces off the grid and 23 cells outside. G[0x52ac6c] (two ids) and G[0x544e64] (two ids) are too thin to be found
    "CNINIT": Leader("G", 0x14acdc, 1000),   # speakers 1..985, a speaker id a unit id: the voice character leads;
    #   $1$'s speaker 129 writes only its names, so 84 records of 85
    "ITINIT": Leader("GS", 0x18e40, 4000, arrays=(   # items, ids 1..3185: the name first; 732 base, 30, 24, 112, 14, 11
        ("G", 0x5ac705, 13),)),   # from $1$..$5$; the stat row: init_layout tries no stride 13 (else 12, off the grid)
    "SKINIT": Leader("GS", 0x1d4f4, 1000, arrays=(   # skills, ids 1..803: the name first; 388 base, 13, 2, 22, 14, 11
        ("G", 0x6d2cda, 13),   # from $1$..$5$; the stat row (else two pieces off the grid, strides 9 and 12)
        ("G", 0x6c6d72, 1), ("G", 0x6c7542, 1), ("G", 0x6d6f42, 1))),   # 2, 4 and 15 records: too few to win
    "ILINIT": Leader("GS", 0x1e494, 30, stride=5, arrays=(   # conditions 1..29: the five level names; two cells of
        ("G", 0x6da720, 45),)),   # condition 1 come first; the stat change per level, 9 x 5 (else stride 40, off grid)
    # AFINIT: no leader. Races 1..15, affinity levels 0..11, item categories 0..26 and skill categories 1..13, each by
    #   its own id, and the race grid G[0x6f22fb] (10 a race), written cell by cell; its cells are reported alone
    "OFINIT": Leader("GS", 0x1e58e, 1000, arrays=(   # equipment links, ids 1..97: the name first; 83 base, 85, 86..88,
        ("G", 0x6eec3f, 13),   # 91..95, 97 from $1$, $2$, $3$, $5$; the stat row (else stride 12, off the grid)
        ("G", 0x6f1f07, 1),)),   # one record (暗殺者), past the stat row
    "DGINIT": Leader("G", 0x6dae46, 100),   # the 女神's degrees 1..16; each degree's threshold G[0x6daf72 + d] is
    #   written ahead of its leader, so it shows at G[0x6daf73]. CCINIT and SETL2DMOC are code run on demand: no leader
    "LAINIT": Leader("GS", 0x173ea, 40),   # terrain kinds: the name first; 35 records, ids 1..39, all in the base.
    #   The default tile pictures G[0x510edb] [20], keyed by tile graphic, follow the records cell by cell and are
    #   reported outside
    "OBINIT": Leader("GS", 0x17412, 100),   # object kinds: the name first; 52 records, ids 1..96 (68 from $3$). The
    #   draw mode G[0x5110e4] has two records, too few for an array: its cells are reported outside
    "RTINIT": Leader("G", 0x1d0eba, 1000, stride=50, also=(0x2f5e3a,), arrays=(   # unit routines 1..999, 50 steps
        # an id, no strings; the move half from G[0x1d0eba] (MVRTN) and the battle half from G[0x2f5e3a] (BTRTN), 24
        # slots of 50000 cells each: eight arrays of one cell a step, two of three, two of five; most have one record
        # or none, so all are named (six are never written; 0x21a29a and the battle half's 0x31a82a..0x33f21a are
        # neither written nor read and are left out)
        ("G", 0x1d0eba, 50), ("G", 0x1dd20a, 50), ("G", 0x1e955a, 50), ("G", 0x1f58aa, 50), ("G", 0x201bfa, 50),
        ("G", 0x20df4a, 50), ("G", 0x2265ea, 50), ("G", 0x23293a, 150), ("G", 0x25732a, 150), ("G", 0x27bd1a, 250),
        ("G", 0x2b8daa, 250),
        ("G", 0x2f5e3a, 50), ("G", 0x30218a, 50), ("G", 0x30e4da, 50), ("G", 0x34b56a, 50), ("G", 0x3578ba, 150),
        ("G", 0x37c2aa, 150), ("G", 0x3a0c9a, 250), ("G", 0x3ddd2a, 250))),
    "STINIT2": Leader("G", 0x14e4e0, 1000),   # stages: the labyrinth first; 145 records, ids 1..921 (base 102, $1$ 10,
    #   $2$ 6, $3$ 19, $4$ 2, $5$ 6; no layer writes a base id). The labyrinths' names GS[0x1216e] [100], keyed by
    #   labyrinth, come first (the 34 writes before a layer's first record) and show as three stray string arrays;
    #   G[0x41adba] [unit][1000] (a unit's stages, 860 cells) shows as 18 pieces off the grid and the 530 cells
    #   outside; G[0x14f098] [10], the required units, is never written
    "HAINIT": Leader("G", 0x512021, 1000, arrays=(   # hall art: the labyrinth first; 256 records, ids 1..269
        ("G", 0x513791, 2), ("G", 0x513f61, 2))),   # the required and forbidden flags, two cells an id (SETROOM@0x195,
    #   @0x1f8), column 0 written
    "DIINIT": Leader("G", 0x5173bc, 2000, group=10),   # dig tables, id = 10 x table + slot (table = (object kind -
    #   31) x 100 + payload): the slot's threshold first; 781 slots in 170 tables. The † array G[0x50eb9a] is the
    #   layers' bit-sets into item_source_bits G[0x50effa][item], not a dig array; G[0x51835c] and G[0x5192fc]
    #   [2000] are never written, so they are not reported
    "CDINIT2": Leader("G", 0x514732, 200, arrays=(   # field cards 1..156: the type first; 130 records ($1$ empty)
        ("G", 0x515092, 3), ("G", 0x5152ea, 3),   # the recovery ranges of three values: 3 records each, too few
        ("G", 0x515542, 3), ("G", 0x51579a, 3),   # the damage ranges: 4 records each
        ("G", 0x5159f2, 30))),   # the conditions given, a column a condition: 3 records (columns 8..10). The flag
    #   arrays G[0x5147fa] and G[0x514a52] [200][3] and G[0x514e3a] are never written
    "MIINIT": Leader("GS", 0x125ca, 10000, group=10, arrays=(   # missions, id = 10 x stage + slot (slots 1..6): the
        ("G", 0x17de98, 1),)),   # name first; 340 records on 103 stages. G[0x17de98] holds one cell, mission 1015's,
    #   too few to win its place; the opening conditions (G[0x18a1e8] .. G[0x1c9988]), the plant and flag rewards and
    #   the counted item are never written
    "CVINIT": Leader("G", 0x14a8f1, 1000),   # voice settings 0..29: the name colour first. Setting r writes
    #   G[0x14b0c4 + speaker(r)] = r, keyed by voice character, which the inference reports at G[0x14b0c1]
    "OPINIT1": Leader("G", 0x127220, 4000, group=100),   # options items, 100 x page + item: the tab first; the help
    #   lines and the five control arrays from G[0x129160] are keyed 200 x page + item (CONFIG1@0x147a), which no
    #   stride expresses, so the tool lists them off the grid
    "OPINIT2": Leader("G", 0x132da0, 40),   # the option pages' order, pages 1 to 4 and 6 to 13 (CONFIG1@0x1303)
    "GSINIT": Leader("GS", 0x78f4, 30),   # new-game options 1, 11, 12 and 21 to 23: the name first (GAMESTART@0x10ec)
    "EUINIT": Leader("G", 0x122795, 10, arrays=(   # the extras room's guides 1 to 3: the character first
        ("G", 0x1227b3, 5),)),   # five voices a guide (ROOM@0x691)
    "CGINIT": Leader("G", 0x107a0c, 3000, stride=3, arrays=(   # an entry writes its CG, thumbnail and save picture
        ("G", 0x10cc14, 1),)),   # first (CGVIEWER, SAVE@0x10a6); CGVIEWER's y offset, one entry (CGVIEWER@0x19a0)
    "SPINIT": Leader("G", 0x122271, 320, group=8),   # 40 pages of 8, id = 8 x page + slot (SETMEMOIR@0x1e1)
    "MUINIT": Leader("G", 0x12265c, 100),   # 36 tracks; the titles at GS[0x3628] are read by no script
    "FAINIT": Leader("G", 0x1227e6, 1000),   # 137 objectives: the sort key first (INFOFA@0x82f); SETFATE reads the
    #   six flag arrays at stride 3
    "VIINIT": Leader("G", 0x132e07, 1000),   # the glossary: the sort key first (INFOVO@0x7c7); six conditions for
    #   each of ten lines at G[0x1331ef]
    "CIINIT": Leader("GS", 0xa40a, 1000, arrays=(   # the profiles: the name first, since no record writes the sort key
        ("G", 0x143f78, 21),)),   # three conditions for each of seven lines (sparse, five profiles)
    "BIINIT": Leader("G", 0x149569, 1000),   # 116 information topics: the sort key first (INFOBA@0x7c7)
    "BTANINIT2": Leader("G", 0x6f3420, 1000, stride=6, arrays=(   # battle animations 1..744, six parts an id, no
        ("G", 0x6f4b90, 6), ("G", 0x6f6300, 1))),   # strings; 129 base, 5 from $1$, 4 from $4$; arrays back to back
    # No leader: AFINIT (races 1..15, affinity levels 0..11, item categories 0..26, skill categories 1..13, each by
    #   its own id, and the race grid G[0x6f22fb], 10 a race, written cell by cell) and SHINIT2 (81 bit-sets of bit 4
    #   into item_source_bits G[0x50effa], one per item SHINIT offers): their cells are reported alone. BIINIT's and
    #   the others' are above. The on-demand tables (SCJUMP, BTANINIT, AMINIT, CCINIT, CDINIT, MPINIT, STINIT, SHINIT,
    #   DRINIT) are not in the boot image; docs/amayui-data-tables.md reads them from their listings
}

LEADERS: dict[str, Leader] = {"arterial": ARTERIAL, "verita": VERITA, "bg0": BG0, "koukaku": KOUKAKU,
                               "ladea": LADEA, "rhapsody": RHAPSODY, "sankai": SANKAI,
                               "amayui": AMAYUI}.get(paths.CONTEXT.profile_id, {})
AREA: AreaRule | None = AREAS.get(paths.CONTEXT.profile_id)


@dataclass
class Array:
    bank: str
    base: int
    stride: int
    columns: dict[int, dict] = field(default_factory=dict)
    on_grid: bool = True

    @property
    def key(self) -> str:
        return f"{self.bank}:{self.base:#x}"


def table_of(script: str) -> tuple[int, str]:
    """(layer, table) of a boot script name: `$3$CDINIT.BIN` is layer 3 of CDINIT."""
    match = re.fullmatch(r"(?:\$(\d)\$)?([A-Z0-9]+)\.BIN", script)
    return int(match.group(1) or 0), match.group(2)


@cache
def image() -> dict[str, dict[tuple[str, int], tuple[int, object]]]:
    """table -> {(bank, address): (layer, value)}: each cell's final value and the layer that wrote it last."""
    if not IMAGE.exists():
        raise SystemExit(f"missing {IMAGE}; run tools/init_image.py first")
    cells: dict[str, dict] = defaultdict(dict)
    for entry in json.loads(IMAGE.read_text(encoding="utf-8"))["scripts"]:
        layer, table = table_of(entry["script"])
        for bank, written in (("G", entry["ints"]), ("GS", entry["strings"])):
            for address, value in written.items():
                cells[table][(bank, int(address))] = (layer, value)
    return cells


@cache
def ran_layers() -> dict[str, set[int]]:
    """table -> the layers the executed image ran. A fragment its caller skipped (`halt: skipped`, bg0's special
    mode) or never called has no records: its listing's writes are not the boot's."""
    ran: dict[str, set[int]] = defaultdict(set)
    for entry in json.loads(IMAGE.read_text(encoding="utf-8"))["scripts"]:
        if entry.get("halt") != "skipped":
            layer, table = table_of(entry["script"])
            ran[table].add(layer)
    return ran


def boot_tables() -> list[str]:
    """The tables of the executed image, in boot order."""
    order: list[str] = []
    for entry in json.loads(IMAGE.read_text(encoding="utf-8"))["scripts"]:
        _, table = table_of(entry["script"])
        if table not in order:
            order.append(table)
    return order


def write_order(table: str, layer: int) -> list[tuple[str, int]]:
    """The cells a layer's script names as an instruction's first operand, in code order."""
    path = DISASM / (f"{table}.asm" if layer == 0 else f"${layer}${table}.asm")
    if not path.exists():
        return []
    writes = []
    for line in path.read_text(encoding="utf-8").split("\n"):
        match = WRITE.match(line)
        if match:
            writes.append((BANKS[match.group(2)], int(match.group(3), 16)))
    return writes


@cache
def consumers() -> dict[tuple[str, int], dict]:
    """(bank, base) -> {strides: {stride: uses}, scripts: n}, from every lookup-array in the corpus."""
    if not DISASM.is_dir():
        raise SystemExit(f"missing {DISASM}; run tools/extract_phase2.py first")
    found: dict[tuple[str, int], dict] = {}
    for path in sorted(DISASM.glob("*.asm")):
        text = path.read_text(encoding="utf-8")
        seen = set()
        for bank, base in LOOKUP.findall(text):
            seen.add((BANKS[bank], int(base, 16), 1))
        for bank, base, stride in LOOKUP_2D.findall(text):
            seen.add((BANKS[bank], int(base, 16), int(stride, 16)))
        for bank, base, stride in seen:
            slot = found.setdefault((bank, base), {"strides": Counter(), "scripts": 0})
            slot["strides"][stride] += 1
        for key in {(bank, base) for bank, base, _ in seen}:
            found[key]["scripts"] += 1
    return found


def records_of(table: str, leader: Leader) -> tuple[list[tuple[int, int, list[tuple[str, int]]]],
                                                    dict[int, list[tuple[str, int]]]]:
    """([(layer, id, writes)], {layer: the writes before its first record}). A record's writes run from its leader
    to the next record's."""
    records, before = [], {}
    for layer in sorted(ran_layers()[table]):
        current = None
        for bank, address in write_order(table, layer):
            base = next((b for b in leader.bases if bank == leader.bank
                         and b <= address < b + leader.capacity * leader.stride), None)
            if base is not None:
                rid = (address - base) // leader.stride
                if current is None or current[1] != rid:   # another cell of the same id goes on with the record
                    current = (layer, rid, [])
                    records.append(current)
            elif current is None:
                before.setdefault(layer, []).append((bank, address))
            else:
                current[2].append((bank, address))
    return records, before


def infer(table: str, leader: Leader) -> tuple[list[Array], list[tuple[str, int]], dict]:
    """The table's arrays, the cells no array holds, and what the records looked like."""
    records, before = records_of(table, leader)
    arrays, loose = infer_arrays(leader, records, image()[table], consumers(), before)
    shape = {"records": len(records), "layers": dict(sorted(Counter(r[0] for r in records).items())),
             "ids": (min(r[1] for r in records), max(r[1] for r in records)) if records else None,
             "before_first_record": sum(len(writes) for writes in before.values())}
    return arrays, loose, shape


def infer_arrays(leader: Leader, records: list[tuple[int, int, list[tuple[str, int]]]],
                 cells: dict[tuple[str, int], tuple[int, object]],
                 indexed: dict[tuple[str, int], dict],
                 before: dict[int, list[tuple[str, int]]] | None = None) -> tuple[list[Array], list[tuple[str, int]]]:
    """Steps 2 and 3 of the method: the arrays the records' writes agree on, with every cell of `cells` (address
    -> (layer, value)) placed in them, and the cells none holds. `indexed` holds the bases the scripts index, and
    `before` each layer's writes ahead of its first record."""
    # The writes between two leaders, with the record before them and the record after them (None at a layer's end).
    runs: list[tuple[int | None, int | None, list[tuple[str, int]]]] = []
    for at, (layer, rid, writes) in enumerate(records):
        if at == 0 or records[at - 1][0] != layer:
            runs.append((None, rid, (before or {}).get(layer, [])))
        following = records[at + 1] if at + 1 < len(records) and records[at + 1][0] == layer else None
        runs.append((rid, following[1] if following else None, writes))
    shared: Counter = Counter()
    for earlier, later, writes in runs:   # a run counts once for a key, whichever of its writes and records give it
        shared.update({(bank, stride, address - stride * rid) for bank, address in set(writes)
                       for rid in {earlier, later} - {None} for stride in STRIDES})
    keys: Counter = Counter()
    for earlier, later, writes in runs:
        owners = [rid for rid in (earlier, later) if rid is not None]   # a tie goes to the record before
        for bank, address in writes:
            support, _, stride, rid = max((shared[(bank, s, address - s * rid)], -at, s, rid)
                                          for at, rid in enumerate(owners) for s in reversed(STRIDES))
            # max() prefers the larger stride on a tie; the smaller is wanted, as before.
            stride = min(s for s in STRIDES if shared[(bank, s, address - s * rid)] == support)
            if support >= 2:
                keys[(bank, stride, address - stride * rid)] += 1

    # Arrays from the keys two or more records share, widest support first, so a rare column joins the array its
    # neighbours made instead of founding one at another stride.
    arrays: list[Array] = [Array(leader.bank, base, leader.stride) for base in leader.bases]
    declared = [Array(bank, base, stride) for bank, base, stride in leader.arrays]
    arrays += declared
    for (bank, stride, key), _ in sorted(keys.items(), key=lambda item: (-item[1], item[0])):
        if any(a.bank == bank and a.base <= key < a.base + a.stride for a in arrays):
            continue
        # A declared array keeps its base: the leader names it, so a key below it is another record's cell.
        joined = next((a for a in arrays if a.bank == bank and a.stride == stride and key < a.base < key + stride
                       and not any(a is d for d in declared)), None)
        if joined:
            joined.base = key   # a lower column of an array found by a higher one
            continue
        if any(a.bank == bank and a.base < key + stride and key < a.base + a.stride * leader.capacity
               for a in arrays):
            continue            # inside another array's range: that array's cell at another id
        arrays.append(Array(bank, key, stride))
    # A consumer names the true base where column 0 is never written.
    for array in arrays:
        if any(array is d for d in declared):
            continue
        for (bank, base) in indexed:
            if bank == array.bank and array.base - array.stride < base < array.base \
                    and not any(o is not array and o.bank == bank and o.base <= base < o.base + o.stride for o in arrays):
                array.base = base
                break
    arrays.sort(key=lambda a: (a.bank, a.base))

    by_bank = {bank: [a for a in arrays if a.bank == bank] for bank in ("G", "GS")}
    loose = []
    for (bank, address), (layer, value) in sorted(cells.items()):
        candidates = by_bank[bank]
        at = bisect_right([a.base for a in candidates], address) - 1
        array = candidates[at] if at >= 0 else None
        if array is None or address >= array.base + array.stride * leader.capacity:
            loose.append((bank, address))
            continue
        rid, column = divmod(address - array.base, array.stride)
        slot = array.columns.setdefault(column, {"ids": [], "layers": Counter(), "values": []})
        slot["ids"].append(rid)
        slot["layers"][layer] += 1
        slot["values"].append(value)
    arrays = [a for a in arrays if a.columns]
    mark_grid(leader, arrays)
    return arrays, loose


def mark_grid(leader: Leader, arrays: list[Array]) -> None:
    """Step 4: in each bank, the bases most arrays agree on modulo the capacity are the grid, and an array that
    disagrees is off it. The leading arrays are not asked (a leader may lie among another table's arrays), and a
    bank where no two arrays agree has no grid."""
    for bank in ("G", "GS"):
        asked = [a for a in arrays if a.bank == bank and not (bank == leader.bank and a.base in leader.bases)]
        classes = Counter(a.base % leader.capacity for a in asked)
        if not classes:
            continue
        grid, members = max(classes.items(), key=lambda item: (item[1], -item[0]))
        if members >= 2:
            for a in asked:
                a.on_grid = a.base % leader.capacity == grid


def describe(values: list, bank: str) -> str:
    if bank == "GS":
        return " | ".join(str(v)[:18] for v in values[:3])
    numbers = [v for v in values if isinstance(v, int)]
    counts = Counter(numbers)
    text = f"{min(numbers)}..{max(numbers)}, {len(counts)} distinct"
    if len(counts) <= 6:
        text += " " + ", ".join(f"{value}×{n}" for value, n in sorted(counts.items()))
    return text


def uses_text(array: Array, group: int | None) -> str:
    use = consumers().get((array.bank, array.base))
    if not use:
        return "no lookup"
    strides = ", ".join(f"stride {stride}" + (f" ({n} scripts)" if len(use["strides"]) > 1 else "")
                        for stride, n in sorted(use["strides"].items()))
    return f"{use['scripts']} scripts, {strides}"


def by_consumers(table: str) -> list[Array]:
    """A table without a leader, by the arrays the scripts index: each cell goes to the indexed array with the
    greatest base at or below it, at the stride most scripts use. An array no script indexes with a variable is
    not seen, and its cells are counted in the one before it, so read large row numbers with care."""
    bases = {bank: sorted(base for (b, base) in consumers() if b == bank) for bank in ("G", "GS")}
    arrays: dict[tuple[str, int], Array] = {}
    for (bank, address), (layer, value) in sorted(image().get(table, {}).items()):
        at = bisect_right(bases[bank], address) - 1
        base = bases[bank][at] if at >= 0 else address
        stride = consumers()[(bank, base)]["strides"].most_common(1)[0][0] if at >= 0 else 1
        array = arrays.setdefault((bank, base), Array(bank, base, stride))
        rid, column = divmod(address - base, stride)
        slot = array.columns.setdefault(column, {"ids": [], "layers": Counter(), "values": []})
        slot["ids"].append(rid)
        slot["layers"][layer] += 1
        slot["values"].append(value)
    return sorted(arrays.values(), key=lambda a: (a.bank, a.base))


def cleared_arrays(lines: list[str], rule: AreaRule) -> list[tuple[int, int]]:
    """[(base, cells per slot)] from the range clears an area table opens with: `copy-to-global BASE SLOTS` clears
    one cell a slot, and `mul (local-int 0x0) SLOTS N` before a clear of that many cells N a slot. The clears are
    the script's first instructions."""
    arrays, count = [], None
    for line in lines:
        instruction = INSTRUCTION.match(line)
        if not instruction:
            continue
        if times := TIMES.match(instruction.group(1)):
            count = int(times.group(1), 16) * int(times.group(2), 16)
            continue
        clear = CLEAR.match(instruction.group(1))
        if not clear:
            break
        cells = count if clear.group(2).startswith("(") else int(clear.group(2), 16)
        if cells is None or cells % rule.slots:
            raise ValueError(f"a clear of {cells} cells is not a whole number of {rule.slots} slots: {line.strip()}")
        arrays.append((int(clear.group(1), 16), cells // rule.slots))
        count = None
    return arrays


def area_writes(lines: list[str], rule: AreaRule) -> list[tuple[int, str, int, str]]:
    """[(area, bank, address, operand)]: each constant write after an area's test (`eq … (global-int SELECTOR) N`),
    up to the next area's."""
    writes, area, test_of = [], None, rule.test
    for line in lines:
        instruction = INSTRUCTION.match(line)
        if not instruction:
            continue
        if test := test_of.match(instruction.group(1)):
            area = int(test.group(1), 16)
        elif area is not None and (write := CONSTANT.match(instruction.group(1))):
            writes.append((area, BANKS[write.group(2)], int(write.group(3), 16), write.group(4)))
    return writes


def area_table(table: str, rule: AreaRule) -> list[dict]:
    """An area table's arrays with what the base script and its appends write into them: for each, its cells per
    slot and the areas, slots and values it gets. The integer arrays are the ones the script clears; a string
    array is the one the scripts index at or below the strings' cells."""
    listing = (DISASM / f"{table}.asm").read_text(encoding="utf-8").split("\n")
    arrays = [{"bank": "G", "base": base, "cells": cells, "areas": set(), "slots": set(), "values": []}
              for base, cells in cleared_arrays(listing, rule)]
    indexed = sorted(base for (bank, base) in consumers() if bank == "GS")
    strings: dict[int, dict] = {}
    for layer in range(5):
        path = DISASM / (f"{table}.asm" if layer == 0 else f"${layer}${table}.asm")
        if not path.is_file():
            continue
        for area, bank, address, operand in area_writes(path.read_text(encoding="utf-8").split("\n"), rule):
            if bank == "GS":
                at = bisect_right(indexed, address) - 1
                base = indexed[at] if at >= 0 and address - indexed[at] < rule.slots else address
                array = strings.setdefault(base, {"bank": "GS", "base": base, "cells": 1, "areas": set(),
                                                  "slots": set(), "values": []})
                value = operand.strip('"')
            else:
                array = next((a for a in arrays if a["base"] <= address < a["base"] + rule.slots * a["cells"]), None)
                if array is None:
                    continue
                value = int(operand, 0) if re.fullmatch(r"-?0x[0-9a-f]+|-?\d+", operand) else None
            array["areas"].add(area)
            array["slots"].add((address - array["base"]) // array["cells"])
            if value is not None:
                array["values"].append(value)
    return arrays + [strings[base] for base in sorted(strings)]


def area_report(table: str, as_markdown: bool) -> None:
    arrays = area_table(table, AREA)
    if as_markdown:
        print("| array | cells per slot | areas | slots | values | holds |")
        print("|---|---|---|---|---|---|")
    else:
        print(f"{table}: run for an area; {len(arrays)} arrays of {AREA.slots} slots")
    for array in arrays:
        name = f"{array['bank']}[{array['base']:#x}]"
        slots = f"{min(array['slots'])}..{max(array['slots'])}" if array["slots"] else "none"
        values = describe(array["values"], array["bank"]) if array["values"] else "never written"
        if as_markdown:
            print(f"| `{name}` | {array['cells']} | {len(array['areas'])} | {slots} | {values.replace('|', '/')} | |")
        else:
            print(f"  {name} x{array['cells']}: {len(array['areas'])} areas, slots {slots}: {values}")


def report(table: str) -> None:
    if AREA and table in AREA.tables:
        area_report(table, as_markdown=False)
        return
    leader = LEADERS.get(table)
    cells = image().get(table, {})
    if leader is None:
        ints = sum(1 for (bank, _) in cells if bank == "G")
        print(f"{table}: no leader; {ints} int cells and {len(cells) - ints} string cells, by the arrays the scripts "
              f"index:")
        for array in by_consumers(table):
            ids = sorted({rid for slot in array.columns.values() for rid in slot["ids"]})
            written = sum(len(slot["ids"]) for slot in array.columns.values())
            values = [v for slot in array.columns.values() for v in slot["values"]]
            columns = "" if array.stride == 1 else f", columns {min(array.columns)}..{max(array.columns)}"
            print(f"  {array.bank}[{array.base:#x}] stride {array.stride}: {uses_text(array, None)}; rows "
                  f"{ids[0]}..{ids[-1]} ({len(ids)}){columns}, {written} cells: {describe(values, array.bank)}")
        return
    arrays, loose, shape = infer(table, leader)
    group = f", {leader.group} slots a row" if leader.group else ""
    print(f"{table}: {shape['records']} records by layer {shape['layers']}, ids {shape['ids']}, capacity "
          f"{leader.capacity}{group}; {len(arrays)} arrays, {len(loose)} cells outside them, "
          f"{shape['before_first_record']} writes before a layer's first record")
    for array in arrays:
        off = "" if array.on_grid else " † off the grid"
        print(f"  {array.bank}[{array.base:#x}] stride {array.stride}{off}: {uses_text(array, leader.group)}")
        for column, slot in sorted(array.columns.items()):
            layers = " ".join(f"L{k}:{v}" for k, v in sorted(slot["layers"].items()))
            print(f"    +{column:<3} {len(slot['ids']):5} records [{layers}]  {describe(slot['values'], array.bank)}")
    if loose:
        print("  outside:", ", ".join(f"{bank}[{address:#x}]" for bank, address in loose[:12]),
              "…" if len(loose) > 12 else "")


def markdown(table: str) -> None:
    """The table's arrays as a Markdown table, for the game's data-tables document: one row per array, with an
    empty cell for what it holds. `†` marks an array off the table's grid."""
    if AREA and table in AREA.tables:
        area_report(table, as_markdown=True)
        return
    leader = LEADERS.get(table)
    arrays = infer(table, leader)[0] if leader else by_consumers(table)
    print("| array | cells per id | columns written | ids | values | holds |")
    print("|---|---|---|---|---|---|")
    for array in arrays:
        columns = sorted(array.columns)
        written = "" if array.stride == 1 else (f"{columns[0]}" if len(columns) == 1 else f"{columns[0]}..{columns[-1]}")
        ids = len({rid for slot in array.columns.values() for rid in slot["ids"]})
        values = describe([v for column in columns for v in array.columns[column]["values"]], array.bank)
        mark = "" if array.on_grid else " †"
        print(f"| `{array.bank}[{array.base:#x}]`{mark} | {array.stride} | {written} | {ids} | "
              f"{values.replace('|', '/')} | |")


def write(table: str) -> None:
    leader = LEADERS.get(table)
    if leader is None:
        return
    arrays, loose, shape = infer(table, leader)
    DATA.mkdir(parents=True, exist_ok=True)
    document = {
        "table": table, "leader": {"bank": leader.bank, "base": f"{leader.base:#x}", "capacity": leader.capacity,
                                   "group": leader.group, "also": [f"{base:#x}" for base in leader.also]},
        "records": shape,
        "arrays": [{
            "bank": a.bank, "base": f"{a.base:#x}", "stride": a.stride, "on_grid": a.on_grid,
            "consumers": {"scripts": use["scripts"], "strides": dict(use["strides"])}
            if (use := consumers().get((a.bank, a.base))) else None,
            "columns": {str(column): {"records": len(slot["ids"]), "layers": dict(slot["layers"]),
                                      "cells": dict(zip(map(str, slot["ids"]), slot["values"]))}
                        for column, slot in sorted(a.columns.items())},
        } for a in arrays],
        "outside": [{"bank": bank, "address": f"{address:#x}"} for bank, address in loose],
    }
    path = DATA / f"{table}.layout.json"
    path.write_text(json.dumps(document, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"wrote {path}")


def main(argv: list[str]) -> int:
    # --leader BANK:BASE:CAPACITY[:GROUP[:STRIDE]] tries a leader for the one table named, without editing
    # LEADERS (GROUP 0 or empty for none).
    if "--leader" in argv:
        at = argv.index("--leader")
        bank, base, capacity, *more = argv[at + 1].split(":")
        argv = argv[:at] + argv[at + 2:]
        table = next(a for a in argv if not a.startswith("--"))
        LEADERS[table] = Leader(bank, int(base, 16), int(capacity, 0), int(more[0] or "0", 0) or None if more else None,
                                int(more[1], 0) if len(more) > 1 else 1)
    tables = [a for a in argv if not a.startswith("--")] or boot_tables()
    for table in tables:
        if "--write" in argv:
            write(table)
        elif "--markdown" in argv:
            markdown(table)
        else:
            report(table)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
