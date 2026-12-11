using System.Net;
using System.Net.Http.Json;

namespace ReadingTracker.Library.Tests;

/// <summary>
/// A device says where the reader is; Library works out what that means. The Bookmark is the
/// "where", ReadingSessions are the "how much", and a report moving the one forward is what
/// makes the other (ADR-0015).
/// </summary>
[Collection(LibraryApiCollection.Name)]
public sealed class BookmarkTests(LibraryApiFixture fixture)
{
    [Fact]
    public async Task A_first_report_on_an_untouched_book_is_all_reading()
    {
        var client = fixture.ClientFor("first-report-reader");
        var entryId = await fixture.AddBookAsync(client, 300);

        var reported = await ReportAsync(client, entryId, 40);

        Assert.Equal(HttpStatusCode.OK, reported.StatusCode);
        var answer = (await reported.Content.ReadFromJsonAsync<Reported>())!;
        Assert.Equal(40, answer.Session!.Amount);
        Assert.Equal("Percentage", answer.Session.Unit);
        Assert.Equal("Device", answer.Session.Source);
        Assert.Equal(40, answer.Entry.Bookmark!.Percent);
        Assert.Equal(40, answer.Entry.Progress!.PercentComplete);
    }

    [Fact]
    public async Task A_first_report_past_what_i_logged_by_hand_credits_only_the_difference()
    {
        var client = fixture.ClientFor("caught-up-reader");
        var entryId = await fixture.AddBookAsync(client, 200);
        await LogAsync(client, entryId, 60); // 30% by hand

        var answer = await ReportAndReadAsync(client, entryId, 40);

        // The tracker knew about 30%; the device says 40%. Ten percent it did not know about.
        Assert.Equal(10, answer.Session!.Amount);
        Assert.Equal(40, answer.Entry.Progress!.PercentComplete);
    }

    [Fact]
    public async Task A_first_report_behind_what_i_logged_by_hand_sets_the_bookmark_and_nothing_else()
    {
        var client = fixture.ClientFor("behind-reader");
        var entryId = await fixture.AddBookAsync(client, 200);
        await LogAsync(client, entryId, 100); // 50% by hand

        var answer = await ReportAndReadAsync(client, entryId, 20);

        // A position behind the total is not un-reading: the Bookmark says where the device is,
        // and what the reader recorded stays recorded.
        Assert.Null(answer.Session);
        Assert.Equal(20, answer.Entry.Bookmark!.Percent);
        Assert.Equal(50, answer.Entry.Progress!.PercentComplete);
    }

    [Fact]
    public async Task Measures_a_first_report_from_the_start_when_pages_were_logged_and_nobody_knows_the_length()
    {
        var client = fixture.ClientFor("unknown-length-reader");
        var entryId = await fixture.AddBookAsync(client, totalPages: null);
        await LogAsync(client, entryId, 80); // pages, of a book of unknown length

        var answer = await ReportAndReadAsync(client, entryId, 25);

        // Eighty pages of an unknown length is no particular percentage, so there is nothing to
        // measure against but the start. The pages stay on the record alongside.
        Assert.Equal(25, answer.Session!.Amount);
        Assert.Equal(25, answer.Entry.Bookmark!.Percent);
    }

    [Fact]
    public async Task Forward_logs_the_difference_and_backward_logs_nothing()
    {
        var client = fixture.ClientFor("to-and-fro-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        // An hour between reports: separate sittings, each its own session.
        var sat = new DateTimeOffset(2026, 9, 21, 9, 0, 0, TimeSpan.FromHours(3));
        await ReportAsync(client, entryId, 30, occurredAt: sat);

        var forward = await ReportAndReadAsync(client, entryId, 45, occurredAt: sat.AddHours(1));
        var backward = await ReportAndReadAsync(client, entryId, 20, occurredAt: sat.AddHours(2));
        var forwardAgain = await ReportAndReadAsync(client, entryId, 32, occurredAt: sat.AddHours(3));

        Assert.Equal(15, forward.Session!.Amount);
        // Flipping back is not reading; the Bookmark follows, the total does not.
        Assert.Null(backward.Session);
        Assert.Equal(20, backward.Entry.Bookmark!.Percent);
        Assert.Equal(45, backward.Entry.Progress!.PercentComplete);
        // Reading on from where the device now is: measured from the Bookmark, not the total.
        Assert.Equal(12, forwardAgain.Session!.Amount);
        Assert.Equal(57, forwardAgain.Entry.Progress!.PercentComplete);
    }

    [Theory]
    [InlineData(5)] // one sitting, as a Kindle reports while the reader pages
    [InlineData(60)] // separate sittings
    public async Task In_percentage_paging_back_and_reading_on_counts_nothing_twice(int minutesApart)
    {
        var client = fixture.ClientFor($"percent-to-and-fro-{minutesApart}");
        var entryId = await AddPercentageBookAsync(client);
        var sat = new DateTimeOffset(2026, 9, 21, 20, 0, 0, TimeSpan.FromHours(3));

        await ReportAsync(client, entryId, 10, occurredAt: sat);
        await ReportAsync(client, entryId, 30, occurredAt: sat.AddMinutes(minutesApart));
        await ReportAsync(client, entryId, 20, occurredAt: sat.AddMinutes(2 * minutesApart));
        var last = await ReportAndReadAsync(client, entryId, 40, occurredAt: sat.AddMinutes(3 * minutesApart));

        // 20% → 30% was read once already: the device is at 40%, and so is Amount read.
        Assert.Equal(40, last.Entry.Progress!.AmountRead);
        Assert.Equal(40, (await SessionsAsync(client, entryId)).Sum(s => s.Amount));
    }

    [Fact]
    public async Task In_pages_paging_back_and_reading_on_is_measured_from_the_bookmark_as_before()
    {
        var client = fixture.ClientFor("pages-to-and-fro");
        var entryId = await fixture.AddBookAsync(client, 300);
        var sat = new DateTimeOffset(2026, 9, 21, 20, 0, 0, TimeSpan.FromHours(3));

        await ReportAsync(client, entryId, 10, occurredAt: sat);
        await ReportAsync(client, entryId, 30, occurredAt: sat.AddHours(1));
        await ReportAsync(client, entryId, 20, occurredAt: sat.AddHours(2));
        var last = await ReportAndReadAsync(client, entryId, 40, occurredAt: sat.AddHours(3));

        Assert.Equal(20, last.Session!.Amount);
        Assert.Equal(50, last.Entry.Progress!.PercentComplete);
    }

    [Fact]
    public async Task In_percentage_a_report_is_measured_from_amount_read_not_the_bookmark()
    {
        var client = fixture.ClientFor("percent-hand-then-device");
        var entryId = await AddPercentageBookAsync(client);
        await LogAsync(client, entryId, 25); // 25% by hand
        await ReportAsync(client, entryId, 20); // the Bookmark at 20%, behind it

        var answer = await ReportAndReadAsync(client, entryId, 30);

        Assert.Equal(5, answer.Session!.Amount);
        Assert.Equal(30, answer.Entry.Progress!.AmountRead);
    }

    [Fact]
    public async Task In_percentage_a_report_behind_amount_read_records_nothing_and_moves_the_bookmark()
    {
        var client = fixture.ClientFor("percent-behind");
        var entryId = await AddPercentageBookAsync(client);
        var sat = new DateTimeOffset(2026, 9, 21, 9, 0, 0, TimeSpan.FromHours(3));
        await ReportAsync(client, entryId, 50, occurredAt: sat);

        var answer = await ReportAndReadAsync(client, entryId, 35, occurredAt: sat.AddHours(1));

        Assert.Null(answer.Session);
        Assert.Equal(35, answer.Entry.Bookmark!.Percent);
        Assert.Equal(50, answer.Entry.Progress!.AmountRead);
        Assert.Equal(50, Assert.Single(await SessionsAsync(client, entryId)).Amount);
    }

    [Fact]
    public async Task In_percentage_a_first_report_is_measured_from_amount_read()
    {
        var client = fixture.ClientFor("percent-first-report");
        var entryId = await AddPercentageBookAsync(client);
        await LogAsync(client, entryId, 25);

        var answer = await ReportAndReadAsync(client, entryId, 40);

        Assert.Equal(15, answer.Session!.Amount);
        Assert.Equal(40, answer.Entry.Progress!.AmountRead);
    }

    [Fact]
    public async Task In_percentage_a_re_read_on_the_device_records_nothing()
    {
        var client = fixture.ClientFor("percent-re-reader");
        var entryId = await AddPercentageBookAsync(client);
        var sat = new DateTimeOffset(2026, 9, 21, 9, 0, 0, TimeSpan.FromHours(3));
        await ReportAsync(client, entryId, 100, occurredAt: sat);

        await ReportAsync(client, entryId, 5, occurredAt: sat.AddDays(30));
        var answer = await ReportAndReadAsync(client, entryId, 50, occurredAt: sat.AddDays(31));

        // Amount read is the whole book and nothing passes it: a re-read is logged by hand.
        Assert.Null(answer.Session);
        Assert.Equal(50, answer.Entry.Bookmark!.Percent);
        Assert.Equal(100, (await SessionsAsync(client, entryId)).Sum(s => s.Amount));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // paging back first must not start anything that counts the end again
    public async Task In_percentage_a_device_catching_up_with_a_finish_logged_by_hand_credits_nothing(bool pagedBackFirst)
    {
        var client = fixture.ClientFor($"percent-hand-finish-{pagedBackFirst}");
        var entryId = await AddPercentageBookAsync(client);
        var sat = new DateTimeOffset(2026, 9, 21, 9, 0, 0, TimeSpan.FromHours(3));
        await ReportAsync(client, entryId, 60, occurredAt: sat);
        await LogAsync(client, entryId, 40); // the rest, by hand

        if (pagedBackFirst)
        {
            await ReportAsync(client, entryId, 58, occurredAt: sat.AddDays(1));
        }

        var synced = await ReportAndReadAsync(client, entryId, 100, occurredAt: sat.AddDays(2));

        Assert.Null(synced.Session);
        Assert.Equal(100, (await SessionsAsync(client, entryId)).Sum(s => s.Amount));
    }

    [Fact]
    public async Task In_percentage_reports_within_half_an_hour_still_grow_one_session()
    {
        var client = fixture.ClientFor("percent-paging-reader");
        var entryId = await AddPercentageBookAsync(client);
        var sat = new DateTimeOffset(2026, 9, 21, 20, 0, 0, TimeSpan.FromHours(3));

        await ReportAsync(client, entryId, 30, occurredAt: sat);
        await ReportAsync(client, entryId, 34, occurredAt: sat.AddMinutes(5));
        var third = await ReportAndReadAsync(client, entryId, 37, occurredAt: sat.AddMinutes(12));

        var session = Assert.Single(await SessionsAsync(client, entryId));
        Assert.Equal(37, session.Amount);
        Assert.Equal(12, session.DurationMinutes);
        Assert.Equal(37, third.Entry.Progress!.AmountRead);
    }

    [Theory]
    [InlineData("Pages")]
    [InlineData("Percentage")]
    public async Task Two_reports_racing_for_one_book_credit_the_difference_once(string method)
    {
        var client = fixture.ClientFor($"racing-reports-{method}");
        var entryId = await fixture.AddBookAsync(client, 300);
        await TrackByAsync(client, entryId, method);
        var sat = new DateTimeOffset(2026, 9, 21, 9, 0, 0, TimeSpan.FromHours(3));

        for (var round = 1; round <= 20; round++)
        {
            var percent = round * 4m;
            // One device retrying a request that had not actually failed: the same report twice.
            var reports = await Task.WhenAll(
                ReportAsync(client, entryId, percent, occurredAt: sat.AddHours(round)),
                ReportAsync(client, entryId, percent, occurredAt: sat.AddHours(round)));

            Assert.All(reports, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
            Assert.Equal(percent, (await SessionsAsync(client, entryId)).Sum(s => s.Amount));
        }
    }

    [Fact]
    public async Task A_report_within_half_an_hour_of_the_last_extends_that_session()
    {
        var client = fixture.ClientFor("paging-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        var sat = new DateTimeOffset(2026, 9, 21, 20, 0, 0, TimeSpan.FromHours(3));

        var first = await ReportAndReadAsync(client, entryId, 30, occurredAt: sat);
        var second = await ReportAndReadAsync(client, entryId, 31.5m, occurredAt: sat.AddMinutes(5));
        var third = await ReportAndReadAsync(client, entryId, 34, occurredAt: sat.AddMinutes(12));

        // One session, grown twice, dated when it began and as long as it has gone on.
        var session = Assert.Single(await SessionsAsync(client, entryId));
        Assert.Equal(first.Session!.Id, session.Id);
        Assert.Equal(34, session.Amount);
        Assert.Equal(sat, session.OccurredAt);
        Assert.Equal(12, session.DurationMinutes);
        Assert.Equal("Device", session.Source);
        // Each answer carries the session as it now stands.
        Assert.Equal(31.5m, second.Session!.Amount);
        Assert.Equal(34, third.Session!.Amount);
        Assert.Equal(34, third.Entry.Progress!.PercentComplete);
    }

    [Fact]
    public async Task A_report_after_a_longer_gap_starts_a_new_session()
    {
        var client = fixture.ClientFor("morning-and-evening-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        var morning = new DateTimeOffset(2026, 9, 21, 8, 0, 0, TimeSpan.FromHours(3));

        await ReportAsync(client, entryId, 10, occurredAt: morning);
        await ReportAsync(client, entryId, 14, occurredAt: morning.AddMinutes(20));
        var evening = await ReportAndReadAsync(client, entryId, 20, occurredAt: morning.AddMinutes(51));

        var sessions = await SessionsAsync(client, entryId);
        Assert.Equal(2, sessions.Count);
        // The morning sitting left off at 08:20; 08:51 is past half an hour from there.
        Assert.Equal(6, evening.Session!.Amount);
        Assert.Null(evening.Session.DurationMinutes);
        Assert.Contains(sessions, s => s.Amount == 14 && s.DurationMinutes == 20);
    }

    [Fact]
    public async Task A_late_report_from_before_the_sitting_began_is_its_own_reading()
    {
        var client = fixture.ClientFor("late-syncing-paging-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        var sat = new DateTimeOffset(2026, 9, 21, 20, 0, 0, TimeSpan.FromHours(3));

        await ReportAsync(client, entryId, 30, occurredAt: sat);
        // A report that got through late, about reading from before the one above.
        var earlier = await ReportAndReadAsync(client, entryId, 33, occurredAt: sat.AddMinutes(-10));

        Assert.Equal(2, (await SessionsAsync(client, entryId)).Count);
        Assert.Equal(3, earlier.Session!.Amount);
        Assert.Equal(sat.AddMinutes(-10), earlier.Session.OccurredAt);
    }

    [Fact]
    public async Task A_device_never_extends_what_the_reader_logged_by_hand()
    {
        var client = fixture.ClientFor("hand-then-device-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        await LogAsync(client, entryId, 30);

        var reported = await ReportAndReadAsync(client, entryId, 15);

        var sessions = await SessionsAsync(client, entryId);
        Assert.Equal(2, sessions.Count);
        Assert.Equal("Device", reported.Session!.Source);
        Assert.Contains(sessions, s => s.Source == "Reader" && s.Amount == 30);
    }

    [Theory]
    [InlineData("WantToRead")]
    [InlineData("OnHold")]
    [InlineData("Dropped")]
    public async Task A_report_means_the_book_is_being_read(string before)
    {
        await using var listener = await LibraryEventListener.StartAsync(fixture.RabbitMqConnectionString);
        var client = fixture.ClientFor($"picks-it-up-{before}");
        var entryId = await fixture.AddBookAsync(client, 300);
        await client.PutAsJsonAsync($"/api/library/{entryId}/status", new { status = before });

        var answer = await ReportAndReadAsync(client, entryId, 10);

        Assert.Equal("Reading", answer.Entry.Status);
        // Announced like any other change of status, so nothing listening can tell a device from
        // a reader.
        ReadingStatusChangedMessage announced;
        do
        {
            announced = await listener.NextAsync();
        }
        while (announced.LibraryEntryId != entryId || announced.NewStatus != "Reading");
        Assert.Equal(before, announced.PreviousStatus);
    }

    [Theory]
    [InlineData("Reading")]
    [InlineData("Finished")]
    public async Task A_report_leaves_a_book_being_read_or_already_finished_as_it_is(string status)
    {
        var client = fixture.ClientFor($"stays-put-{status}");
        var entryId = await fixture.AddBookAsync(client, 300);
        await client.PutAsJsonAsync($"/api/library/{entryId}/status", new { status });

        var answer = await ReportAndReadAsync(client, entryId, 10);

        // A re-read of a Finished book is sessions, not a status: nothing un-finishes it.
        Assert.Equal(status, answer.Entry.Status);
        Assert.Equal(10, answer.Session!.Amount);
    }

    [Fact]
    public async Task Sessions_say_who_reported_them()
    {
        var client = fixture.ClientFor("provenance-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        await LogAsync(client, entryId, 30);
        await ReportAsync(client, entryId, 50);

        var sessions = await SessionsAsync(client, entryId);

        Assert.Equal(["Device", "Reader"], sessions.Select(session => session.Source));
    }

    [Fact]
    public async Task Correcting_a_devices_session_keeps_it_a_devices_session()
    {
        var client = fixture.ClientFor("correcting-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        var reported = (await ReportAndReadAsync(client, entryId, 50)).Session!;

        var corrected = await client.PutAsJsonAsync(
            $"/api/library/{entryId}/sessions/{reported.Id}",
            new { amount = 120 });

        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);
        var session = Assert.Single(await SessionsAsync(client, entryId));
        Assert.Equal(120, session.Amount);
        Assert.Equal("Device", session.Source);
    }

    [Fact]
    public async Task Correcting_sessions_leaves_the_bookmark_where_the_device_put_it()
    {
        var client = fixture.ClientFor("bookmark-stays-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        var reported = (await ReportAndReadAsync(client, entryId, 50)).Session!;

        await client.DeleteAsync($"/api/library/{entryId}/sessions/{reported.Id}");

        var entry = await GetEntryAsync(client, entryId);
        Assert.Null(entry.Progress);
        Assert.Equal(50, entry.Bookmark!.Percent);
    }

    [Fact]
    public async Task Stamps_the_session_with_when_the_reading_happened_not_when_it_was_reported()
    {
        var client = fixture.ClientFor("late-syncing-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        var readAt = new DateTimeOffset(2026, 9, 18, 22, 15, 0, TimeSpan.FromHours(3));

        var answer = await ReportAndReadAsync(client, entryId, 30, occurredAt: readAt);

        Assert.Equal(readAt, answer.Session!.OccurredAt);
        Assert.Equal(readAt, answer.Entry.Bookmark!.ReportedAt);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.5)]
    public async Task Refuses_a_position_that_is_not_in_the_book(decimal percent)
    {
        var client = fixture.ClientFor("off-the-page-reader");
        var entryId = await fixture.AddBookAsync(client, 300);

        var response = await ReportAsync(client, entryId, percent);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await GetEntryAsync(client, entryId)).Bookmark);
    }

    [Fact]
    public async Task Refuses_a_report_that_does_not_say_where()
    {
        var client = fixture.ClientFor("says-nothing-reader");
        var entryId = await fixture.AddBookAsync(client, 300);

        // A body with no percent must not read as "the start of the book".
        var response = await client.PutAsJsonAsync($"/api/library/{entryId}/bookmark", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await GetEntryAsync(client, entryId)).Bookmark);
    }

    [Fact]
    public async Task Will_not_take_a_first_report_while_the_books_length_cannot_be_looked_up()
    {
        var client = fixture.ClientFor("catalog-down-reader");
        var entryId = await fixture.AddBookAsync(client, 200);
        await LogAsync(client, entryId, 100); // 50% by hand, in pages
        fixture.Catalog.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        var refused = await ReportAsync(client, entryId, 60);

        // Measuring 60% against pages of a book whose length nobody can say right now would
        // credit the whole 60% and count the hand-logged half twice, for good.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        fixture.CatalogHasBook(Guid.NewGuid(), 200);
        Assert.Null((await GetEntryAsync(client, entryId)).Bookmark);
    }

    [Fact]
    public async Task Takes_a_later_report_whether_or_not_catalog_answers()
    {
        var client = fixture.ClientFor("catalog-flaky-reader");
        var entryId = await fixture.AddBookAsync(client, 200);
        var sat = new DateTimeOffset(2026, 9, 21, 9, 0, 0, TimeSpan.FromHours(3));
        await ReportAsync(client, entryId, 30, occurredAt: sat);
        fixture.Catalog.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        var answer = await ReportAndReadAsync(client, entryId, 45, occurredAt: sat.AddHours(1));

        // Once the Bookmark exists the page count is not needed: the difference is percent to percent.
        Assert.Equal(15, answer.Session!.Amount);
        Assert.Null(answer.Entry.Book);
        fixture.CatalogHasBook(Guid.NewGuid(), 200);
    }

    [Fact]
    public async Task In_percentage_will_not_take_a_report_measured_against_pages_while_the_length_cannot_be_looked_up()
    {
        var client = fixture.ClientFor("percent-catalog-down-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        await LogAsync(client, entryId, 150); // pages, before switching to percent
        await TrackByAsync(client, entryId, "Percentage");
        var sat = new DateTimeOffset(2026, 9, 21, 9, 0, 0, TimeSpan.FromHours(3));
        await ReportAsync(client, entryId, 60, occurredAt: sat);
        fixture.Catalog.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        var refused = await ReportAsync(client, entryId, 70, occurredAt: sat.AddHours(1));

        // Amount read is 150 pages and 10%; without the length that is no percent, and measuring
        // from the Bookmark instead would count paging back twice.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        fixture.CatalogHasBook(Guid.NewGuid(), 300);
        Assert.Equal(60, (await GetEntryAsync(client, entryId)).Bookmark!.Percent);
    }

    [Fact]
    public async Task In_percentage_takes_a_report_measured_against_percent_whether_or_not_catalog_answers()
    {
        var client = fixture.ClientFor("percent-catalog-flaky-reader");
        var entryId = await AddPercentageBookAsync(client);
        await LogAsync(client, entryId, 25);
        fixture.Catalog.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        var answer = await ReportAndReadAsync(client, entryId, 40);

        Assert.Equal(15, answer.Session!.Amount);
        fixture.CatalogHasBook(Guid.NewGuid(), 200);
    }

    [Fact]
    public async Task Does_not_find_another_readers_book()
    {
        var owner = fixture.ClientFor("bookmark-owner");
        var entryId = await fixture.AddBookAsync(owner, 300);

        var response = await ReportAsync(fixture.ClientFor("bookmark-stranger"), entryId, 30);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null((await GetEntryAsync(owner, entryId)).Bookmark);
    }

    [Fact]
    public async Task A_book_no_device_has_reported_has_no_bookmark()
    {
        var client = fixture.ClientFor("no-device-reader");
        var entryId = await fixture.AddBookAsync(client, 300);
        await LogAsync(client, entryId, 30);

        Assert.Null((await GetEntryAsync(client, entryId)).Bookmark);
    }

    private static async Task<Reported> ReportAndReadAsync(
        HttpClient client,
        Guid entryId,
        decimal percent,
        DateTimeOffset? occurredAt = null)
    {
        var response = await ReportAsync(client, entryId, percent, occurredAt);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Reported>())!;
    }

    private async Task<Guid> AddPercentageBookAsync(HttpClient client)
    {
        var entryId = await fixture.AddBookAsync(client, 300);
        await TrackByAsync(client, entryId, "Percentage");
        return entryId;
    }

    private static async Task TrackByAsync(HttpClient client, Guid entryId, string method) =>
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PutAsJsonAsync($"/api/library/{entryId}/tracking-method", new { trackingMethod = method })).StatusCode);

    private static Task<HttpResponseMessage> LogAsync(HttpClient client, Guid entryId, decimal amount) =>
        client.PostAsJsonAsync($"/api/library/{entryId}/sessions", new { amount });

    private static async Task<IReadOnlyList<Session>> SessionsAsync(HttpClient client, Guid entryId) =>
        (await client.GetFromJsonAsync<IReadOnlyList<Session>>($"/api/library/{entryId}/sessions"))!;

    private static async Task<Entry> GetEntryAsync(HttpClient client, Guid entryId) =>
        (await client.GetFromJsonAsync<IReadOnlyList<Entry>>("/api/library"))!.Single(e => e.Id == entryId);

    private static Task<HttpResponseMessage> ReportAsync(
        HttpClient client,
        Guid entryId,
        decimal percent,
        DateTimeOffset? occurredAt = null) =>
        client.PutAsJsonAsync($"/api/library/{entryId}/bookmark", new
        {
            percent,
            occurredAt,
        });

    private sealed record Reported(Session? Session, Entry Entry);

    private sealed record Entry(Guid Id, string Status, Progress? Progress, Bookmark? Bookmark, Book? Book);

    private sealed record Book(string Title);

    private sealed record Bookmark(decimal Percent, DateTimeOffset ReportedAt);

    private sealed record Progress(decimal? AmountRead, string? Unit, int? PercentComplete);

    private sealed record Session(
        Guid Id,
        decimal Amount,
        string Unit,
        string Source,
        DateTimeOffset OccurredAt,
        int? DurationMinutes);
}
