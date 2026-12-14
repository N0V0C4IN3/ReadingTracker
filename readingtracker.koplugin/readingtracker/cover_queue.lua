-- Which covers the "Which book is this?" list fetches, and when: the page on screen's, a few at a
-- time, each handed back as it arrives. The list never waits on it: it shows the page at once and
-- asks, on a timer, what has come in.
--
-- How a cover is fetched is not decided here: start(index) begins fetching item index's cover
-- (on the device, in a subprocess) and returns a handle, or nil when it could not be started;
-- poll(handle) says whether it is done and, if so, the bytes or nil; cancel(handle) stops it.
--
-- What it knows of each cover: the bytes once in, false when there is none (the book has no
-- cover, or the fetch came back empty or could not start), nil while not yet known.

local CoverQueue = {}
CoverQueue.__index = CoverQueue

CoverQueue.DEFAULT_LIMIT = 3

-- options = { items, start, poll, cancel, limit }
function CoverQueue.new(options)
  return setmetatable({
    items = options.items,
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
  local wanted, keep = {}, {}
  for index = first, last do
    table.insert(wanted, index)
    keep[index] = true
  end
  for index, handle in pairs(self.running) do
    if not keep[index] then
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

  for _, index in ipairs(self.wanted) do
    if self:count_running() >= self.limit then
      break
    end
    if self.covers[index] == nil and not self.running[index] then
      local item = self.items[index]
      local handle = item and item.cover and self.start(index)
      if handle then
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

-- Whether a cover of the page on screen is still being fetched or waits its turn.
function CoverQueue:busy()
  if next(self.running) then
    return true
  end
  for _, index in ipairs(self.wanted) do
    local item = self.items[index]
    if self.covers[index] == nil and item and item.cover then
      return true
    end
  end
  return false
end

-- Stops every fetch: the list has closed.
function CoverQueue:stop()
  for index, handle in pairs(self.running) do
    self.cancel(handle)
    self.running[index] = nil
  end
  self.wanted = {}
end

function CoverQueue:count_running()
  local count = 0
  for _ in pairs(self.running) do
    count = count + 1
  end
  return count
end

return CoverQueue
