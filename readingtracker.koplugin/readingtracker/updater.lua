-- Keeping the plugin up to date over wifi: asks GitHub for the repository's releases, picks the
-- newest plugin release, and offers it when it is newer than the one installed. The reader says
-- whether — update now, later, or skip that version — and readingtracker/installer.lua puts it
-- in place, keeping the reader's config file.
--
-- Checked when the reader asks, from the menu, and on its own at most once a day when the
-- device is already online: the plugin never turns wifi on by itself. A check of its own says
-- nothing unless there is something new; one the reader asked for always answers.
--
-- env provides, besides what installer.lua lists (fetch among them):
--   version                     the running version, from _meta.lua at KOReader's start, or nil
--   config                      { update_repo = "owner/name" }, optional
--   clock(), is_online(), read_preference(key), save_preference(key, value), notify(text),
--   prompt(prompt, on_answer)   as for the app (readingtracker/app.lua)
--   tell(text)                  a message that stays until dismissed, for one too long to pass
--   working(text)               a notice that stays up while the update downloads; returns done()
--   ask_restart(text)           KOReader's offer to restart

local json = require("readingtracker.vendor.json")
local Installer = require("readingtracker.installer")

local Updater = {}
Updater.__index = Updater

-- Where releases come from unless the config says otherwise (update_repo = "owner/name").
Updater.DEFAULT_REPO = "N0V0C4IN3/ReadingTracker"

-- The file a plugin release carries; the release workflow attaches it under this name.
Updater.ASSET = "readingtracker.koplugin.zip"

-- Preferences, across documents.
Updater.AUTO = "update_check_automatically"   -- false turns the daily check off; on by default
Updater.LAST_CHECKED = "update_last_checked"  -- os.time() of the last answer from GitHub
Updater.LAST_FAILED = "update_last_failed"    -- os.time() of the last check that got none
Updater.SKIPPED = "update_skipped_version"    -- a version the reader said not to offer again
Updater.INSTALLED = "update_installed"        -- a version installed and waiting for a restart
Updater.INSTALLED_FROM = "update_installed_from" -- the version that was running when it was
Updater.BETAS = "update_offer_betas"           -- true offers betas too; off by default

Updater.CHECK_EVERY = 24 * 60 * 60
-- After a check that got no answer — a captive portal, wifi up before DNS — wait this long
-- before the next, so every reconnection does not hold the screen for the timeouts again.
Updater.RETRY_AFTER = 60 * 60

function Updater.new(env)
  local repo = (env.config and env.config.update_repo) or Updater.DEFAULT_REPO
  return setmetatable({ env = env, repo = repo, installer = Installer.new(env, repo) }, Updater)
end

-- "plugin-v0.3.0" or "0.3.0" as { 0, 3, 0 }; nil for anything that is not a version.
-- A beta — the next release's number, "-beta", then what tells one beta from another, as
-- "0.4.0-beta.294" (README.md, Updating) — carries those after the dash as pre:
-- { 0, 4, 0, pre = { "beta", 294 } }.
function Updater.parse_version(text)
  if type(text) ~= "string" then
    return nil
  end
  local bare = text:gsub("^plugin%-v", "")
  local core, dash, pre = bare:match("^(%d[%d%.]*)(%-?)(.*)$")
  if not core or core:sub(-1) == "." or core:find("..", 1, true) or (dash == "") ~= (pre == "") then
    return nil
  end
  local parts = {}
  for part in core:gmatch("%d+") do
    table.insert(parts, tonumber(part))
  end

  if dash ~= "" then
    if pre:sub(1, 1) == "." or pre:sub(-1) == "." or pre:find("..", 1, true) or not pre:match("^[%w%.]+$") then
      return nil
    end
    parts.pre = {}
    for identifier in pre:gmatch("[^%.]+") do
      table.insert(parts.pre, identifier:match("^%d+$") and tonumber(identifier) or identifier)
    end
  end
  return parts
end

-- Whether version a is later than b, both as parse_version gives them; missing parts are 0. A
-- release is later than any beta of it. Two betas of one release are neither: a beta's number
-- carries the ticket it tests, not when it was built, so betas go by when they were published.
function Updater.newer(a, b)
  for index = 1, math.max(#a, #b) do
    local x, y = a[index] or 0, b[index] or 0
    if x ~= y then
      return x > y
    end
  end
  return b.pre ~= nil and a.pre == nil
end

-- A version's release numbers alone: 0.4.0-beta.294 is a beta of 0.4.0.
local function release_of(parts)
  local numbers = {}
  for index, number in ipairs(parts) do
    numbers[index] = number
  end
  return numbers
end

-- The release in GitHub's list to offer: a plugin-v tag, not a draft, with the plugin's zip
-- attached from this repository's releases. The newest release by number; and for a reader who
-- asked for betas, the beta published last, when it is for a later version than that release.
--
-- Betas go by when they were published, not by number: a beta's number carries the ticket it
-- tests (0.4.0-beta.294), so the highest number is the highest ticket, not the latest build.
function Updater.latest(releases, repo, betas)
  local newest, last_beta
  for _, release in ipairs(releases) do
    local version = type(release.tag_name) == "string"
      and release.tag_name:match("^plugin%-v") and Updater.parse_version(release.tag_name)
    local asset
    for _, attached in ipairs(release.assets or {}) do
      if attached.name == Updater.ASSET and Installer.from_release(attached.browser_download_url, repo) then
        asset = attached.browser_download_url
      end
    end
    if version and asset and not release.draft then
      local found = {
        parts = version,
        version = release.tag_name:gsub("^plugin%-v", ""),
        url = asset,
        page = release.html_url,
        published = tostring(release.published_at or ""),
      }
      -- A beta is a beta by its version too, whatever GitHub's pre-release flag says, so one
      -- published as a full release by mistake still goes only to readers who asked for betas.
      if not release.prerelease and not version.pre then
        if not newest or Updater.newer(version, newest.parts) then
          newest = found
        end
      elseif betas and (not last_beta or found.published > last_beta.published) then
        last_beta = found
      end
    end
  end

  if last_beta and (not newest or Updater.newer(last_beta.parts, newest.parts)) then
    return last_beta
  end
  return newest
end

-- Whether the release latest gives should be offered to a device running `running` (its
-- version as text; installed, as parse_version reads it). Unless both are betas, when it is
-- newer. A beta to a device on a beta, when it is another beta (latest gives the one published
-- last) and not for an older release.
function Updater.worth_offering(latest, running, installed)
  if not (latest.parts.pre and installed.pre) then
    return Updater.newer(latest.parts, installed)
  end
  return latest.version ~= running and not Updater.newer(release_of(installed), release_of(latest.parts))
end

-- The version installed and waiting for KOReader to restart, or nil once it is not: waiting
-- exactly while the version that installed it is still the one running. Any restart, or a
-- plugin copied over by hand, ends the wait. A preference, not a field: the file manager and the
-- reader each have their own plugin.
function Updater:pending()
  local env = self.env
  local installed = env:read_preference(Updater.INSTALLED)
  if not installed or installed == env.version then
    return nil
  end
  local from = env:read_preference(Updater.INSTALLED_FROM)
  if from then
    return from == env.version and installed or nil
  end
  -- Installed by a plugin before 0.3.3, which did not say what it ran: newer than the one
  -- running is still waiting.
  local parts, running = Updater.parse_version(installed), Updater.parse_version(env.version)
  if parts and running and Updater.newer(parts, running) then
    return installed
  end
  return nil
end

function Updater:automatic()
  return self.env:read_preference(Updater.AUTO) ~= false
end

function Updater:set_automatic(on)
  self.env:save_preference(Updater.AUTO, on and true or false)
end

-- Whether betas are offered as well as releases: off unless the reader turns it on, for trying a
-- change on the device before it is released.
function Updater:betas()
  return self.env:read_preference(Updater.BETAS) == true
end

function Updater:set_betas(on)
  self.env:save_preference(Updater.BETAS, on and true or false)
end

-- What asking GitHub found, one of:
--   { kind = "offline" }
--   { kind = "unknown" }                 the installed version could not be read
--   { kind = "failed", problem = text }
--   { kind = "current" }
--   { kind = "available", latest = { version, url, page, parts } }
function Updater:look()
  local env = self.env
  local installed = Updater.parse_version(env.version)
  if not installed then
    return { kind = "unknown" }
  end
  if not env:is_online() then
    return { kind = "offline" }
  end

  local releases, problem = self:releases()
  if not releases then
    env:save_preference(Updater.LAST_FAILED, env:clock())
    return { kind = "failed", problem = problem }
  end
  env:save_preference(Updater.LAST_CHECKED, env:clock())

  local latest = Updater.latest(releases, self.repo, self:betas())
  if latest and Updater.worth_offering(latest, env.version, installed) then
    return { kind = "available", latest = latest }
  end
  return { kind = "current" }
end

-- From the menu: every outcome is said, and a skipped version is offered again, since they asked.
function Updater:check()
  local env = self.env
  local pending = self:pending()
  if pending then
    env:ask_restart("ReadingTracker " .. pending .. " is installed. Restart KOReader to use it.")
    return
  end

  local found = self:look()
  if found.kind == "available" then
    self:offer(found.latest)
  elseif found.kind == "current" then
    env:notify("ReadingTracker " .. env.version .. " is the latest version")
  elseif found.kind == "offline" then
    env:notify("Connect to wifi to check for updates")
  elseif found.kind == "failed" then
    env:tell(found.problem)
  else
    env:tell("This copy of ReadingTracker does not say its version, so it cannot update itself."
      .. " Install the latest release by hand from https://github.com/" .. self.repo .. "/releases")
  end
end

-- When the device comes online: at most once a day, an hour after a check that got no answer,
-- and quiet unless there is a version the reader has not already turned down.
function Updater:onNetworkConnected()
  local env = self.env
  if not self:automatic() or self:pending() then
    return
  end
  local now = env:clock()
  local checked = tonumber(env:read_preference(Updater.LAST_CHECKED))
  local failed = tonumber(env:read_preference(Updater.LAST_FAILED))
  if (checked and now - checked < Updater.CHECK_EVERY) or (failed and now - failed < Updater.RETRY_AFTER) then
    return
  end

  local found = self:look()
  if found.kind == "available" and env:read_preference(Updater.SKIPPED) ~= found.latest.version then
    self:offer(found.latest)
  end
end

function Updater:offer(latest)
  local env = self.env
  env:prompt({
    text = "ReadingTracker " .. latest.version .. " is available — you have " .. env.version .. ". Update now?",
    choices = {
      { id = "update", label = "Update now" },
      { id = "later", label = "Later" },
      { id = "skip", label = "Skip this version" },
    },
  }, function(choice)
    if choice == "skip" then
      env:save_preference(Updater.SKIPPED, latest.version)
    elseif choice == "update" then
      self:install(latest)
    end
  end)
end

function Updater:install(latest)
  local env = self.env
  local done = env:working("Downloading ReadingTracker " .. latest.version .. "…")
  -- Whatever goes wrong inside, the notice comes down and the reader hears why.
  local ran, ok, reason, stranded = pcall(self.installer.install, self.installer, latest.url)
  done()
  if not ran then
    ok, reason = nil, tostring(ok)
  end

  if ok then
    env:save_preference(Updater.INSTALLED, latest.version)
    env:save_preference(Updater.INSTALLED_FROM, env.version)
    env:ask_restart("ReadingTracker " .. latest.version .. " is installed. Restart KOReader to use it.")
  elseif stranded then
    env:tell("The update could not be installed (" .. tostring(reason) .. "), and the plugin could not"
      .. " be put back. It is at " .. stranded .. ": rename it to readingtracker.koplugin, or install "
      .. latest.version .. " by hand from " .. tostring(latest.page))
  else
    env:tell("The update could not be installed (" .. tostring(reason)
      .. "). The plugin is as it was; it can be installed by hand from " .. tostring(latest.page))
  end
end

-- GitHub's list of releases, or nil and what to tell the reader.
function Updater:releases()
  local env = self.env
  local status, response = env:fetch("https://api.github.com/repos/" .. self.repo .. "/releases?per_page=100", {
    headers = { ["Accept"] = "application/vnd.github+json" },
  })

  if status == nil then
    return nil, "GitHub could not be reached just now (" .. tostring(response) .. ")"
  end
  if status ~= 200 then
    return nil, "GitHub did not answer the update check (" .. tostring(status) .. ")"
  end

  local ok, decoded = pcall(json.decode, response and response.body or "")
  if not ok or type(decoded) ~= "table" then
    return nil, "GitHub's answer to the update check could not be read"
  end
  return decoded
end

return Updater
