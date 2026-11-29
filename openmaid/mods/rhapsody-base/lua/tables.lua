-- The rhapsody.tables format's handlers (data patches spec §6, docs/superpowers/specs/2026-11-17-data-patches-design.md).
-- Hand-written. A document names records by table, decimal id and field, by the registry's names, as OMS does:
-- skill["421"].equip_cost is skill[421].equip_cost. A table the record map keys by a scope is named through it:
-- battle["11"].cell["45"].land is the land of cell 45 (row 2, column 1) of stage 11's map, and
-- battle["11"].deployment["3"].character the character of slot 3 of stage 11's deployment.
-- ome-records checks the whole document against the record map before its first write, and writes through this base
-- mod's own accessors. What builds each table, its scope, and which fields a save holds come from
-- lua/generated/tables.lua.
local records = require("ome-records")

local applier = records.applier {
    map = require("generated.tables"),
    table = maid.names.table,
    -- A one-record table's single cell is written through the base mod's scalars.
    g = maid.names.g,
    labels = { "boot", "stage" },
    -- The event each label is applied at: a document with a part at an event this install does not raise is refused
    -- whole, rather than applied in part (spec §6.2).
    events = { boot = "rhapsody.data.layered", stage = "rhapsody.stage.loaded" },
    -- A file that names a table or a field by an old name gets one line for each old name in lua.log.
    log = maid.log.warn,
}

--- At rhapsody.data.layered: a contribution's boot tables, after every layer and before INIT2's last work.
function apply_boot(event, contribution)
    return applier:apply(contribution, { built_by = "boot" })
end

--- At rhapsody.stage.loaded: a contribution's part for the stage whose map and deployment MPINIT and USINIT have just
--- written, for the battle, its briefing, or the map beneath a scene on a load.
function apply_stage(event, contribution)
    return applier:apply(contribution, { built_by = "stage", scope = { battle = event.stage } })
end
