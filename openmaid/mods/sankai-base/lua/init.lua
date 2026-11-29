-- sankai-base's helpers (Lua scripting spec §9.3): changes made the way the game makes them, by calling its own scripts
-- (spec §10). A helper's writes are this base mod's, so a mod that uses one lists none of them under [lua] writes; the
-- trace names the mod whose handler called the helper. A helper that calls a script runs in a handler the interpreter
-- invoked (a hook, a watch or an event), not in init.lua, ome.session.start or the console.

local g = maid.names.g
local counts = maid.names.table("force_item_stocks")

local base = {}

local function whole(value, what, low, high)
    if type(value) ~= "number" or value ~= math.floor(value) or value < low or value > high then
        error(string.format("bad argument %s (an integer from %d to %d expected, got %s)", what, low, high,
                            tostring(value)), 3)
    end
    return value
end

---Give force `force` `count` of item `item`, as the game does: ADDITEM adds the count to the force's stock of the item
---(force_item_stocks, items below 1000), kept within 0 and 999, or, for a material (kind 5, 1001 and up), adds the
---count times the item's resource yields to the force's resources (force_resources), kept within 0 and 999999. For a
---force in play (G[0x30be80]) it sets story flag 9000 + item for an item of kind 1 or 2 (scene_played_flags) and marks
---the item seen in the item book, in the save and the shared profile. The rings 1 to 6 and item 25 are unique: adding
---one counts the force's rings again and takes the item from the other force that held it. The argument cells ADDITEM
---reads are put back as they were.
---@param item integer an item id, 1 to 1999
---@param count? integer how many, 1 to 999; 1 when nil
---@param force? integer the force, 1 to 99; the player's force (player_force) when nil
---@return integer stock the force's stock of `item` after the gift (0 for a material, which is not stocked)
function base.give_item(item, count, force)
    whole(item, "#1 to 'give_item'", 1, 1999)
    count = whole(count == nil and 1 or count, "#2 to 'give_item'", 1, 999)
    force = whole(force == nil and g.player_force or force, "#3 to 'give_item'", 1, 99)
    local item_before, count_before, force_before = g.item_in_work, g.item_count_in_work, g.item_force_in_work
    g.item_in_work, g.item_count_in_work, g.item_force_in_work = item, count, force
    local ok, err = pcall(maid.vm.call, "ADDITEM")
    g.item_in_work, g.item_count_in_work, g.item_force_in_work = item_before, count_before, force_before
    if not ok then error(err, 0) end
    if item >= 1000 then return 0 end
    return counts[force][item]
end

return base
