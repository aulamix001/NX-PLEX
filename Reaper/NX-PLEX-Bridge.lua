-- Load and run this action in REAPER to connect the NX-PLEX app.
local appdata = os.getenv("LOCALAPPDATA")
if not appdata then return end

local folder = appdata .. "\\NX-PLEX\\REAPER"
reaper.RecursiveCreateDirectory(folder, 0)
local section = "NX-PLEX"
local _, _, section_id, command_id = reaper.get_action_context()
if reaper.HasExtState(section, "active") then return end
reaper.SetExtState(section, "active", "1", false)
reaper.SetToggleCommandState(section_id, command_id, 1)
reaper.RefreshToolbar2(section_id, command_id)

local heartbeat = folder .. "\\heartbeat"
reaper.atexit(function()
  os.remove(heartbeat)
  os.remove(folder .. "\\track")
  reaper.DeleteExtState(section, "active", false)
  reaper.SetToggleCommandState(section_id, command_id, 0)
  reaper.RefreshToolbar2(section_id, command_id)
end)

local function write_file(path, text)
  local file = io.open(path .. ".tmp", "w")
  if not file then return end
  local wrote = file:write(text)
  local closed = file:close()
  if wrote and closed then
    os.remove(path)
    os.rename(path .. ".tmp", path)
  end
end

local catalog = {}
local previous_catalog
local function add_chains(lines, names)
  local root = reaper.GetResourcePath() .. "\\FXChains"
  local function visit(directory, relative, depth)
    reaper.EnumerateFiles(directory, -1)
    for index = 0, math.huge do
      local file = reaper.EnumerateFiles(directory, index)
      if not file then break end
      if file:lower():match("%.rfxchain$") and not file:find("[\r\n]") then
        local name = "FXCHAIN: " .. relative .. file
        if not names[name] then
          names[name] = true
          lines[#lines + 1] = name
        end
      end
    end
    if depth <= 0 then return end
    reaper.EnumerateSubdirectories(directory, -1)
    local children = {}
    for index = 0, math.huge do
      local child = reaper.EnumerateSubdirectories(directory, index)
      if not child then break end
      if child ~= "." and child ~= ".." and not child:find("[\r\n]") then
        children[#children + 1] = child
      end
    end
    for _, child in ipairs(children) do
      visit(directory .. "\\" .. child, relative .. child .. "\\", depth - 1)
    end
  end
  visit(root, "", 6)
end

local function refresh_catalog()
  local lines = {}
  local names = {}
  for index = 0, math.huge do
    local found, name = reaper.EnumInstalledFX(index)
    if not found then break end
    if not names[name] and not name:find("[\r\n]") then
      names[name] = true
      lines[#lines + 1] = name
    end
  end
  add_chains(lines, names)
  table.sort(lines)
  catalog = names
  local contents = table.concat(lines, "\n")
  if contents ~= previous_catalog or not reaper.file_exists(folder .. "\\catalog") then
    write_file(folder .. "\\catalog", contents)
    previous_catalog = contents
  end
end

local function insert_fx(requested)
  local count = reaper.CountSelectedTracks(0)
  if count == 0 then return "no_track" end
  if count > 1 then return "multiple_tracks" end
  local track = reaper.GetSelectedTrack(0, 0)

  local name = requested
  if not name or name == "" then
    for candidate in pairs(catalog) do
      if candidate == "VST3: NX-PLEX" or candidate:match("^VST3: NX%-PLEX %(") then
        name = candidate
        break
      end
    end
  end
  if not name or not catalog[name] then return "not_found" end

  local chain = name:match("^FXCHAIN: (.+)$")
  local fx = reaper.TrackFX_AddByName(track, chain and ("FXCHAIN:" .. chain) or name, false, -1)
  if fx < 0 then return "insert_failed" end
  reaper.TrackFX_Show(track, fx, chain and 1 or 3)
  return "inserted"
end

local last_poll = -1
local last_heartbeat = 0
local last_catalog = -math.huge
local previous_track
local function refresh_track()
  local count = reaper.CountSelectedTracks(0)
  local state = ""
  if count > 1 then
    state = "Selecione uma única pista para inserir um efeito."
  elseif count == 1 then
    local track = reaper.GetSelectedTrack(0, 0)
    local _, name = reaper.GetTrackName(track)
    state = "Pista selecionada: " .. (name or "")
  end
  if state ~= previous_track then
    write_file(folder .. "\\track", state)
    previous_track = state
  end
end
local function poll()
  local now = reaper.time_precise()
  if now - last_poll >= 0.15 then
    last_poll = now
    refresh_track()
    if now - last_heartbeat >= 1 then
      last_heartbeat = now
      write_file(heartbeat, tostring(os.time()))
    end

    if now - last_catalog >= 10 then
      last_catalog = now
      refresh_catalog()
    end

    reaper.EnumerateFiles(folder, -1)
    local requests = {}
    local index = 0
    while true do
      local name = reaper.EnumerateFiles(folder, index)
      if not name then break end
      if name:match("^[0-9a-f]+%.request$") then
        requests[#requests + 1] = name
      end
      index = index + 1
    end

    for _, name in ipairs(requests) do
      local path = folder .. "\\" .. name
      local file = io.open(path, "r")
      if file then
        local timestamp = tonumber(file:read("*l"))
        local requested = file:read("*l")
        file:close()
        if os.remove(path) and timestamp and math.abs(os.time() - timestamp) <= 5 then
          local ok, result = pcall(insert_fx, requested)
          write_file(path:gsub("%.request$", ".response"), ok and result or "insert_failed")
        end
      end
    end
  end
  reaper.defer(poll)
end

poll()
