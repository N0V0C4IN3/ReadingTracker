-- The "Which book is this?" list, with each candidate's cover beside its title, so the right
-- edition can be told at a glance. KOReader's own Menu draws text only, hence this.
--
-- One page of rows at a time, drawn at once: a row whose cover is not in yet shows a plain
-- placeholder the same size, and can be picked all the same. The page's covers are fetched in
-- the background, a few subprocesses at a time, read back through pipes the way KOReader's
-- Trapper reads its own, so tapping, paging and closing never wait on the network. Covers that
-- arrive together are drawn together, each in its own spot; readingtracker/cover_queue.lua
-- decides what is fetched when, and keeps what came back for paging back.
--
-- KOReader only: drawn by main.lua's env:pick, never loaded by the specs.

local Blitbuffer = require("ffi/blitbuffer")
local ButtonTable = require("ui/widget/buttontable")
local CenterContainer = require("ui/widget/container/centercontainer")
local Device = require("device")
local FocusManager = require("ui/widget/focusmanager")
local Font = require("ui/font")
local FrameContainer = require("ui/widget/container/framecontainer")
local Geom = require("ui/geometry")
local GestureRange = require("ui/gesturerange")
local HorizontalGroup = require("ui/widget/horizontalgroup")
local HorizontalSpan = require("ui/widget/horizontalspan")
local ImageWidget = require("ui/widget/imagewidget")
local InputContainer = require("ui/widget/container/inputcontainer")
local LineWidget = require("ui/widget/linewidget")
local RenderImage = require("ui/renderimage")
local Size = require("ui/size")
local TextBoxWidget = require("ui/widget/textboxwidget")
local TitleBar = require("ui/widget/titlebar")
local UIManager = require("ui/uimanager")
local VerticalGroup = require("ui/widget/verticalgroup")
local WidgetContainer = require("ui/widget/container/widgetcontainer")
local ffiutil = require("ffi/util")
local logger = require("logger")
local CoverQueue = require("readingtracker.cover_queue")
local Screen = Device.screen

-- How often the list looks for covers that have come in, while any are on their way.
local POLL_SECONDS = 0.3

local CoverList = {}

-- Image bytes drawn into a widget of exactly w × h, the cover fitted inside it; nil when the
-- bytes are not an image KOReader can draw.
function CoverList.thumbnail(bytes, w, h)
  if not bytes then
    return nil
  end
  local ok, image = pcall(RenderImage.renderImageData, RenderImage, bytes, #bytes, false)
  if not ok or not image then
    logger.warn("readingtracker: a cover could not be drawn", ok and "" or image)
    return nil
  end
  return CenterContainer:new {
    dimen = Geom:new { w = w, h = h },
    ImageWidget:new { image = image, image_disposable = true, width = w, height = h, scale_factor = 0 },
  }
end

-- Where a cover would be, when there is none to show: a grey box the cover's size. A
-- FrameContainer is sized by what it holds, so it holds an empty box of the size wanted.
function CoverList.placeholder(w, h)
  local border = Size.border.thin
  return FrameContainer:new {
    padding = 0,
    margin = 0,
    bordersize = border,
    color = Blitbuffer.COLOR_GRAY,
    background = Blitbuffer.COLOR_LIGHT_GRAY,
    WidgetContainer:new { dimen = Geom:new { w = w - 2 * border, h = h - 2 * border } },
  }
end

-- Where a row's cover goes: a fixed size, its content swapped when the cover comes in, and the
-- place it was last drawn kept, so only that spot is refreshed.
local Slot = WidgetContainer:extend {}

function Slot:paintTo(bb, x, y)
  self.region = Geom:new { x = x, y = y, w = self.dimen.w, h = self.dimen.h }
  self[1]:paintTo(bb, x, y)
end

function Slot:show(widget)
  if self[1] then
    self[1]:free()
  end
  self[1] = widget
end

-- Fetches one item's cover in a subprocess, the bytes coming back through a pipe; nil when the
-- book has no cover, or the subprocess could not be started.
local function start_fetch(items, index)
  if not items[index].cover then
    return nil
  end
  local ok, pid, fd = pcall(ffiutil.runInSubProcess, function(_, write_fd)
    local fetched, bytes = pcall(items[index].cover)
    ffiutil.writeToFD(write_fd, (fetched and type(bytes) == "string") and bytes or "", true)
  end, true)
  if not ok or not pid then
    logger.warn("readingtracker: a cover fetch could not be started", ok and fd or pid)
    return nil
  end
  return { pid = pid, fd = fd }
end

-- Done, and the bytes, once the subprocess has written them all; not done while it is fetching.
local function poll_fetch(handle)
  local done = ffiutil.isSubProcessDone(handle.pid)
  -- A size that cannot be told (nil) may be read, as Trapper reads it.
  if not done and ffiutil.getNonBlockingReadSize(handle.fd) == 0 then
    return false
  end
  -- Something is written, or the subprocess is gone: what is left comes at once, to the end.
  local bytes = ffiutil.readAllFromFD(handle.fd)
  if not done then
    ffiutil.isSubProcessDone(handle.pid, true)
  end
  return true, bytes
end

-- Stops a fetch without waiting for it, as Trapper stops its own: the subprocess is killed, and
-- collected (its pipe drained and closed) a little later, however long it takes to go.
local function cancel_fetch(handle)
  ffiutil.terminateSubProcess(handle.pid)
  local collect
  collect = function()
    if not poll_fetch(handle) then
      UIManager:scheduleIn(1, collect)
    end
  end
  collect()
end

-- One candidate: its cover, title and detail; tapped (or pressed, when focused) to pick it.
local Row = InputContainer:extend {
  item = nil,
  cover = nil,      -- the cover's widget, thumbnail or placeholder
  width = nil,
  height = nil,
  on_select = nil,
}

function Row:init()
  self.dimen = Geom:new { w = self.width, h = self.height }
  local padding = Size.padding.large
  local text_width = self.width - self.cover:getSize().w - 3 * padding

  local text = VerticalGroup:new { align = "left" }
  table.insert(text, TextBoxWidget:new {
    text = self.item.text,
    face = Font:getFace("smallinfofont"),
    bold = true,
    width = text_width,
    height = math.floor((self.height - 2 * padding) * 0.6),
    height_overflow_show_ellipsis = true,
  })
  if self.item.detail and self.item.detail ~= "" then
    table.insert(text, TextBoxWidget:new {
      text = self.item.detail,
      face = Font:getFace("x_smallinfofont"),
      width = text_width,
      height = math.floor((self.height - 2 * padding) * 0.4),
      height_overflow_show_ellipsis = true,
    })
  end

  self[1] = FrameContainer:new {
    width = self.width,
    height = self.height,
    padding = padding,
    padding_right = 0,
    bordersize = 0,
    background = Blitbuffer.COLOR_WHITE,
    HorizontalGroup:new {
      align = "center",
      self.cover,
      HorizontalSpan:new { width = padding },
      text,
    },
  }

  self.ges_events = {
    TapSelect = { GestureRange:new { ges = "tap", range = function() return self.dimen end } },
  }
end

function Row:onTapSelect()
  self.on_select(self.item)
  return true
end

function Row:onFocus()
  self[1].invert = true
  return true
end

function Row:onUnfocus()
  self[1].invert = false
  return true
end

local Widget = FocusManager:extend {
  title = nil,
  items = nil,
  on_pick = nil,     -- on_pick(item_id) when a row is picked
  on_close = nil,    -- on_close() when closed without picking
}

function Widget:init()
  self.dimen = Geom:new { x = 0, y = 0, w = Screen:getWidth(), h = Screen:getHeight() }
  local items = self.items
  self.queue = CoverQueue.new {
    items = items,
    start = function(index) return start_fetch(items, index) end,
    poll = poll_fetch,
    cancel = cancel_fetch,
  }
  self.on_timer = function() self:collectCovers() end
  -- Covers are pictures: on a device that dithers, they are refreshed dithered.
  self.dithered = true
  self.page = 1
  self.picked = false

  self.title_bar = TitleBar:new {
    width = self.dimen.w,
    fullscreen = true,
    with_bottom_line = true,
    title = self.title,
    close_callback = function() self:onClose() end,
    show_parent = self,
  }

  self.row_height = Screen:scaleBySize(110)
  self.cover_h = self.row_height - 2 * Size.padding.large
  self.cover_w = math.floor(self.cover_h * 2 / 3)

  -- The footer is built once to know its height; its page label is rebuilt with each page.
  self.footer = self:buildFooter()
  local list_height = self.dimen.h - self.title_bar:getSize().h - self.footer:getSize().h
  self.per_page = math.max(1, math.floor(list_height / (self.row_height + Size.line.thin)))
  self.pages = math.max(1, math.ceil(#self.items / self.per_page))
  self.list_height = list_height

  if Device:hasKeys() then
    self.key_events.Close = { { Device.input.group.Back } }
    self.key_events.NextPage = { { Device.input.group.PgFwd } }
    self.key_events.PrevPage = { { Device.input.group.PgBack } }
  end
  if Device:isTouchDevice() then
    self.ges_events.Swipe = { GestureRange:new { ges = "swipe", range = self.dimen } }
  end

  self:buildPage()
end

function Widget:buildFooter()
  return ButtonTable:new {
    width = self.dimen.w - 2 * Size.padding.default,
    show_parent = self,
    buttons = { {
      {
        text = "◁",
        enabled = self.page > 1,
        callback = function() self:onPrevPage() end,
      },
      {
        text = string.format("%d / %d", self.page, self.pages or 1),
        enabled = false,
      },
      {
        text = "▷",
        enabled = self.pages ~= nil and self.page < self.pages,
        callback = function() self:onNextPage() end,
      },
    } },
  }
end

function Widget:pageRange()
  local first = (self.page - 1) * self.per_page + 1
  return first, math.min(first + self.per_page - 1, #self.items)
end

-- Asks for the page's covers and looks again shortly, for as long as any are on their way.
function Widget:askForCovers()
  self.queue:want(self:pageRange())
  self:collectCovers()
end

-- The cover of the book at index, drawn to size, or nil while there is none to draw.
function Widget:coverWidget(index)
  return CoverList.thumbnail(self.queue:cover(index), self.cover_w, self.cover_h)
end

-- Draws whatever covers have come in, each in its own spot, in one refresh.
function Widget:collectCovers()
  UIManager:unschedule(self.on_timer)
  local region
  for _, index in ipairs(self.queue:tick()) do
    local slot = self.slots[index]
    local cover = slot and self:coverWidget(index)
    if cover then
      slot:show(cover)
      if slot.region then
        region = region and region:combine(slot.region) or slot.region
      end
    end
  end
  if region then
    UIManager:setDirty(self, function() return "ui", region, true end)
  end
  if self.queue:busy() then
    UIManager:scheduleIn(POLL_SECONDS, self.on_timer)
  end
end

function Widget:buildPage()
  if self[1] then
    self[1]:free()
  end

  local first, last = self:pageRange()
  local rows = VerticalGroup:new { align = "left" }
  self.layout = {}
  self.slots = {}
  for index = first, last do
    local item = self.items[index]
    local slot = Slot:new { dimen = Geom:new { w = self.cover_w, h = self.cover_h } }
    slot:show(self:coverWidget(index) or CoverList.placeholder(self.cover_w, self.cover_h))
    self.slots[index] = slot
    local row = Row:new {
      item = item,
      cover = slot,
      width = self.dimen.w,
      height = self.row_height,
      on_select = function(picked) self:pick(picked) end,
    }
    table.insert(rows, row)
    table.insert(rows, LineWidget:new {
      background = Blitbuffer.COLOR_LIGHT_GRAY,
      dimen = Geom:new { w = self.dimen.w, h = Size.line.thin },
    })
    table.insert(self.layout, { row })
  end

  self.footer = self:buildFooter()
  self:mergeLayoutInVertical(self.footer)
  self.selected = { x = 1, y = 1 }

  self[1] = FrameContainer:new {
    width = self.dimen.w,
    height = self.dimen.h,
    padding = 0,
    margin = 0,
    bordersize = 0,
    background = Blitbuffer.COLOR_WHITE,
    VerticalGroup:new {
      align = "center",
      self.title_bar,
      -- The rows from the top of their space down, the footer at the foot of the screen.
      FrameContainer:new {
        width = self.dimen.w,
        height = self.list_height,
        padding = 0,
        margin = 0,
        bordersize = 0,
        rows,
      },
      self.footer,
    },
  }
end

function Widget:turnTo(page)
  if page < 1 or page > self.pages or page == self.page then
    return
  end
  self.page = page
  self:buildPage()
  -- Covers are pictures: a full e-ink refresh, so the last page's do not ghost through.
  UIManager:setDirty(self, "flashpartial", nil, true)
  self:askForCovers()
end

function Widget:onNextPage()
  self:turnTo(self.page + 1)
  return true
end

function Widget:onPrevPage()
  self:turnTo(self.page - 1)
  return true
end

function Widget:onSwipe(_, ges)
  local direction = ges and ges.direction
  if direction == "west" then
    return self:onNextPage()
  elseif direction == "east" then
    return self:onPrevPage()
  end
end

function Widget:pick(item)
  self.picked = true
  UIManager:close(self)
  self.on_pick(item.id)
end

function Widget:onClose()
  UIManager:close(self)
  return true
end

function Widget:onCloseWidget()
  UIManager:unschedule(self.on_timer)
  self.queue:stop()
  if self[1] then
    self[1]:free()
  end
  if not self.picked and self.on_close then
    self.on_close()
  end
end

function Widget:onShow()
  UIManager:setDirty(self, "flashpartial", nil, true)
  self:askForCovers()
  return true
end

-- list = { title, items = { { id, text, detail, cover = function() -> bytes | nil end } } }
function CoverList.show(list, on_pick, on_close)
  local widget = Widget:new {
    title = list.title,
    items = list.items,
    on_pick = on_pick,
    on_close = on_close,
  }
  UIManager:show(widget)
  return widget
end

return CoverList
