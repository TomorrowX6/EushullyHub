-- Every event sankai-base raises, with its fields, in the order raised. The driver's console reads the list:
--   lua mod=example.sankai-event-log return table.concat(seen, "; ")
-- At each sankai.battle.close it also gives the first side's force one 水神の鉾 (item 101) through the base mod's
-- helper, which runs the game's own ADDITEM, and logs the stock it returns.
local game = require("sankai-base")

local FIELDS = {
  ["sankai.data.layered"] = {},
  ["sankai.data.ready"] = {},
  ["sankai.world.loaded"] = {"world"},
  ["sankai.field.loaded"] = {"field"},
  ["sankai.battle.close"] = {"winner", "mode", "field", "first_force", "second_force"},
  ["sankai.experience.award"] = {"legion", "slot", "class", "level", "experience", "amount"},
}

seen = {}

function on_event(event)
  local parts = { event.event }
  for _, name in ipairs(FIELDS[event.event] or {}) do
    parts[#parts + 1] = name .. "=" .. tostring(event[name])
  end
  if event.event == "sankai.battle.close" then
    parts[#parts + 1] = "item101=" .. tostring(game.give_item(101, 1, event.first_force))
  end
  local line = table.concat(parts, " ")
  seen[#seen + 1] = line
  maid.log.info(line)
end
