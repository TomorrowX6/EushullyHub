-- Every event rhapsody-base raises, with its fields, in the order raised. The driver's console reads the list:
--   lua mod=example.rhapsody-event-log return table.concat(seen, "; ")
-- At each rhapsody.data.ready it also gives the party one 薙ぎ払い (skill 901) through the base mod's helper, which runs
-- the game's own ADDMEDAL, and logs the stock it returns.
local game = require("rhapsody-base")

local FIELDS = {
  ["rhapsody.data.layered"] = {},
  ["rhapsody.data.ready"] = {},
  ["rhapsody.stage.loaded"] = {"stage", "map", "deployment"},
  ["rhapsody.stage.close"] = {"stage", "result", "turn"},
}

seen = {}

function on_event(event)
  local parts = { event.event }
  for _, name in ipairs(FIELDS[event.event] or {}) do
    parts[#parts + 1] = name .. "=" .. tostring(event[name])
  end
  if event.event == "rhapsody.data.ready" then
    parts[#parts + 1] = "skill901=" .. tostring(game.give_skill(901))
  end
  local line = table.concat(parts, " ")
  seen[#seen + 1] = line
  maid.log.info(line)
end
