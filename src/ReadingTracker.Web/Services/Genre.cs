using System.Text.RegularExpressions;

namespace ReadingTracker.Web.Services;

/// <summary>The books of a year in one genre, the latest first.</summary>
public sealed record GenreOfYear(string Name, IReadOnlyList<LibraryEntry> Books);

/// <summary>
/// The one genre a book is counted under, out of the categories its provider gave it. Those are a
/// bookseller's shelf marks, up to eight a book, from "Fiction" to "Dragons &amp; Mythical
/// Creatures": too many and too fine to count by, so they are sorted here into the few genres a
/// reader would name.
///
/// A category counts for the first genre below with a word of it. Of the genres in the strongest
/// rank that any category reached, the one with the most wins, and of two level the one the
/// provider named first. The ranks keep "Thrillers", which half of all novels carry, from
/// outvoting the horror or the science fiction it was put beside. The rules are all here, to be
/// tuned in one place.
/// </summary>
public static class Genre
{
    private sealed record Rule(string Name, int Rank, bool OfFiction, params string[] Words);

    private static readonly Regex NonFiction = new("non[- ]fiction", RegexOptions.IgnoreCase);

    private static readonly Rule[] Rules =
    [
        // Before Crime & thrillers, which "True Crime" would pass for.
        new("Society", 1, false, "True Crime"),

        new("Science fiction", 1, true, "Science Fiction", "Sci-Fi", "Dystopia", "Apocalyptic", "Time Travel", "Space Opera", "Cyberpunk"),
        new("Fantasy", 1, true, "Fantasy", "Dragons"),
        new("Horror", 1, true, "Horror", "Ghost"),
        new("Classics", 1, true, "Classic"),
        new("Comics", 1, true, "Comic", "Graphic Novel", "Manga"),
        new("Poetry", 1, true, "Poetry", "Poems"),
        new("Crime & thrillers", 2, true, "Thriller", "Crime", "Mystery", "Detective", "Suspense", "Espionage"),
        new("Romance", 2, true, "Romance", "Love Stories"),
        new("Historical fiction", 2, true, "Historical"),
        new("Humour", 2, true, "Humor", "Humour"),
        new("Adventure", 2, true, "Adventure", "Western", "Sea Stories"),
        new("Young adult", 3, true, "Young Adult"),
        new("Children’s books", 3, true, "Juvenile", "Children"),
        new("Fiction", 4, true, "Fiction", "Novel"),

        new("Programming", 1, false, "Computer", "Programming", "Software"),
        new("Biography", 1, false, "Biography", "Memoir"),
        new("Self-help", 1, false, "Self-Help", "Personal Growth", "Personal Success", "Motivational"),
        new("Business", 1, false, "Business", "Economics", "Investing"),
        new("Psychology", 1, false, "Psychology"),
        new("Food & drink", 1, false, "Cooking", "Cookery", "Beverages", "Food"),
        new("Philosophy", 1, false, "Philosophy"),
        new("Religion", 1, false, "Religion", "Spiritual"),
        new("Health", 1, false, "Health", "Medical"),
        new("Art", 1, false, "Art", "Performing Arts", "Fine Arts", "Music", "Photography", "Architecture", "Design"),
        new("Travel", 1, false, "Travel"),
        new("Society", 1, false, "Social Science", "Political", "Politics", "Law"),
        new("Science", 1, false, "Science", "Mathematics", "Physics", "Nature", "Biology", "Technology"),
        new("History", 2, false, "History"),
        new("Essays & criticism", 3, false, "Criticism", "Essays"),
    ];

    /// <summary>Null when the book has no category, or none that says what it is.</summary>
    public static string? Of(IReadOnlyList<string>? categories)
    {
        if (categories is null)
        {
            return null;
        }

        // Spelled as one word, it is not a category with the word "Fiction" in it.
        var names = categories.Select(category => NonFiction.Replace(category, "Nonfiction")).ToList();

        // A novel's "Psychological" or "Art" is what it is about, not what it is.
        var isFiction = names.Any(category => Has(category, "Fiction"));

        return names
            .Select(category => Rules.FirstOrDefault(rule => (rule.OfFiction || !isFiction) && rule.Words.Any(word => Has(category, word))))
            .OfType<Rule>()
            .GroupBy(rule => (rule.Name, rule.Rank))
            // Stable, so of two level the first named stays first.
            .OrderBy(genre => genre.Key.Rank)
            .ThenByDescending(genre => genre.Count())
            .FirstOrDefault()?.Key.Name;
    }

    /// <summary>Whether a category has a word, or one that begins with it: "Thriller" is in "Thrillers", and "Art" is not in "Party".</summary>
    private static bool Has(string category, string word)
    {
        for (var at = category.IndexOf(word, StringComparison.OrdinalIgnoreCase); at >= 0; at = category.IndexOf(word, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = at + word.Length;

            // A short word has to end there too: "Art" begins "Artificial Intelligence".
            if ((at == 0 || !char.IsLetter(category[at - 1])) && (word.Length > 3 || end == category.Length || !char.IsLetter(category[end])))
            {
                return true;
            }
        }

        return false;
    }
}
