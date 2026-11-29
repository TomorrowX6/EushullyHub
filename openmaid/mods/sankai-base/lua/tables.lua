-- The sankai.tables format's handlers (data patches spec §6, docs/superpowers/specs/2026-11-17-data-patches-design.md).
-- Hand-written. A document names records by table, decimal id and field, by the registry's names, as OMS does:
-- item["101"].name is item[101].name. A table the record map keys by a scope is named through it:
-- world["1"].zone["12"].name is zone 12's name in world 1, and battle_field["5"].cell["40"] cell 40 of field 5's grid.
-- ome-records checks the whole document against the record map before its first write, and writes through this base
-- mod's own accessors. What builds each table, its scope, and which fields a save holds come from
-- lua/generated/tables.lua.
local records = require("ome-records")

local applier = records.applier {
    map = require("generated.tables"),
    table = maid.names.table,
    -- A one-record table's single cell is written through the base mod's scalars.
    g = maid.names.g,
    labels = { "boot", "world", "field" },
    -- The event each label is applied at: a document with a part at an event this install does not raise is refused
    -- whole, rather than applied in part (spec §6.2).
    events = { boot = "sankai.data.layered", world = "sankai.world.loaded", field = "sankai.field.loaded" },
    -- A file that names a table or a field by an old name gets one line for each old name in lua.log.
    log = maid.log.warn,
}

--- At sankai.data.layered: a contribution's boot tables, after every layer and before INIT2's last work.
function apply_boot(event, contribution)
    return applier:apply(contribution, { built_by = "boot" })
end

--- At sankai.world.loaded: a contribution's part for the world whose settings, zones and sea areas SETWORLD has just
--- written, for a new world or the world in play on a boot or a load.
function apply_world(event, contribution)
    return applier:apply(contribution, { built_by = "world", scope = { world = event.world } })
end

--- At sankai.field.loaded: a contribution's part for the battle field FIINIT and FMINIT have just written, for the
--- battle, its briefing or the sea map.
function apply_field(event, contribution)
    return applier:apply(contribution, { built_by = "field", scope = { battle_field = event.field } })
end
