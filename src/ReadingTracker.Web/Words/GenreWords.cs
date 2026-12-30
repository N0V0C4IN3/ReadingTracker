using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>The plain genres the site works out itself (Genre.Of), which are named, and compared, by their English words.</summary>
public static class GenreWords
{
    /// <summary>How one is shown.</summary>
    public static string Of(string genre) => Say(genre, InUkrainian(genre));

    /// <summary>In the middle of a sentence.</summary>
    public static string InSentence(string genre) => Of(genre).ToLowerInvariant();

    private static string InUkrainian(string genre) => genre switch
    {
        "Science fiction" => "Наукова фантастика",
        "Fantasy" => "Фентезі",
        "Horror" => "Горор",
        "Classics" => "Класика",
        "Comics" => "Комікси",
        "Poetry" => "Поезія",
        "Crime & thrillers" => "Детективи й трилери",
        "Romance" => "Романтика",
        "Historical fiction" => "Історична проза",
        "Humour" => "Гумор",
        "Adventure" => "Пригоди",
        "Young adult" => "Підліткове",
        "Children’s books" => "Дитячі книги",
        "Fiction" => "Художня проза",
        "Programming" => "Програмування",
        "Biography" => "Біографії",
        "Self-help" => "Саморозвиток",
        "Business" => "Бізнес",
        "Psychology" => "Психологія",
        "Food & drink" => "Їжа й напої",
        "Philosophy" => "Філософія",
        "Religion" => "Релігія",
        "Health" => "Здоров’я",
        "Art" => "Мистецтво",
        "Travel" => "Подорожі",
        "Society" => "Суспільство",
        "Science" => "Наука",
        "History" => "Історія",
        "Essays & criticism" => "Есеї та критика",
        _ => genre,
    };
}
