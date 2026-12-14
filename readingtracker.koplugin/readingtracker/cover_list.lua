-- The "Which book is this?" list, with each candidate's cover beside its title, so the right
-- edition can be told at a glance. KOReader's own Menu draws text only, hence this.
--
-- One page of rows at a time. A page's covers are fetched before the page is drawn, so an
-- e-ink screen redraws once per page, not once per cover as each arrives; covers already
-- fetched are kept for paging back. A row with no cover, or whose cover could not be had,
-- shows a plain placeholder the same size, and can be picked all the same.
--
-- KOReader only: drawn by main.lua's env:pick, never loaded by the specs.

local _ = require("gettext")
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
local InfoMessage = require("ui/widget/infomessage")
local InputContainer = require("ui/widget/container/inputcontainer")
local LineWidget = require("ui/widget/linewidget")
local RenderImage = require("ui/renderimage")
local Size = require("ui/size")
local TextBoxWidget = require("ui/widget/textboxwidget")
local TitleBar = require("ui/widget/titlebar")
local UIManager = require("ui/uimanager")
local VerticalGroup = require("ui/widget/verticalgroup")
local VerticalSpan = require("ui/widget/verticalspan")
local logger = require("logger")
local Screen = Device.screen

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

-- Where a cover would be, when there is none to show.
function CoverList.placeholder(w, h)
  return FrameContainer:new {
    width = w,
    height = h,
    padding = 0,
    margin = 0,
    bordersize = Size.border.thin,
    color = Blitbuffer.COLOR_GRAY,
    background = Blitbuffer.COLOR_LIGHT_GRAY,
    VerticalSpan:new { width = h - 2 * Size.border.thin },
  }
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
  self.covers = {}   -- index -> bytes, or false once tried and none came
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

  self:fetchCovers()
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

-- The covers this page still lacks, fetched with a notice up while they come, before anything
-- of the page is drawn.
function Widget:fetchCovers()
  local first, last = self:pageRange()
  local wanted = {}
  for index = first, last do
    if self.items[index].cover and self.covers[index] == nil then
      table.insert(wanted, index)
    end
  end
  if #wanted == 0 then
    return
  end

  local notice = InfoMessage:new { text = _("Fetching covers…"), dismissable = false }
  UIManager:show(notice)
  UIManager:forceRePaint()
  for _, index in ipairs(wanted) do
    local ok, bytes = pcall(self.items[index].cover)
    self.covers[index] = (ok and bytes) or false
  end
  UIManager:close(notice)
end

function Widget:buildPage()
  if self[1] then
    self[1]:free()
  end

  local first, last = self:pageRange()
  local rows = VerticalGroup:new { align = "left" }
  self.layout = {}
  for index = first, last do
    local item = self.items[index]
    local cover = CoverList.thumbnail(self.covers[index] or nil, self.cover_w, self.cover_h)
      or CoverList.placeholder(self.cover_w, self.cover_h)
    local row = Row:new {
      item = item,
      cover = cover,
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
  self:fetchCovers()
  self:buildPage()
  -- Covers are pictures: a full e-ink refresh, so the last page's do not ghost through.
  UIManager:setDirty(self, "flashpartial")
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
  if self[1] then
    self[1]:free()
  end
  if not self.picked and self.on_close then
    self.on_close()
  end
end

function Widget:onShow()
  UIManager:setDirty(self, "flashpartial")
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
