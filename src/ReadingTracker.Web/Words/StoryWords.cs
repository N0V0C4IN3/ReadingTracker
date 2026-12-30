using System.Globalization;
using ReadingTracker.Web.Services;
using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>
/// What a card of the story says: the question it answers, the answer in the largest type, and
/// what goes under it. <paramref name="Count"/> is the answer when it is a number that counts up.
/// </summary>
public sealed record CardWords(string Question, string Answer, string? Unit = null, string? Says = null, bool Count = false);

/// <summary>Your stats, its story, and the words of each card but Every day's, which are the picked day's.</summary>
public static class StoryWords
{
    public static string YourStats => Say("Your stats", "Ваша статистика");
    public static Phrase SignInFirst => Say<Phrase>(new("", "Sign in", " to see your stats."), new("", "Увійдіть", ", щоб побачити свою статистику."));
    public static string Year => Say("Year", "Рік");
    public static string NotFetched => Say("Your stats could not be fetched just now. Try again shortly.", "Зараз не вдалося отримати вашу статистику. Спробуйте трохи згодом.");
    public static string TryAgain => Say("Try again", "Спробувати ще раз");
    public static string LoadingYear(int year) => Say($"Loading your {year}", $"Завантажуємо ваш {year}");
    public static string NothingIn(int year, bool current) => Say(
        $"Nothing logged in {year}{(current ? " yet" : null)}.",
        $"У {year} році записів {(current ? "ще " : null)}немає.");
    public static string YourYear(int year, bool soFar) => soFar ? Say($"Your {year} so far", $"Ваш {year} на сьогодні") : Say($"Your {year}", $"Ваш {year}");
    public static string FinishedCount(int books) => Say($"{books} finished", $"{books} прочитано");
    public static string PlayTheStory => Say("Play the story", "Дивитися");
    public static string PlayYear(int year) => Say($"Play your {year} as a story", $"Дивитися ваш {year} як історію");
    public static string DaysReadOutOf(int days, int of) => Say($"{(days == 1 ? "day" : "days")} read out of {of}", $"{Noun.Day.For(days)} читання з {of}");

    // The story's own frame.
    public static string YearAsStory(int year) => Say($"Your {year} as a story", $"Ваш {year} як історія");
    public static string CloseStory => Say("Close, back to your stats", "Закрити й повернутися до статистики");
    public static string Play => Say("Play", "Продовжити");
    public static string Pause => Say("Pause", "Пауза");
    public static string PreviousCard => Say("Previous card", "Попередня картка");
    public static string NextCard => Say("Next card", "Наступна картка");

    /// <summary>A card as it arrives, for a reader who cannot see it.</summary>
    public static string Said(StoryCard card, YearStory story, int at, int of)
    {
        var place = Say($"{NameOf(card)}, card {at} of {of}.", $"{NameOf(card)}, картка {at} з {of}.");

        if (card == StoryCard.EveryDay)
        {
            return place;
        }

        var words = Of(card, story);
        return $"{place} {words.Question} {words.Answer} {words.Unit}. {words.Says}";
    }

    // What a card's picture shows, for the same reader.
    public static string LongestRunShown(string dates) => Say($"The longest run: {dates}", $"Найдовша серія: {dates}");
    public static string PagesByMonth(IEnumerable<string> months) => $"{Say("Pages by month:", "Сторінки за місяцями:")} {string.Join(", ", months)}";
    public static string PagesOnAverage(IEnumerable<string> weekdays) => $"{Say("Pages on average:", "Сторінок у середньому:")} {string.Join(", ", weekdays)}";
    public static string BooksByGenre => Say("Books by genre", "Книги за жанрами");
    public static string BurstShown(string rays) => Say(
        $"A ray for each day read, longer for more pages. The amber ones are {rays}.",
        $"Промінь на кожен день читання: що більше сторінок, то він довший. Бурштинові — {rays}.");

    // All in one, and the bands of its picture.
    public static string YouAre(bool current) => current ? Say("You are a", "Ви") : Say("You were a", "Того року ви");
    public static string FavouriteGenre => Say("Favourite genre", "Улюблений жанр");
    public static string LongestStreak => Say("Longest streak", "Найдовша серія");

    // Every day.
    public static string WhatDidYouReadOn(DateOnly day) => Say(
        $"What did you read on {Dates.Weekday(day.DayOfWeek)}",
        $"Що ви читали {Ukrainian.On(day.DayOfWeek)}");
    public static string ReadPagesUnknown => Say("Read, pages unknown", "Читали, сторінки невідомі");
    public static string InTime(int minutes) => Say($"in {Figures.Duration(minutes)}", $"за {Figures.Duration(minutes)}");
    public static string NothingThatDay => Say("Nothing that day", "Того дня нічого");
    public static string AndMore(int books) => Say($"And {books} more", $"І ще {books}");
    public static string EveryDayOf(int year) => Say($"Every day of {year}", $"Кожен день {year} року");
    public static string Month => Say("Month", "Місяць");
    public static string BiggerDot => Say("The bigger the dot, the more you read.", "Що більша крапка, то більше ви прочитали.");

    private static string NothingLogged => Say("Nothing logged", "Записів немає");

    /// <summary>What a card is called: on its bar at the top, and to a screen reader as it arrives.</summary>
    public static string NameOf(StoryCard card) => card switch
    {
        StoryCard.Nothing => NothingLogged,
        StoryCard.Streak => Say("Streak", "Серія днів"),
        StoryCard.Pages => Say("Pages", "Сторінки"),
        StoryCard.EveryDay => Say("Every day", "День за днем"),
        StoryCard.When => Say("When you read", "Коли ви читаєте"),
        StoryCard.MostRead => Say("Most read", "Найбільше читали"),
        StoryCard.Genres => Say("Genres", "Жанри"),
        StoryCard.Finished => Say("Books finished", "Прочитані книги"),
        StoryCard.Kind => Say("Your kind of reader", "Який ви читач"),
        StoryCard.AllInOne => Say("All in one", "Усе разом"),
        _ => throw new ArgumentOutOfRangeException(nameof(card), card, null),
    };

    public static CardWords Of(StoryCard card, YearStory story)
    {
        var year = story.Year;
        var now = year.IsCurrent;

        return card switch
        {
            StoryCard.Nothing => new(
                now ? Say("How is your year going?", "Як минає ваш рік?") : Say($"How did {year.Year} go?", $"Як минув {year.Year}?"),
                NothingLogged,
                Says: now
                    ? Say("Log some reading on any book, and your year starts here.", "Запишіть читання будь-якої книги, і ваш рік почнеться тут.")
                    : Say("Another year may have more to say: the arrows at the top change it.", "Інший рік може розповісти більше: його змінюють стрілки вгорі.")),
            StoryCard.Streak => StreakOf(year),
            StoryCard.Pages => new(
                now ? Say("How much have you read?", "Скільки ви прочитали?") : Say("How much did you read?", "Скільки ви прочитали?"),
                Figures.Whole(story.Pages),
                Say(Whole(story.Pages) == 1 ? "page" : "pages", Noun.Page.For(Whole(story.Pages))),
                PagesSaid(story),
                Count: true),
            StoryCard.When => new(
                now ? Say("When do you read?", "Коли ви читаєте?") : Say("When did you read?", "Коли ви читали?"),
                story.Kind?.Type == ReaderType.Weekender
                    ? Say("Weekends", "У вихідні")
                    : Say($"{Dates.Weekday(year.BestWeekday.Day)}s", Ukrainian.Every(year.BestWeekday.Day)),
                Says: Say(
                    $"{Dates.Weekday(year.BestWeekday.Day)}s {(now ? "are" : "were")} your best day, with {Figures.Pages(year.BestWeekday.Pages)} on average.",
                    $"Ваш найкращий день: {Dates.WeekdayWithin(year.BestWeekday.Day)}, у середньому {Figures.Pages(year.BestWeekday.Pages)}.")),
            StoryCard.MostRead => new(
                Say("Which book took most of you?", "Яка книга забрала вас найбільше?"),
                story.MostRead!.Title,
                Says: Say(
                    $"{Figures.Pages(story.MostRead.Pages)} logged over {Figures.Days(story.MostRead.DaysRead)}.",
                    $"Записано: {Figures.Pages(story.MostRead.Pages)} за {Noun.Day.CountAfter(story.MostRead.DaysRead)}.")),
            StoryCard.Genres => new(
                now ? Say("What do you like to read?", "Що ви любите читати?") : Say("What did you like to read?", "Що ви любили читати?"),
                GenreWords.Of(story.Genres[0].Name),
                Says: GenresSaid(story)),
            StoryCard.Finished => new(
                now ? Say("What have you finished?", "Що ви прочитали?") : Say("What did you finish?", "Що ви прочитали?"),
                $"{story.Finished.Count}",
                GoalWords.BooksAfter(story.Finished.Count),
                FinishedSaid(story),
                Count: true),
            StoryCard.Kind => new(
                now ? Say("This year you are a", "Цього року ви") : Say($"In {year.Year} you were a", $"У {year.Year} році ви"),
                story.Kind!.Name,
                Says: story.Kind.Meaning),
            StoryCard.AllInOne => new(
                YourYear(year.Year, now),
                story.Kind?.YearTitle ?? Say($"{Figures.Days(year.DaysRead)} of reading", $"{Noun.Day.Count(year.DaysRead)} читання")),
            _ => throw new ArgumentOutOfRangeException(nameof(card), card, "Every day says what the picked day does."),
        };
    }

    /// <summary>
    /// A title of 42 characters at most, with "…" where it was longer: cut after a word, unless that
    /// would leave less than half of it, as with a short word before a very long one.
    /// </summary>
    public static string Shortened(string title)
    {
        const int Longest = 42;

        if (title.Length <= Longest)
        {
            return title;
        }

        var cut = title.LastIndexOf(' ', Longest);

        if (cut < Longest / 2)
        {
            // Between two characters as a reader sees them: an emoji is several to .NET.
            cut = 0;
            while (cut + StringInfo.GetNextTextElementLength(title, cut) is var next && next <= Longest)
            {
                cut = next;
            }
        }

        return $"{title[..cut]}…";
    }

    /// <summary>The run a card shows: the longest of the year, and of two as long the one still going.</summary>
    public static Streak RunOf(ReadingYear year) => year.Current?.Days == year.Longest!.Days ? year.Current : year.Longest;

    /// <summary>The dates of a run: "4 – 28 Mar", "28 Feb – 3 Mar", "4 Mar".</summary>
    public static string DatesOf(Streak run) =>
        run.From == run.To ? Dates.Short(run.From)
        : run.From.Month == run.To.Month ? $"{run.From.Day} – {Dates.Short(run.To)}"
        : $"{Dates.Short(run.From)} – {Dates.Short(run.To)}";

    /// <summary>What was read on a day: "59 pages", "12 pages and some unknown", "pages unknown".</summary>
    public static string PagesOn(ReadingDay day) => PagesOf(day.Pages, day.SomePagesUnknown);

    public static string PagesOf(decimal known, bool someUnknown) => (known, someUnknown) switch
    {
        (0m, true) => Say("pages unknown", "сторінки невідомі"),
        (var pages, true) => Say($"{Figures.Pages(pages)} and some unknown", $"{Figures.Pages(pages)} і ще невідомо скільки"),
        (var pages, false) => Figures.Pages(pages),
    };

    private static CardWords StreakOf(ReadingYear year)
    {
        var run = RunOf(year);
        var dates = Ended(DatesOf(run));

        return new(
            year.IsCurrent ? Say("What is your longest streak?", "Яка ваша найдовша серія?") : Say("What was your longest streak?", "Якою була ваша найдовша серія?"),
            $"{run.Days}",
            Say(run.Days == 1 ? "day in a row, at best" : "days in a row, at best", $"{Noun.Day.For(run.Days)} поспіль, ваш рекорд"),
            !year.IsCurrent ? Say($"{dates} You read on {Figures.Days(year.DaysRead)} that year.", $"{dates} Того року ви читали {Noun.Day.CountAfter(year.DaysRead)}.")
                : year.Current is not { } now ? Say($"{dates} Read today to start a new streak.", $"{dates} Почитайте сьогодні, щоб почати нову серію.")
                : now == run ? Say($"Since {Dates.Short(run.From)}, and still going.", $"Почалася {Dates.Long(run.From)} і досі триває.")
                : Say($"{dates} You are on {Figures.Days(now.Days)} now.", $"{dates} Зараз у вас {Noun.Day.Count(now.Days)}."),
            Count: true);
    }

    /// <summary>A sentence's full stop, but after a short month in Ukrainian, which has its own: "4 – 28 бер."</summary>
    private static string Ended(string sentence) => sentence.EndsWith('.') ? sentence : $"{sentence}.";

    /// <summary>What a day's reading comes to; and what of the total no day has, being books finished without a log.</summary>
    private static string PagesSaid(YearStory story)
    {
        var year = story.Year;
        var books = story.Unlogged.Count;
        var aDay = Figures.Whole(year.PagesPerDayRead);

        if (books == 0)
        {
            return year.PagesPerDayRead < 0.5m
                ? Say(
                    $"Under a page on a day you read, over {Figures.Days(year.DaysRead)}.",
                    $"Менше сторінки за день читання, а таких днів {year.DaysRead}.")
                : Say(
                    $"About {aDay} on a day you read. The most was {Figures.Whole(year.BiggestDay!.Pages)}, on {Dates.Long(year.BiggestDay.Date)}.",
                    $"Близько {aDay} за день читання. Найбільше було {Dates.Long(year.BiggestDay.Date)}: {Figures.Whole(year.BiggestDay.Pages)}.");
        }

        var some = story.HasLoggedPages ? Figures.Whole(story.UnloggedPages) : null;
        var whole = Say(
            $"{some ?? "All"} of them are from {(books == 1 ? "a book" : $"{books} books")} you finished without logging.",
            $"{(some is null ? "Усі вони" : $"{some} з них")} — це {(books == 1 ? "книга" : Noun.Book.Count(books))}, {Ukrainian.By(books, "прочитана", "прочитані", "прочитаних")} без записів.");

        // Under half a page a day would be said as none.
        return story.HasLoggedPages && year.PagesPerDayRead >= 0.5m
            ? Say($"{whole} On a day you logged, about {aDay}.", $"{whole} За день із записами виходить близько {aDay}.")
            : whole;
    }

    /// <summary>"4 of your 15 books. Classics and programming come next, with 3 each."</summary>
    private static string GenresSaid(YearStory story)
    {
        var (first, total) = (story.Genres[0].Books.Count, story.Books.Count);
        var said = first == total
            ? Say($"Every one of your {total} books.", $"Усі ваші книги: {total}.")
            : Say($"{first} of your {total} books.", $"{first} з ваших {Noun.Book.CountOf(total)}.");

        if (story.Genres.Count == 1)
        {
            return said;
        }

        var next = story.Genres[1].Books.Count;
        var names = story.Genres.Skip(1).Where(genre => genre.Books.Count == next).Select(genre => GenreWords.InSentence(genre.Name)).ToList();

        return $"{said} {NextGenres(names, next, next == first)}";
    }

    private static string NextGenres(IReadOnlyList<string> names, int books, bool asMany)
    {
        var one = names.Count == 1;
        var who = names.Count > 2
            ? Say($"{names.Count} others", $"ще {names.Count} {Ukrainian.By(names.Count, "жанр", "жанри", "жанрів")}")
            : string.Join(Say(" and ", " і "), names);

        return asMany
            ? Say(
                names.Count > 2 ? $"{who} have as many." : $"As many were {string.Join(", and as many ", names)}.",
                $"Стільки ж {(one ? "має" : "мають")} {who}.")
            : Say(
                $"{char.ToUpperInvariant(who[0])}{who[1..]} {(one ? "comes" : "come")} next, with {books}{(one ? null : " each")}.",
                $"Далі {who}: {(one ? null : "по ")}{books}.");
    }

    public static string GoalSaid(int finished, int goal, bool current) => (goal - finished) switch
    {
        0 => Say($"That {(current ? "is" : "was")} your goal of {goal}, done.", $"Ціль прочитати {Noun.Book.CountAfter(goal)} виконано."),
        < 0 and var past => Say($"{-past} past your goal of {goal}.", $"На {-past} більше за вашу ціль: {goal}."),
        var left when current => Say($"{left} to go for your goal of {goal}.", $"Ще {left} до цілі прочитати {Noun.Book.CountAfter(goal)}."),
        _ => Say($"Your goal was {goal}.", $"Ваша ціль була {goal}."),
    };

    private static string FinishedSaid(YearStory story)
    {
        var open = story.ReadingNow switch
        {
            0 => null,
            1 => Say("One is open right now.", "Зараз відкрито одну."),
            var books => Say($"{books} are open right now.", $"Зараз відкрито {books}."),
        };
        var latest = story.Finished[0].Book?.Title;

        var said = story.Year.IsCurrent ? $"{story.GoalSaid} {open}".Trim() : story.GoalSaid ?? "";

        return said.Length > 0 ? said : latest is null ? "" : Say($"The last one was {latest}.", $"Остання: «{latest}».");
    }

    private static decimal Whole(decimal pages) => Math.Round(pages, MidpointRounding.AwayFromZero);
}
