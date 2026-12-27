using System.Net;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public sealed class GoalKeeperTests
{
    /// <summary>Library, answering each request only when the test says so.</summary>
    private sealed class Library : HttpMessageHandler
    {
        public List<(string Said, TaskCompletionSource<HttpResponseMessage> Answer)> Asked { get; } = [];

        public string[] Changes => [.. Asked.Select(ask => ask.Said).Where(said => !said.StartsWith("GET"))];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            var answer = new TaskCompletionSource<HttpResponseMessage>();
            Asked.Add(($"{request.Method} {body}".Trim(), answer));
            return await answer.Task;
        }

        public Task AnswerAsync(int ask, int? books, int finished = 14) => AnswerAsync(ask, StubHttpMessageHandler.Json(
            $$"""{ "year": 2026, "books": {{books?.ToString() ?? "null"}}, "finished": {{finished}} }"""));

        public Task AnswerAsync(int ask, HttpStatusCode status) => AnswerAsync(ask, new HttpResponseMessage(status));

        /// <summary>The request may still be on its way out when the test comes to answer it.</summary>
        private async Task AnswerAsync(int ask, HttpResponseMessage response)
        {
            for (var tries = 0; Asked.Count <= ask && tries < 500; tries++)
            {
                await Task.Delay(10);
            }

            Asked[ask].Answer.SetResult(response);
        }
    }

    private readonly Library _library = new();
    private readonly ShelfChanges _shelf = new();
    private readonly List<TaskCompletionSource> _waits = [];

    /// <summary>A keeper that has been told of a goal of 24, and whose waits end only when the test says so.</summary>
    private async Task<GoalKeeper> KeeperAsync(int? books = 24)
    {
        var keeper = Keeper();
        var loading = keeper.LoadAsync();
        await _library.AnswerAsync(0, books);
        await loading;
        _library.Asked.Clear();
        return keeper;
    }

    private GoalKeeper Keeper()
    {
        var http = new HttpClient(_library) { BaseAddress = new Uri("https://gateway.test/") };
        return new GoalKeeper(new GatewayLibraryClient(http, _shelf, TimeProvider.System), _shelf, () =>
        {
            _waits.Add(new TaskCompletionSource());
            return _waits[^1].Task;
        });
    }

    [Fact]
    public async Task Several_quick_choices_show_at_once_and_are_one_save_of_the_last()
    {
        var keeper = await KeeperAsync();

        Task[] choices = [keeper.ChooseAsync(25), keeper.ChooseAsync(26), keeper.ChooseAsync(27)];
        Assert.Equal(27, keeper.Shown!.Books);
        _waits.ForEach(wait => wait.SetResult());

        await _library.AnswerAsync(0, 27);
        await Task.WhenAll(choices);
        Assert.Equal(["PUT {\"books\":27}"], _library.Changes);
        Assert.Equal(27, keeper.Shown!.Books);
        Assert.Null(keeper.Problem);
    }

    [Fact]
    public async Task Saving_does_not_wait_when_told_not_to_and_does_not_happen_twice()
    {
        var keeper = await KeeperAsync();

        var choice = keeper.ChooseAsync(25);
        var closing = keeper.SaveAsync();
        await _library.AnswerAsync(0, 25);
        await closing;
        _waits[0].SetResult();
        await choice;

        Assert.Single(_library.Changes);
    }

    [Fact]
    public async Task Back_to_the_goal_there_was_saves_nothing()
    {
        var keeper = await KeeperAsync();

        _ = keeper.ChooseAsync(25);
        _ = keeper.ChooseAsync(24);
        await keeper.SaveAsync();

        Assert.Empty(_library.Changes);
    }

    [Fact]
    public async Task What_is_chosen_during_a_save_is_saved_after_it()
    {
        var keeper = await KeeperAsync();

        var saving = keeper.ChooseNowAsync(25);
        await keeper.ChooseNowAsync(26);
        await _library.AnswerAsync(0, 25);
        Assert.Equal(26, keeper.Shown!.Books);
        await _library.AnswerAsync(1, 26);
        await saving;

        Assert.Equal(["PUT {\"books\":25}", "PUT {\"books\":26}"], _library.Changes);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "Your session has ended. Sign in again.")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "ReadingTracker could not be reached just now.")]
    public async Task A_save_that_fails_says_so_and_puts_the_goal_back(HttpStatusCode status, string said)
    {
        var keeper = await KeeperAsync();

        foreach (var books in new int?[] { 25, null })
        {
            var saving = keeper.ChooseNowAsync(books);
            await _library.AnswerAsync(_library.Asked.Count - 1, status);
            await saving;

            Assert.Equal(24, keeper.Shown!.Books);
            Assert.Equal(said, keeper.Problem);
        }
    }

    [Fact]
    public async Task Clearing_during_a_save_that_fails_clears_and_leaves_no_problem()
    {
        var keeper = await KeeperAsync();

        var saving = keeper.ChooseNowAsync(25);
        await keeper.ChooseNowAsync(null);
        Assert.Null(keeper.Shown!.Books);
        await _library.AnswerAsync(0, HttpStatusCode.ServiceUnavailable);
        await _library.AnswerAsync(1, HttpStatusCode.NoContent);
        await _library.AnswerAsync(2, null);
        await saving;

        Assert.Equal(["PUT {\"books\":25}", "DELETE"], _library.Changes);
        Assert.Null(keeper.Shown!.Books);
        Assert.Null(keeper.Problem);
    }

    [Fact]
    public async Task Clearing_asks_again_for_the_count_it_passed_over()
    {
        var keeper = await KeeperAsync();

        var counting = keeper.LoadAsync();
        var clearing = keeper.ChooseNowAsync(null);
        await _library.AnswerAsync(1, HttpStatusCode.NoContent);
        await _library.AnswerAsync(0, 24, finished: 15);
        await counting;
        Assert.Null(keeper.Shown!.Books);

        await _library.AnswerAsync(2, null, finished: 15);
        await clearing;
        Assert.Equal(15, keeper.Shown!.Finished);
    }

    [Fact]
    public async Task A_count_asked_for_during_a_save_is_asked_for_again_after_it()
    {
        var keeper = await KeeperAsync();

        var saving = keeper.ChooseNowAsync(25);
        var counting = keeper.LoadAsync();
        await _library.AnswerAsync(1, 24, finished: 15);
        await counting;
        await _library.AnswerAsync(0, 25, finished: 14); // worked out before the book was added
        await _library.AnswerAsync(2, 25, finished: 15);
        await saving;

        Assert.Equal((25, 15), (keeper.Shown!.Books, keeper.Shown.Finished));
    }

    [Fact]
    public async Task A_goal_that_fails_to_follow_a_clear_leaves_none_and_a_fresh_count()
    {
        var keeper = await KeeperAsync();

        var saving = keeper.ChooseNowAsync(null);
        await keeper.ChooseNowAsync(12);
        await _library.AnswerAsync(0, HttpStatusCode.NoContent);
        await _library.AnswerAsync(1, HttpStatusCode.ServiceUnavailable);
        await _library.AnswerAsync(2, null, finished: 15);
        await saving;

        Assert.Equal((null, 15), (keeper.Shown!.Books, keeper.Shown.Finished));
        Assert.NotNull(keeper.Problem);
    }

    [Fact]
    public async Task A_count_that_came_during_a_clear_stays_when_none_follows_it()
    {
        var keeper = await KeeperAsync();

        var clearing = keeper.ChooseNowAsync(null);
        var counting = keeper.LoadAsync();
        await _library.AnswerAsync(1, 24, finished: 15);
        await counting;
        await _library.AnswerAsync(0, HttpStatusCode.NoContent);
        await _library.AnswerAsync(2, HttpStatusCode.ServiceUnavailable);
        await clearing;

        Assert.Equal((null, 15), (keeper.Shown!.Books, keeper.Shown.Finished));
    }

    [Fact]
    public async Task A_save_of_the_last_readers_does_not_land_on_the_next()
    {
        var keeper = Keeper();
        var first = keeper.StartAsync("a");
        await _library.AnswerAsync(0, 24);
        await first;

        var saving = keeper.ChooseNowAsync(30);
        var second = keeper.StartAsync("b");
        await _library.AnswerAsync(2, 12, finished: 2);
        await second;
        await _library.AnswerAsync(1, 30);
        await saving;

        Assert.Equal((12, 2), (keeper.Shown!.Books, keeper.Shown.Finished));
    }

    [Fact]
    public async Task An_older_answer_never_lands_over_a_newer_one()
    {
        var keeper = await KeeperAsync();

        Task[] loads = [keeper.LoadAsync(), keeper.LoadAsync()];
        await _library.AnswerAsync(1, 24, finished: 16);
        await _library.AnswerAsync(0, 24, finished: 15);
        await Task.WhenAll(loads);

        Assert.Equal(16, keeper.Shown!.Finished);
    }

    [Fact]
    public async Task Two_who_show_it_ask_once_and_both_hear_the_answer()
    {
        var keeper = Keeper();
        var heard = 0;
        keeper.Changed += () => heard++;

        Task[] starts = [keeper.StartAsync("a"), keeper.StartAsync("a")];
        await _library.AnswerAsync(0, 24);
        await Task.WhenAll(starts);

        Assert.Single(_library.Asked);
        Assert.Equal((24, 1), (keeper.Shown!.Books, heard));
    }

    [Fact]
    public async Task Started_it_asks_again_when_the_shelf_changes_until_it_is_put_away()
    {
        var keeper = Keeper();
        var starting = keeper.StartAsync("a");
        await _library.AnswerAsync(0, 24, finished: 14);
        await starting;

        var heard = new TaskCompletionSource();
        keeper.Changed += heard.SetResult;
        _shelf.Announce();
        await _library.AnswerAsync(1, 24, finished: 15);
        await heard.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(15, keeper.Shown!.Finished);

        keeper.Dispose();
        _shelf.Announce();
        Assert.Equal(2, _library.Asked.Count);
    }

    [Fact]
    public async Task Another_reader_signed_in_starts_from_nothing_of_the_last_ones()
    {
        var keeper = Keeper();
        var first = keeper.StartAsync("a");
        await _library.AnswerAsync(0, 24, finished: 14);
        await first;
        var choice = keeper.ChooseAsync(30);

        var second = keeper.StartAsync("b");
        Assert.Null(keeper.Shown);

        _waits[0].SetResult();
        await choice;
        Assert.Empty(_library.Changes);

        await _library.AnswerAsync(1, 12, finished: 2);
        await second;
        Assert.Equal((12, 2), (keeper.Shown!.Books, keeper.Shown.Finished));
    }
}
