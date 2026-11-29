-- rhapsody-base's helpers (Lua scripting spec §9.3): changes made the way the game makes them, by calling its own scripts
-- (spec §10). A helper's writes are this base mod's, so a mod that uses one lists none of them under [lua] writes; the
-- trace names the mod whose handler called the helper. A helper that calls a script runs in a handler the interpreter
-- invoked (a hook, a watch or an event), not in init.lua, ome.session.start or the console.

local g = maid.names.g
local stocks = maid.names.table("skill_stocks")

local base = {}

local function whole(value, what, low, high)
    if type(value) ~= "number" or value ~= math.floor(value) or value < low or value > high then
        error(string.format("bad argument %s (an integer from %d to %d expected, got %s)", what, low, high,
                            tostring(value)), 3)
    end
    return value
end

---Give the party `count` of skill `skill`, as the game does: ADDMEDAL adds the count to skill_stocks, kept at 99 at
---most, or at 1 for a skill a character holds once (skill_unique_flags). Unless the board or the new game's carry-over
---is running (skill_grant_stock_only), it marks the skill obtained (skill_obtained_flags), shows it in the skill book
---(skill_book_entries, in the save and the shared profile) unless a debug run or the extras room is on, and a skill
---that names a linked character (skill_characters with character_link_kinds set: the summons and 竜化) has that
---character join the party, the first time at the higher of its base level and its linked character's level. The
---argument cells ADDMEDAL reads are put back as they were.
---@param skill integer a skill id, 1 to 3999
---@param count? integer how many, 1 to 99; 1 when nil
---@return integer stock the stock of `skill` after the grant
function base.give_skill(skill, count)
    whole(skill, "#1 to 'give_skill'", 1, 3999)
    count = whole(count == nil and 1 or count, "#2 to 'give_skill'", 1, 99)
    local skill_before, count_before = g.current_skill, g.skill_count_change
    g.current_skill, g.skill_count_change = skill, count
    local ok, err = pcall(maid.vm.call, "ADDMEDAL")
    g.current_skill, g.skill_count_change = skill_before, count_before
    if not ok then error(err, 0) end
    return stocks[skill]
end

return base
