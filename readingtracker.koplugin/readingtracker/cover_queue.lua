-- Which covers the "Which book is this?" list fetches, and when: the page on screen's, a few at a
-- time, each handed back as it arrives. The list never waits on it: it shows the page at once and
-- asks, on a timer, what has come in.
--
-- How a cover is fetched is not decided here: start(index) begins fetching the cover of the
-- list's book at index (on the device, in a subprocess) and returns a handle, or nil when there
-- is nothing to fetch or it could not be started; poll(handle) says whether it is done and, if
-- so, the bytes or nil; cancel(handle) stops it.
--
-- What it knows of each cover: the bytes once in, false when there is none (nothing to fetch,
-- or the fetch came back empty), nil while not yet known.

local CoverQueue = {}
CoverQueue.__index = CoverQueue

CoverQueue.DEFAULT_LIMIT = 3

-- options = { start, poll, cancel, limit }
function CoverQueue.new(options)
  return setmetatable({
    start = options.start,
    poll = options.poll,
    cancel = options.cancel,
    limit = options.limit or CoverQueue.DEFAULT_LIMIT,
    covers = {},     -- index -> bytes | false
    running = {},    -- index -> handle
    wanted = {},     -- indices of the page on screen, in order
  }, CoverQueue)
end

-- The page on screen is items first..last. Fetches for covers it does not show are stopped;
-- what already came back is kept, for paging back.
function CoverQueue:want(first, last)
  local wanted = {}
  for index = first, last do
    table.insert(wanted, index)
  end
  for index, handle in pairs(self.running) do
    if index < first or index > last then
      self.cancel(handle)
      self.running[index] = nil
    end
  end
  self.wanted = wanted
end

-- Collects what has come back and starts what the page still lacks, up to the limit. Returns
-- the indices whose cover came in since the last tick.
function CoverQueue:tick()
  local arrived = {}
  for index, handle in pairs(self.running) do
    local done, bytes = self.poll(handle)
    if done then
      self.running[index] = nil
      if bytes and bytes ~= "" then
        self.covers[index] = bytes
        table.insert(arrived, index)
      else
        self.covers[index] = false
      end
    end
  end

  local running = 0
  for _ in pairs(self.running) do
    running = running + 1
  end
  for _, index in ipairs(self.wanted) do
    if running >= self.limit then
      break
    end
    if self.covers[index] == nil and not self.running[index] then
      local handle = self.start(index)
      if handle then
        running = running + 1
        self.running[index] = handle
      else
        self.covers[index] = false
      end
    end
  end

  return arrived
end

-- The cover's bytes, false when there is none, nil while not known yet.
function CoverQueue:cover(index)
  return self.covers[index]
end

-- Whether a cover of the page on screen is still on its way. After a tick, a cover the page
-- lacks is either being fetched or waits for one that is, so the fetches running say it all.
function CoverQueue:busy()
  return next(self.running) ~= nil
end

-- Stops every fetch: the list has closed.
function CoverQueue:stop()
  self:want(1, 0)
end

return CoverQueue
