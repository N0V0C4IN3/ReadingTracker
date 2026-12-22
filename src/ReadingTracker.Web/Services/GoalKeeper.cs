namespace ReadingTracker.Web.Services;

/// <summary>
/// The year's goal as the header has it: what Library last said, and what the reader has chosen
/// since. A choice shows at once and saves itself, one save at a time, since two at once could land
/// the wrong way round. No goal is a choice like any other.
/// </summary>
/// <param name="settle">How long a choice stands before it is saved: a few presses of + are one change.</param>
public sealed class GoalKeeper(GatewayLibraryClient library, Func<Task>? settle = null)
{
    private readonly Func<Task> _settle = settle ?? (() => Task.Delay(600));

    private ReadingGoal? _goal;

    /// <summary>What was chosen and is not saved yet. Told apart by reference: the same number twice is two choices.</summary>
    private Choice? _wanted;

    private bool _saving;

    /// <summary>
    /// The number of the latest question asked, and of the one whose answer is showing. An import
    /// announces after every book, so several asks can be in flight at once, and their answers can
    /// arrive out of order or not at all. An answer is kept only if it is newer than the one
    /// showing: an older count never lands after a newer one, and an ask that fails costs nothing.
    /// </summary>
    private int _asking;

    private int _showing;

    /// <summary>What the reader is shown: the goal as chosen, saved yet or not. Null until Library first answers.</summary>
    public ReadingGoal? Shown => _wanted is null ? _goal : _goal! with { Books = _wanted.Books };

    /// <summary>Why the last choice was not saved, until the next one or until it is put away.</summary>
    public string? Problem { get; private set; }

    public async Task LoadAsync()
    {
        var asking = ++_asking;
        var answer = await AskAsync(() => library.GetGoalAsync(DateTime.Today.Year, CancellationToken.None));

        if (answer is { Ok: true } && asking > _showing)
        {
            _showing = asking;
            _goal = answer.Value;
        }
    }

    /// <summary>Chooses a goal, or none, and saves it once no other choice has followed for a moment.</summary>
    public async Task ChooseAsync(int? books)
    {
        var choice = Want(books);
        await _settle();

        if (ReferenceEquals(choice, _wanted))
        {
            await SaveAsync();
        }
    }

    /// <summary>Chooses and saves without the wait, for a choice there is only one press of.</summary>
    public Task ChooseNowAsync(int? books)
    {
        Want(books);
        return SaveAsync();
    }

    public void PutProblemAway() => Problem = null;

    /// <summary>
    /// Saves what is chosen, and whatever is chosen while that is on its way. A choice that cannot
    /// be saved is dropped, which puts back the goal as it is.
    /// </summary>
    public async Task SaveAsync()
    {
        if (_saving)
        {
            return;
        }

        _saving = true;
        var stale = false;

        try
        {
            while (_wanted is { } wanted)
            {
                var asked = _asking;
                var problem = wanted.Books == _goal!.Books ? null
                    : wanted.Books is { } books ? await SetAsync(books)
                    : await ClearAsync();

                // Clearing answers with no count, and a save's own may be older than one asked for
                // while it was on its way, which it outranked (Keep counts as one ask itself).
                stale |= problem is null && (wanted.Books is null || _asking > asked + 1);

                // Something chosen meanwhile is what counts now, and its own save will say how it went.
                if (ReferenceEquals(wanted, _wanted))
                {
                    (_wanted, Problem) = (null, problem);
                }
            }
        }
        finally
        {
            _saving = false;
        }

        if (stale)
        {
            await LoadAsync();
        }
    }

    private Choice Want(int? books)
    {
        Problem = null;
        return _wanted = new Choice(books);
    }

    private async Task<string?> SetAsync(int books)
    {
        var answer = await AskAsync(() => library.SetGoalAsync(_goal!.Year, books, CancellationToken.None));

        if (answer is not { Ok: true })
        {
            return Said(answer?.Problem, answer?.Reasons);
        }

        Keep(answer.Value!);
        return null;
    }

    private async Task<string?> ClearAsync()
    {
        var answer = await AskAsync(() => library.ClearGoalAsync(_goal!.Year, CancellationToken.None));

        if (answer is not { Ok: true })
        {
            return Said(answer?.Problem, answer?.Reasons);
        }

        Keep(_goal! with { Books = null });
        return null;
    }

    /// <summary>A goal just saved outranks any ask made before it, still on its way with the old one.</summary>
    private void Keep(ReadingGoal goal)
    {
        _showing = ++_asking;
        _goal = goal;
    }

    private static string Said(LibraryChangeProblem? problem, IReadOnlyList<string>? reasons) => problem switch
    {
        LibraryChangeProblem.Refused => reasons is { Count: > 0 } ? string.Join(" ", reasons) : $"A goal is between 1 and {GoalPace.MostBooks} books.",
        LibraryChangeProblem.NotSignedIn => "Your session has ended. Sign in again.",
        _ => "ReadingTracker could not be reached just now.",
    };

    /// <summary>Null when Library answered with an error of its own, which is said as not reached.</summary>
    private static async Task<T?> AskAsync<T>(Func<Task<T>> ask) where T : class
    {
        try
        {
            return await ask();
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    private sealed class Choice(int? books)
    {
        public int? Books => books;
    }
}
