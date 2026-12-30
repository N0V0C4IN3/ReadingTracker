using ReadingTracker.Web.Services;
using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>
/// What a shared picture of the story says (Poster), of a reader by name or as them when there is none.
/// Ukrainian has no word here that says whether the reader is a man or a woman, since nobody has.
/// </summary>
public static class PosterWords
{
    public static string Period(int year, bool current) => current ? Say($"{year} so far", $"{year} на сьогодні") : $"{year}";
    public static string Finished(string? who) => Say($"{who ?? "I"} finished", who is null ? "Прочитано" : $"{who}: прочитано");
    public static string BooksInYear(int books, int year) => Say($"{(books == 1 ? "book" : "books")}\nin {year}", $"{Noun.Book.For(books)}\nу {year} році");
    public static string YearOf(string? who, string period) => who is null ? Say($"My {period}", $"Мій {period}") : Say($"{who}’s {period}", $"{who}: {period}");

    /// <summary>What comes before the kind of reader's name.</summary>
    public static string IsA(string? who, bool current) => (who, current) switch
    {
        (null, true) => Say("I am a", "Цього року я"),
        (null, false) => Say("I was a", "Того року я"),
        (_, true) => Say($"{who} is a", $"Цього року {who}"),
        _ => Say($"{who} was a", $"Того року {who}"),
    };

    /// <summary>What the rays are, and which are amber: nothing of that where all of them are.</summary>
    /// <param name="book">The book read the most, for a Deep Diver.</param>
    public static string Rays(ReaderType kind, string share, string? book, int read, int of)
    {
        var rays = Say("A ray for every day of reading, longer for more pages", "Промінь на кожен день читання: що більше сторінок, то він довший");

        return kind switch
        {
            ReaderType.Weekender => Say($"{rays}. The amber ones are weekends: {share} of the pages logged.", $"{rays}. Бурштинові — вихідні: {share} записаних сторінок."),
            ReaderType.Juggler => Say($"{rays}. The amber ones are days with two books or more: {share} of them.", $"{rays}. Бурштинові — дні з двома книгами чи більше: {share} з усіх."),
            ReaderType.DeepDiver => Say(
                $"{rays}. The amber ones are days with {book ?? "one book"}: {share} of the pages logged.",
                $"{rays}. Бурштинові — дні з {(book is null ? "однією книгою" : $"книгою «{book}»")}: {share} записаних сторінок."),
            _ => Say($"{rays}: {read} of {of} days.", $"{rays}. Таких днів {read} з {of}."),
        };
    }

    // The bands of All in one.
    public static string Read => Say("Read", "Прочитано");
    public static string FinishedBand => Say("Finished", "Дочитано");

    // The sheet it is shared from.
    public static string ShareThisCard => Say("Share this card", "Поділитися карткою");
    public static string ShowMyName => Say("Show my name", "Показати моє ім’я");
    public static string Making => Say("Making the picture…", "Створюємо зображення…");
    public static string Save => Say("Save picture", "Зберегти зображення");
    public static string NotMade => Say("Your browser could not make the picture.", "Браузер не зміг створити зображення.");
    public static string Shared => Say("Shared.", "Надіслано.");
    public static string Saved => Say("Saved to your downloads.", "Збережено в завантаженнях.");
    public static string NotSent => Say("The picture could not be sent. Try again.", "Не вдалося надіслати зображення. Спробуйте ще раз.");
}
