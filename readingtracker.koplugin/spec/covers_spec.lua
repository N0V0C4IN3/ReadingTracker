local FakeEnv = require("spec.support.fake_env")
local App = require("readingtracker.app")
local Client = require("readingtracker.client")

local BOOK_ID = "11111111-1111-1111-1111-111111111111"
local OTHER_BOOK_ID = "33333333-3333-3333-3333-333333333333"
local ENTRY_ID = "22222222-2222-2222-2222-222222222222"

local COVER_URL = "https://books.google.com/books/content?id=abc&printsec=frontcover&img=1"
local JPEG = "\255\216\255\224JFIF"

local function cover_is(env, status, body)
  env:respond("GET", "/api/covers?url=", status, body)
end

describe("fetching a cover through the gateway", function()
  it("asks the gateway for the cover by its url, with the device's token, and hands back the bytes", function()
    local env = FakeEnv.new()
    cover_is(env, 200, JPEG)
    local client = Client.new(env.config, env)

    local bytes, err = client:cover(COVER_URL)

    assert.is_nil(err)
    assert.are.equal(JPEG, bytes)
    local request = env:requests_to("GET", "/api/covers")[1]
    assert.are.equal(
      "http://gateway.test/api/covers?url=https%3A%2F%2Fbooks.google.com%2Fbooks%2Fcontent%3Fid%3Dabc%26printsec%3Dfrontcover%26img%3D1",
      request.url)
    assert.are.equal("Bearer rt_secret", request.headers["Authorization"])
  end)

  it("says it is offline rather than raising", function()
    local env = FakeEnv.new({ online = false })
    local client = Client.new(env.config, env)

    local bytes, err = client:cover(COVER_URL)

    assert.is_nil(bytes)
    assert.are.equal(Client.OFFLINE, err.kind)
  end)

  it("says the cover could not be had when the gateway could not fetch it", function()
    local env = FakeEnv.new()
    cover_is(env, 502, "")
    local client = Client.new(env.config, env)

    local bytes, err = client:cover(COVER_URL)

    assert.is_nil(bytes)
    assert.are.equal(Client.UNAVAILABLE, err.kind)
  end)

  it("hands back nothing for an empty answer", function()
    local env = FakeEnv.new()
    cover_is(env, 200, "")
    local client = Client.new(env.config, env)

    local bytes, err = client:cover(COVER_URL)

    assert.is_nil(bytes)
    assert.are.equal(Client.FAILED, err.kind)
  end)
end)

describe("the list of books to link to", function()
  local RESULTS = {
    { id = BOOK_ID, title = "The Left Hand of Darkness", authors = { "Ursula K. Le Guin" }, totalPages = 304, coverUrl = COVER_URL },
    { id = OTHER_BOOK_ID, title = "The Left Hand of Darkness (Audio)", authors = { "Ursula K. Le Guin" } },
  }

  local function searched(answers)
    local env = FakeEnv.new({ identifiers = "calibre:42" })
    env:respond("GET", "/api/library", 200, {})
    env:respond("POST", "/api/library", 201, { id = ENTRY_ID, bookId = BOOK_ID, status = "WantToRead" })
    env:respond("GET", "/api/books/search?title=", 200, { results = RESULTS, page = 1, pageSize = 20, hasMore = false })
    env:answer({ title = "The Left Hand of Darkness", author = "Ursula K. Le Guin" })
    for _, answer in ipairs(answers or {}) do
      env:answer(answer)
    end
    return env, App.new(env)
  end

  local function the_list(env)
    for _, prompt in ipairs(env.prompts) do
      if prompt.kind == "pick" then
        return prompt
      end
    end
  end

  it("gives each candidate with a cover a way to fetch it, and fetches none before the list asks", function()
    local env, app = searched({ BOOK_ID })
    cover_is(env, 200, JPEG)

    app:link_by_search()

    local list = the_list(env)
    assert.is_true(list.covers)
    assert.are.equal(0, #env:requests_to("GET", "/api/covers"))
    assert.are.equal(JPEG, list.items[1].cover())
    assert.are.equal(1, #env:requests_to("GET", "/api/covers"))
  end)

  it("gives a candidate without a cover none to fetch, so the list shows its placeholder", function()
    local env, app = searched({ BOOK_ID })

    app:link_by_search()

    assert.is_nil(the_list(env).items[2].cover)
  end)

  it("answers nothing for a cover that cannot be fetched, and still links the book picked", function()
    local env, app = searched({ BOOK_ID })
    cover_is(env, 502, "")
    local linked

    app:link_by_search(nil, nil, function(entry_id) linked = entry_id end)

    assert.is_nil(the_list(env).items[1].cover())
    assert.are.equal(ENTRY_ID, linked)
    assert.are.same({ "Linked to The Left Hand of Darkness" }, env.notices)
  end)

  it("answers nothing for a cover while offline", function()
    local env, app = searched({ BOOK_ID })
    cover_is(env, 200, JPEG)

    app:link_by_search()
    env.online = false

    assert.is_nil(the_list(env).items[1].cover())
  end)
end)

describe("adding a book found by ISBN", function()
  local function catalog_has(env, book)
    env:respond("GET", "/api/books/search?isbn=", 200, { results = { book }, page = 1, pageSize = 20, hasMore = false })
    env:respond("GET", "/api/library", 200, {})
    env:respond("POST", "/api/library", 201, { id = ENTRY_ID, bookId = BOOK_ID, status = "WantToRead" })
  end

  local BOOK = { id = BOOK_ID, title = "The Left Hand of Darkness", authors = { "Ursula K. Le Guin" }, coverUrl = COVER_URL }

  it("shows the book's cover with the question", function()
    local env = FakeEnv.new({ identifiers = "isbn:9780441478125" })
    catalog_has(env, BOOK)
    cover_is(env, 200, JPEG)
    local app = App.new(env)

    app:onReaderReady()

    local prompt = env:last_prompt()
    assert.are.equal('Add "The Left Hand of Darkness" to your ReadingTracker library and sync progress?', prompt.text)
    assert.are.equal(JPEG, prompt.cover)
  end)

  it("asks without a cover when it cannot be fetched, and the answer does what it always did", function()
    local env = FakeEnv.new({ identifiers = "isbn:9780441478125" })
    catalog_has(env, BOOK)
    cover_is(env, 502, "")
    env:answer("yes")
    local app = App.new(env)

    app:onReaderReady()

    local prompt = env:last_prompt()
    assert.is_nil(prompt.cover)
    assert.are.equal(ENTRY_ID, env.stored[App.ENTRY])
    assert.are.same({ "Linked to The Left Hand of Darkness" }, env.notices)
  end)

  it("asks for no cover when the book has none", function()
    local env = FakeEnv.new({ identifiers = "isbn:9780441478125" })
    catalog_has(env, { id = BOOK_ID, title = "The Left Hand of Darkness", authors = {} })
    local app = App.new(env)

    app:onReaderReady()

    assert.is_nil(env:last_prompt().cover)
    assert.are.equal(0, #env:requests_to("GET", "/api/covers"))
  end)

  it("fetches no cover for a book already on the shelf, linked without a word", function()
    local env = FakeEnv.new({ identifiers = "isbn:9780441478125" })
    env:respond("GET", "/api/books/search?isbn=", 200, { results = { BOOK }, page = 1, pageSize = 20, hasMore = false })
    env:respond("GET", "/api/library", 200, { { id = ENTRY_ID, bookId = BOOK_ID, status = "Reading" } })
    local app = App.new(env)

    app:onReaderReady()

    assert.are.equal(0, #env:requests_to("GET", "/api/covers"))
    assert.are.equal(0, #env.prompts)
  end)
end)
