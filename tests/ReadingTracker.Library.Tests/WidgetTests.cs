using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ReadingTracker.Library.Tests;

/// <summary>
/// What a home screen widget is told about a reader. The clock stands still, at noon in Kyiv on
/// 1 April 2026: three days after the clocks went forward there, so the thirty days shown hold a
/// day of 23 hours.
/// </summary>
[Collection(LibraryApiCollection.Name)]
public sealed class WidgetTests(LibraryApiFixture fixture, WidgetTests.AtNoon atNoon) : IClassFixture<WidgetTests.AtNoon>
{
    private const string Kyiv = "Europe/Kyiv";

    private static readonly DateOnly Today = new(2026, 4, 1);

    private readonly Dictionary<Guid, string> _books = [];

    [Fact]
    public async Task A_reader_with_no_books_gets_every_key_and_nothing_in_them()
    {
        var widget = await WidgetAsync(ClientFor("widget-empty"));

        Assert.Equal(
            ["generatedAt", "timezone", "currentBook", "reading", "today", "goal", "streak", "last30Days", "year", "recentFinished"],
            Keys(widget));
        Assert.Equal("2026-04-01T09:00:00Z", widget.GetProperty("generatedAt").GetString());
        Assert.Equal(Kyiv, widget.GetProperty("timezone").GetString());
        Assert.Equal(JsonValueKind.Null, widget.GetProperty("currentBook").ValueKind);
        Assert.Equal("[]", widget.GetProperty("reading").GetRawText());
        Assert.Equal("""{"date":"2026-04-01","minutes":0,"pages":0}""", widget.GetProperty("today").GetRawText());
        Assert.Equal("""{"dailyMinutes":null,"dailyPages":null,"yearlyBooks":null}""", widget.GetProperty("goal").GetRawText());
        Assert.Equal("""{"current":0,"best":0}""", widget.GetProperty("streak").GetRawText());
        Assert.Equal("""{"booksFinished":0}""", widget.GetProperty("year").GetRawText());
        Assert.Equal("[]", widget.GetProperty("recentFinished").GetRawText());
    }

    [Fact]
    public async Task Says_nothing_beyond_the_fields_it_promises()
    {
        var client = ClientFor("widget-reader-id-canary");
        var reading = await ShelveAsync(client, "Reading");
        await LogAsync(client, reading, 50, "2026-04-01T06:00:00Z", 30);
        var finished = await ShelveAsync(client, "Read");
        await FinishAsync(client, finished, "2026-03-01");

        var widget = await WidgetAsync(client);

        Assert.Equal(
            ["title", "author", "percent", "pagesRead", "totalPages", "lastReadAt", "coverUrl", "url"],
            Keys(widget.GetProperty("currentBook")));
        Assert.Equal(Keys(widget.GetProperty("currentBook")), Keys(widget.GetProperty("reading")[0]));
        Assert.Equal(["date", "minutes", "pages"], Keys(widget.GetProperty("last30Days")[0]));
        Assert.Equal(["title", "author", "finishedAt"], Keys(widget.GetProperty("recentFinished")[0]));
        var raw = widget.GetRawText();
        Assert.DoesNotContain("widget-reader-id-canary", raw);
        Assert.DoesNotContain(reading.ToString(), raw);
        Assert.All(_books.Keys, book => Assert.DoesNotContain(book.ToString(), raw));
        Assert.True(raw.Length < 20_000, $"{raw.Length} characters");
    }

    [Fact]
    public async Task Shows_the_book_read_most_recently_of_those_being_read()
    {
        var client = ClientFor("widget-current");
        var recent = await ShelveAsync(client, "Recent", pages: 320, authors: ["One", "Two"]);
        var older = await ShelveAsync(client, "Older");
        await LogAsync(client, recent, 137, "2026-03-31T18:00:00Z", 30);
        await LogAsync(client, older, 10, "2026-03-30T18:00:00Z", 30);
        var finished = await ShelveAsync(client, "Finished since");
        await LogAsync(client, finished, 10, "2026-04-01T06:00:00Z", 30);
        await FinishAsync(client, finished, "2026-04-01");

        var book = (await WidgetAsync(client)).GetProperty("currentBook");

        Assert.Equal("Recent", book.GetProperty("title").GetString());
        Assert.Equal("One, Two", book.GetProperty("author").GetString());
        Assert.Equal(42.8m, book.GetProperty("percent").GetDecimal());
        Assert.Equal(137, book.GetProperty("pagesRead").GetInt32());
        Assert.Equal(320, book.GetProperty("totalPages").GetInt32());
        Assert.Equal("2026-03-31T18:00:00Z", book.GetProperty("lastReadAt").GetString());
    }

    [Fact]
    public async Task Lists_the_books_being_read_most_recently_read_first()
    {
        var client = ClientFor("widget-reading");
        var recent = await ShelveAsync(client, "Recent", pages: 200, authors: ["One"]);
        var older = await ShelveAsync(client, "Older", pages: 400);
        await LogAsync(client, older, 100, "2026-03-30T18:00:00Z", 30);
        await LogAsync(client, recent, 50, "2026-03-31T18:00:00Z", 30);
        await LogAsync(client, recent, 1, "2026-03-29T18:00:00Z", 30);
        var finished = await ShelveAsync(client, "Finished");
        await LogAsync(client, finished, 10, "2026-04-01T06:00:00Z", 30);
        await FinishAsync(client, finished, "2026-04-01");

        var widget = await WidgetAsync(client);

        // Each counts its own sessions and is measured by its own length.
        Assert.Equal(
            [
                """{"title":"Recent","author":"One","percent":25.5,"pagesRead":51,"totalPages":200,"lastReadAt":"2026-03-31T18:00:00Z","coverUrl":null,"url":null}""",
                """{"title":"Older","author":"A. Writer","percent":25.0,"pagesRead":100,"totalPages":400,"lastReadAt":"2026-03-30T18:00:00Z","coverUrl":null,"url":null}""",
            ],
            widget.GetProperty("reading").EnumerateArray().Select(book => book.GetRawText()));
        Assert.Equal(widget.GetProperty("currentBook").GetRawText(), widget.GetProperty("reading")[0].GetRawText());
    }

    [Fact]
    public async Task Lists_three_books_being_read_at_most_one_not_begun_after_those_read()
    {
        var client = ClientFor("widget-reading-most");
        await LogAsync(client, await ShelveAsync(client, "Third"), 10, "2026-03-28T18:00:00Z", 30);
        await LogAsync(client, await ShelveAsync(client, "First"), 10, "2026-03-31T18:00:00Z", 30);
        await ShelveAsync(client, "Not begun");
        Assert.Equal(["First", "Third", "Not begun"], Titles(await WidgetAsync(client)));

        await LogAsync(client, await ShelveAsync(client, "Second"), 10, "2026-03-29T18:00:00Z", 30);

        Assert.Equal(["First", "Second", "Third"], Titles(await WidgetAsync(client)));

        static IEnumerable<string?> Titles(JsonElement widget) =>
            widget.GetProperty("reading").EnumerateArray().Select(book => book.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Places_a_book_by_its_bookmark_report_though_it_made_no_session()
    {
        var client = ClientFor("widget-reading-bookmark");
        var opened = await ShelveAsync(client, "Opened");
        await ReportAsync(client, opened, 0, "2026-04-01T06:00:00Z");
        await LogAsync(client, await ShelveAsync(client, "Read before"), 10, "2026-03-31T18:00:00Z", 30);
        Assert.Equal(0, (await client.GetFromJsonAsync<JsonElement>($"/api/library/{opened}/sessions")).GetArrayLength());

        var book = (await WidgetAsync(client)).GetProperty("reading")[0];

        Assert.Equal("Opened", book.GetProperty("title").GetString());
        Assert.Equal("2026-04-01T06:00:00Z", book.GetProperty("lastReadAt").GetString());
        Assert.Equal(0m, book.GetProperty("percent").GetDecimal());
        Assert.Equal(0, book.GetProperty("pagesRead").GetInt32());
    }

    [Fact]
    public async Task Gives_percent_without_pages_for_a_book_of_unknown_length_read_on_a_device()
    {
        var client = ClientFor("widget-reading-no-length");
        await ReportAsync(client, await ShelveAsync(client, "Endless", pages: null), 12.5m, "2026-04-01T06:00:00Z");

        var book = (await WidgetAsync(client)).GetProperty("reading")[0];

        Assert.Equal(12.5m, book.GetProperty("percent").GetDecimal());
        Assert.Equal(JsonValueKind.Null, book.GetProperty("pagesRead").ValueKind);
        Assert.Equal(JsonValueKind.Null, book.GetProperty("totalPages").ValueKind);
    }

    [Fact]
    public async Task Is_not_fooled_about_the_current_book_by_a_date_still_to_come()
    {
        var client = ClientFor("widget-future");
        var mistyped = await ShelveAsync(client, "Mistyped");
        await LogAsync(client, mistyped, 10, "2027-03-31T18:00:00Z", 30);
        var wrongClock = await ShelveAsync(client, "Wrong clock");
        await ReportAsync(client, wrongClock, 10, "2026-05-01T18:00:00Z");
        var current = await ShelveAsync(client, "Current");
        await LogAsync(client, current, 10, "2026-03-31T18:00:00Z", 30);
        // Shelved last, so being the newest is not what makes the right one current.
        await ShelveAsync(client, "Not begun");

        var book = (await WidgetAsync(client)).GetProperty("currentBook");

        Assert.Equal("Current", book.GetProperty("title").GetString());
        Assert.Equal("2026-03-31T18:00:00Z", book.GetProperty("lastReadAt").GetString());
    }

    [Fact]
    public async Task Says_null_for_what_a_book_of_unknown_length_cannot_say()
    {
        var client = ClientFor("widget-no-length");
        var entry = await ShelveAsync(client, "Endless", pages: null);
        await LogAsync(client, entry, 12, "2026-04-01T06:00:00Z", 10);

        var book = (await WidgetAsync(client)).GetProperty("currentBook");

        Assert.Equal(JsonValueKind.Null, book.GetProperty("percent").ValueKind);
        Assert.Equal(JsonValueKind.Null, book.GetProperty("totalPages").ValueKind);
        Assert.Equal(12, book.GetProperty("pagesRead").GetInt32());
    }

    [Fact]
    public async Task Never_says_a_book_is_wholly_read_with_a_page_to_go()
    {
        var client = ClientFor("widget-nearly");
        var entry = await ShelveAsync(client, "Long", pages: 5000);
        await LogAsync(client, entry, 4999, "2026-04-01T06:00:00Z", 10);

        Assert.Equal(99.9m, (await WidgetAsync(client)).GetProperty("currentBook").GetProperty("percent").GetDecimal());
    }

    [Theory]
    [InlineData("http://books.google.com/books/content?id=a&img=1", "https://books.google.com/books/content?id=a&img=1")]
    [InlineData("https://covers.openlibrary.org/b/id/1-L.jpg", "https://covers.openlibrary.org/b/id/1-L.jpg")]
    [InlineData("http://elsewhere.test/cover.jpg", null)]
    [InlineData("/covers/1.jpg", null)]
    [InlineData(null, null)]
    public async Task Gives_a_cover_only_as_an_absolute_https_address(string? stored, string? given)
    {
        var client = ClientFor($"widget-cover-{Guid.NewGuid()}");
        var entry = await ShelveAsync(client, "Covered", cover: stored);
        await LogAsync(client, entry, 10, "2026-04-01T06:00:00Z", 10);

        Assert.Equal(given, (await WidgetAsync(client)).GetProperty("currentBook").GetProperty("coverUrl").GetString());
    }

    [Fact]
    public async Task Links_to_the_book_at_its_provider()
    {
        var client = ClientFor("widget-link");
        var entry = await ShelveAsync(client, "Linked", providerUrl: "https://books.google.com/books?id=abc");
        await LogAsync(client, entry, 10, "2026-04-01T06:00:00Z", 10);

        Assert.Equal(
            "https://books.google.com/books?id=abc",
            (await WidgetAsync(client)).GetProperty("currentBook").GetProperty("url").GetString());
    }

    [Fact]
    public async Task Always_gives_thirty_days_oldest_first_with_the_unread_ones_at_nothing()
    {
        var client = ClientFor("widget-thirty");
        var entry = await ShelveAsync(client, "Book");
        await LogAsync(client, entry, 20, "2026-03-20T12:00:00Z", 25);
        await LogAsync(client, entry, 5, "2026-01-01T12:00:00Z", 25);

        var days = Days(await WidgetAsync(client));

        Assert.Equal(Enumerable.Range(-29, 30).Select(Today.AddDays), days.Select(day => day.Date));
        Assert.Equal(new Day(new(2026, 3, 20), 25, 20), Assert.Single(days, day => day != new Day(day.Date, 0, 0)));
    }

    [Fact]
    public async Task Puts_reading_late_in_the_utc_evening_on_the_readers_next_day()
    {
        var client = ClientFor("widget-zone");
        var entry = await ShelveAsync(client, "Book");
        await LogAsync(client, entry, 20, "2026-03-31T21:30:00Z", 30);

        var inKyiv = await WidgetAsync(client);
        var inNewYork = await WidgetAsync(client, "America/New_York");

        Assert.Equal(new Day(Today, 30, 20), Days(inKyiv)[^1]);
        Assert.Equal(new Day(new(2026, 3, 31), 30, 20), Assert.Single(Days(inNewYork), day => day.Minutes > 0));
    }

    [Fact]
    public async Task Splits_a_session_across_midnight_by_the_time_in_each_day_losing_nothing()
    {
        var client = ClientFor("widget-midnight");
        var entry = await ShelveAsync(client, "Book");
        // 23:40 to 00:25 in Kyiv.
        await LogAsync(client, entry, 10, "2026-03-31T20:40:00Z", 45);

        var widget = await WidgetAsync(client);

        Assert.Equal([new Day(new(2026, 3, 31), 20, 4), new Day(Today, 25, 6)], Days(widget)[^2..]);
        Assert.Equal((2, 2), Streak(widget));
    }

    [Fact]
    public async Task Keeps_a_session_ending_at_midnight_on_the_day_it_was_read()
    {
        var client = ClientFor("widget-until-midnight");
        var entry = await ShelveAsync(client, "Book");
        await LogAsync(client, entry, 10, "2026-03-31T20:30:00Z", 30);

        Assert.Equal([new Day(new(2026, 3, 31), 30, 10), new Day(Today, 0, 0)], Days(await WidgetAsync(client))[^2..]);
    }

    [Fact]
    public async Task Counts_the_minutes_that_passed_when_the_clocks_go_forward()
    {
        var client = ClientFor("widget-clock-change");
        var entry = await ShelveAsync(client, "Book");
        // 29 March is 23 hours long in Kyiv: 22:00Z on the 28th to 21:00Z on the 29th.
        await LogAsync(client, entry, 40, "2026-03-29T00:30:00Z", 60);
        await LogAsync(client, entry, 60, "2026-03-29T20:30:00Z", 60);

        Assert.Equal(
            [new Day(new(2026, 3, 28), 0, 0), new Day(new(2026, 3, 29), 90, 70), new Day(new(2026, 3, 30), 30, 30)],
            Days(await WidgetAsync(client))[^5..^2]);
    }

    [Theory]
    [InlineData("read today", "2026-04-01,2026-03-31,2026-03-30", 3, 3)]
    [InlineData("not yet today", "2026-03-31,2026-03-30", 2, 2)]
    [InlineData("missed yesterday", "2026-03-30,2026-03-29", 0, 2)]
    [InlineData("missed yesterday, read today", "2026-04-01,2026-03-30,2026-03-29", 1, 2)]
    [InlineData("best is an older one, over New Year", "2026-04-01,2025-12-30,2025-12-31,2026-01-01,2026-01-02", 1, 4)]
    public async Task Counts_the_streak(string reader, string read, int current, int best)
    {
        var client = ClientFor($"widget-streak {reader}");
        var entry = await ShelveAsync(client, "Book", pages: 900);

        foreach (var day in read.Split(','))
        {
            await LogAsync(client, entry, 5, $"{day}T08:00:00Z", minutes: null);
        }

        Assert.Equal((current, best), Streak(await WidgetAsync(client)));
    }

    [Fact]
    public async Task Counts_a_re_sent_bookmark_report_once()
    {
        var client = ClientFor("widget-resent");
        var entry = await ShelveAsync(client, "Book", pages: 200);
        await ReportAsync(client, entry, 10, "2026-04-01T06:00:00Z");
        await ReportAsync(client, entry, 20, "2026-04-01T06:20:00Z");
        await ReportAsync(client, entry, 20, "2026-04-01T06:20:00Z");
        await ReportAsync(client, entry, 10, "2026-04-01T06:00:00Z");

        var widget = await WidgetAsync(client);

        Assert.Equal(new Day(Today, 20, 40), Days(widget)[^1]);
        Assert.Equal(20m, widget.GetProperty("currentBook").GetProperty("percent").GetDecimal());
    }

    [Fact]
    public async Task Counts_time_two_devices_both_reported_once()
    {
        var client = ClientFor("widget-overlap");
        var one = await ShelveAsync(client, "One", pages: 100);
        var other = await ShelveAsync(client, "Other", pages: 100);
        await ReportAsync(client, one, 10, "2026-04-01T06:00:00Z");
        await ReportAsync(client, one, 20, "2026-04-01T06:30:00Z");
        await ReportAsync(client, other, 5, "2026-04-01T06:20:00Z");
        await ReportAsync(client, other, 15, "2026-04-01T06:40:00Z");

        // 06:00 to 06:40, though the two sessions are 30 and 20 minutes. The pages are of two
        // different books, and were all read.
        Assert.Equal(new Day(Today, 40, 35), Days(await WidgetAsync(client))[^1]);
    }

    [Fact]
    public async Task Adds_up_sessions_typed_in_for_one_day_though_both_are_stamped_midnight()
    {
        var client = ClientFor("widget-typed-in");
        var entry = await ShelveAsync(client, "Book");
        await LogAsync(client, entry, 10, "2026-03-31T21:00:00Z", 30);
        await LogAsync(client, entry, 15, "2026-03-31T21:00:00Z", 45);

        Assert.Equal(new Day(Today, 75, 25), Days(await WidgetAsync(client))[^1]);
    }

    [Fact]
    public async Task Adds_up_device_sessions_corrected_onto_one_day_though_both_are_stamped_midnight()
    {
        var client = ClientFor("widget-corrected");
        var entry = await ShelveAsync(client, "Book");
        await ReportAsync(client, entry, 10, "2026-03-20T06:00:00Z");
        await ReportAsync(client, entry, 20, "2026-03-21T06:00:00Z");
        var sessions = await client.GetFromJsonAsync<JsonElement>($"/api/library/{entry}/sessions");

        foreach (var (session, minutes) in sessions.EnumerateArray().Zip([30, 45]))
        {
            (await client.PutAsJsonAsync(
                $"/api/library/{entry}/sessions/{session.GetProperty("id").GetGuid()}",
                new { amount = 10, occurredAt = "2026-03-31T21:00:00Z", durationMinutes = minutes })).EnsureSuccessStatusCode();
        }

        Assert.Equal(new Day(Today, 75, 20), Days(await WidgetAsync(client))[^1]);
    }

    [Fact]
    public async Task Keeps_every_hour_of_an_audiobook_logged_at_once()
    {
        var client = ClientFor("widget-audiobook");
        await LogAsync(client, await ShelveAsync(client, "Book"), 300, "2026-03-29T21:00:00Z", 30 * 60);

        Assert.Equal(
            [new Day(new(2026, 3, 30), 24 * 60, 240), new Day(new(2026, 3, 31), 6 * 60, 60)],
            Days(await WidgetAsync(client))[^3..^1]);
    }

    [Theory]
    [InlineData("0001-01-02T00:00:00Z", 5)]
    [InlineData("2026-03-31T22:00:00Z", 3e9)]
    [InlineData("2026-03-31T20:30:00Z", 1e27)]
    [InlineData("9999-12-31T12:00:00Z", 5)]
    public async Task Survives_a_session_nobody_could_have_read(string occurredAt, double pages)
    {
        var client = ClientFor($"widget-absurd {occurredAt}");
        await LogAsync(client, await ShelveAsync(client, "Book"), (decimal)pages, occurredAt, int.MaxValue);

        // It answers; what it says of that session matters less.
        Assert.All(Days(await WidgetAsync(client)), day => Assert.InRange(day.Minutes, 0, 24 * 60));
    }

    [Fact]
    public async Task Shows_the_years_goal_and_the_five_books_finished_last()
    {
        var client = ClientFor("widget-finished");
        await client.PutAsJsonAsync("/api/library/goals/2026", new { books = 24 });

        for (var day = 1; day <= 6; day++)
        {
            await FinishAsync(client, await ShelveAsync(client, $"Book {day}"), $"2026-02-0{day}");
        }

        await FinishAsync(client, await ShelveAsync(client, "Last year"), "2025-12-31");
        var noDay = await ShelveAsync(client, "Some day");
        (await client.PutAsJsonAsync($"/api/library/{noDay}/status", new { status = "Finished", dayUnknown = true })).EnsureSuccessStatusCode();

        var widget = await WidgetAsync(client);

        Assert.Equal(24, widget.GetProperty("goal").GetProperty("yearlyBooks").GetInt32());
        Assert.Equal(6, widget.GetProperty("year").GetProperty("booksFinished").GetInt32());
        Assert.Equal(
            ["Book 6 2026-02-06", "Book 5 2026-02-05", "Book 4 2026-02-04", "Book 3 2026-02-03", "Book 2 2026-02-02"],
            widget.GetProperty("recentFinished").EnumerateArray()
                .Select(book => $"{book.GetProperty("title").GetString()} {book.GetProperty("finishedAt").GetString()}"));
    }

    [Fact]
    public async Task Fails_rather_than_guess_when_catalog_cannot_be_reached()
    {
        var client = ClientFor("widget-no-catalog");
        await LogAsync(client, await ShelveAsync(client, "Book"), 10, "2026-04-01T06:00:00Z", 10);
        fixture.Catalog.Respond = _ => throw new HttpRequestException("down");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync($"/api/library/widget?timeZone={Kyiv}")).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?timeZone=Mars/Olympus")]
    [InlineData("?timeZone=../../etc/passwd")]
    public async Task Asks_for_a_timezone_it_knows(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await ClientFor("widget-asks").GetAsync($"/api/library/widget{query}")).StatusCode);
    }

    private HttpClient ClientFor(string readerId)
    {
        var client = atNoon.App.CreateClient();
        client.DefaultRequestHeaders.Add("X-Reader-Id", readerId);
        return client;
    }

    private async Task<JsonElement> WidgetAsync(HttpClient client, string timeZone = Kyiv) =>
        await client.GetFromJsonAsync<JsonElement>($"/api/library/widget?timeZone={Uri.EscapeDataString(timeZone)}");

    /// <summary>Puts a book Catalog knows on the shelf, and starts it; every book shelved stays known.</summary>
    private async Task<Guid> ShelveAsync(
        HttpClient client,
        string title,
        int? pages = 300,
        string[]? authors = null,
        string? cover = null,
        string? providerUrl = null)
    {
        var bookId = Guid.NewGuid();
        _books[bookId] = JsonSerializer.Serialize(new
        {
            id = bookId,
            title,
            authors = authors ?? ["A. Writer"],
            coverUrl = cover,
            totalPages = pages,
            providerUrl,
        });

        fixture.Catalog.Respond = request =>
        {
            var asked = Uri.UnescapeDataString(request.RequestUri!.ToString());
            var found = _books.Where(book => asked.Contains(book.Key.ToString())).Select(book => book.Value);
            return StubHttpMessageHandler.Json(
                request.RequestUri.Query.Contains("ids=") ? $"[{string.Join(',', found)}]" : found.Single());
        };

        var added = await client.PostAsJsonAsync("/api/library", new { bookId });
        var entry = (await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await client.PutAsJsonAsync($"/api/library/{entry}/status", new { status = "Reading" })).EnsureSuccessStatusCode();
        return entry;
    }

    private static async Task LogAsync(HttpClient client, Guid entry, decimal amount, string occurredAt, int? minutes) =>
        (await client.PostAsJsonAsync($"/api/library/{entry}/sessions", new { amount, occurredAt, durationMinutes = minutes }))
            .EnsureSuccessStatusCode();

    private static async Task ReportAsync(HttpClient client, Guid entry, decimal percent, string occurredAt) =>
        (await client.PutAsJsonAsync($"/api/library/{entry}/bookmark", new { percent, occurredAt })).EnsureSuccessStatusCode();

    private static async Task FinishAsync(HttpClient client, Guid entry, string finishedOn) =>
        (await client.PutAsJsonAsync($"/api/library/{entry}/status", new { status = "Finished", finishedOn })).EnsureSuccessStatusCode();

    private static IEnumerable<string> Keys(JsonElement element) => element.EnumerateObject().Select(property => property.Name);

    private static Day[] Days(JsonElement widget) =>
        widget.GetProperty("last30Days").Deserialize<Day[]>(JsonSerializerOptions.Web)!;

    private static (int, int) Streak(JsonElement widget) =>
        (widget.GetProperty("streak").GetProperty("current").GetInt32(), widget.GetProperty("streak").GetProperty("best").GetInt32());

    private sealed record Day(DateOnly Date, int Minutes, int Pages);

    /// <summary>The suite's application again, with its clock stopped.</summary>
    public sealed class AtNoon(LibraryApiFixture fixture) : IDisposable
    {
        public WebApplicationFactory<Program> App { get; } = fixture.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new StoppedClock())));

        public void Dispose() => App.Dispose();

        private sealed class StoppedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(2026, 4, 1, 9, 0, 0, TimeSpan.Zero);
        }
    }
}
