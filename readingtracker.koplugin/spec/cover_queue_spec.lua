local CoverQueue = require("readingtracker.cover_queue")

-- A stand-in for the subprocesses that fetch covers on the device: each started fetch waits until
-- the spec finishes it, so a spec can say which cover came back when.
local function fake_runner()
  local runner = { started = {}, cancelled = {}, running = {} }

  function runner.start(index)
    table.insert(runner.started, index)
    local handle = { index = index }
    runner.running[index] = handle
    return handle
  end

  function runner.poll(handle)
    if handle.done then
      return true, handle.bytes
    end
    return false
  end

  function runner.cancel(handle)
    table.insert(runner.cancelled, handle.index)
    runner.running[handle.index] = nil
  end

  function runner.finish(index, bytes)
    local handle = runner.running[index]
    handle.done, handle.bytes = true, bytes
    runner.running[index] = nil
  end

  return runner
end

local function items(count, without_cover)
  local list = {}
  for index = 1, count do
    list[index] = { id = "book-" .. index, cover = (index ~= without_cover) and function() end or nil }
  end
  return list
end

local function queue_for(list, runner, limit)
  return CoverQueue.new({ items = list, start = runner.start, poll = runner.poll, cancel = runner.cancel, limit = limit or 3 })
end

describe("fetching a page's covers", function()
  it("starts no more fetches at once than its limit, and the next as each one comes back", function()
    local runner = fake_runner()
    local queue = queue_for(items(5), runner, 3)

    queue:want(1, 5)
    queue:tick()
    assert.are.same({ 1, 2, 3 }, runner.started)

    runner.finish(2, "two")
    queue:tick()
    assert.are.same({ 1, 2, 3, 4 }, runner.started)
  end)

  it("hands back each cover as it arrives, once", function()
    local runner = fake_runner()
    local queue = queue_for(items(3), runner)
    queue:want(1, 3)
    queue:tick()

    runner.finish(3, "three")
    runner.finish(1, "one")
    local arrived = queue:tick()

    table.sort(arrived)
    assert.are.same({ 1, 3 }, arrived)
    assert.are.equal("one", queue:cover(1))
    assert.are.equal("three", queue:cover(3))
    assert.is_nil(queue:cover(2))
    assert.are.same({}, queue:tick())
  end)

  it("takes a fetch that came back with nothing as no cover, and does not try it again", function()
    local runner = fake_runner()
    local queue = queue_for(items(1), runner)
    queue:want(1, 1)
    queue:tick()

    runner.finish(1, nil)
    queue:tick()
    queue:want(1, 1)
    queue:tick()

    assert.is_false(queue:cover(1))
    assert.are.same({ 1 }, runner.started)
  end)

  it("fetches nothing for a book with no cover", function()
    local runner = fake_runner()
    local queue = queue_for(items(2, 1), runner)

    queue:want(1, 2)
    queue:tick()

    assert.are.same({ 2 }, runner.started)
    assert.is_false(queue:cover(1))
  end)

  it("takes a fetch that could not be started as no cover, and goes on with the rest", function()
    local runner = fake_runner()
    local start = runner.start
    runner.start = function(index)
      if index == 1 then return nil end
      return start(index)
    end
    local queue = queue_for(items(2), runner)

    queue:want(1, 2)
    queue:tick()

    assert.is_false(queue:cover(1))
    assert.are.same({ 2 }, runner.started)
  end)

  it("on a turn of the page, stops what the last page still waited for, and fetches the new page's", function()
    local runner = fake_runner()
    local queue = queue_for(items(6), runner)
    queue:want(1, 3)
    queue:tick()
    runner.finish(1, "one")
    queue:tick()

    queue:want(4, 6)
    queue:tick()

    table.sort(runner.cancelled)
    assert.are.same({ 2, 3 }, runner.cancelled)
    assert.are.same({ 1, 2, 3, 4, 5, 6 }, runner.started)
    -- What came back is kept for paging back; what was stopped is fetched again then.
    assert.are.equal("one", queue:cover(1))
    assert.is_nil(queue:cover(2))
  end)

  it("keeps a fetch the new page still wants", function()
    local runner = fake_runner()
    local queue = queue_for(items(4), runner, 2)
    queue:want(1, 2)
    queue:tick()

    queue:want(2, 3)
    queue:tick()

    assert.are.same({ 1 }, runner.cancelled)
    assert.are.same({ 1, 2, 3 }, runner.started)
  end)

  it("says whether it is still waiting, and stops everything when the list closes", function()
    local runner = fake_runner()
    local queue = queue_for(items(2), runner)
    queue:want(1, 2)
    queue:tick()
    assert.is_true(queue:busy())

    queue:stop()

    table.sort(runner.cancelled)
    assert.are.same({ 1, 2 }, runner.cancelled)
    assert.is_false(queue:busy())
  end)

  it("is not busy once every wanted cover is in", function()
    local runner = fake_runner()
    local queue = queue_for(items(1), runner)
    queue:want(1, 1)
    queue:tick()

    runner.finish(1, "one")
    queue:tick()

    assert.is_false(queue:busy())
  end)
end)
