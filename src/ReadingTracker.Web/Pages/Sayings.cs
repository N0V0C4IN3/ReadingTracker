namespace ReadingTracker.Web.Pages;

/// <summary>Something someone said about reading, and who.</summary>
public sealed record Saying(string Text, string Author);

/// <summary>
/// What the welcome screen ends on, at 100%: not what the app does, which the page above has
/// said, but something a reader would want to have read. One each visit, at random, so the page
/// is never quite the same twice. Each language has its own.
/// </summary>
public static class Sayings
{
    public static readonly IReadOnlyList<Saying> English =
    [
        new("Reading is to the mind what exercise is to the body.", "Joseph Addison"),
        new("Some books are to be tasted, others to be swallowed, and some few to be chewed and digested.", "Francis Bacon"),
        new("I have always imagined that Paradise will be a kind of library.", "Jorge Luis Borges"),
        new("A classic is a book that has never finished saying what it has to say.", "Italo Calvino"),
        new("The reading of all good books is like a conversation with the finest minds of past centuries.", "René Descartes"),
        new("Once you learn to read, you will be forever free.", "Frederick Douglass"),
        new("Books are the quietest and most constant of friends; they are the most accessible and wisest of counsellors, and the most patient of teachers.", "Charles W. Eliot"),
        new("When I have a little money, I buy books; and if I have any left, I buy food and clothes.", "Erasmus"),
        new("I cannot live without books.", "Thomas Jefferson"),
        new("A book must be the axe for the frozen sea within us.", "Franz Kafka"),
        new("Books are a uniquely portable magic.", "Stephen King"),
        new("Until I feared I would lose it, I never loved to read. One does not love breathing.", "Harper Lee"),
        new("A reader lives a thousand lives before he dies. The man who never reads lives only one.", "George R. R. Martin"),
        new("The person, be it gentleman or lady, who has not pleasure in a good novel, must be intolerably stupid.", "Jane Austen"),
        new("Reading gives us someplace to go when we have to stay where we are.", "Mason Cooley"),
        new("One glance at a book and you're inside the mind of another person, maybe somebody dead for thousands of years.", "Carl Sagan"),
        new("The more that you read, the more things you will know. The more that you learn, the more places you'll go.", "Dr. Seuss"),
        new("Read the best books first, or you may not have a chance to read them at all.", "Henry David Thoreau"),
        new("Books are mirrors: you only see in them what you already have inside you.", "Carlos Ruiz Zafón"),
        new("A house without books is like a room without windows.", "Horace Mann"),
    ];

    /// <summary>
    /// Published words and not translations of the English ones, few of which have a translation in
    /// print. Each is as its source has it, which stands above it.
    /// </summary>
    public static readonly IReadOnlyList<Saying> Ukrainian =
    [
        // «І мертвим, і живим, і ненарожденним землякам моїм…», 1845.
        new("Учітесь, читайте, і чужому научайтесь, й свого не цурайтесь.", "Тарас Шевченко"),

        // «Строфи», «Мій Ізмарагд»; Твори в 20 томах, т. 16, 1958, с. 63.
        new("Книги — морська глибина: хто в них пірне аж до дна, той хоч і труду мав досить, дивнії перли виносить.", "Іван Франко"),

        // Under the year 1037, in the translation at osvita.ua/school/literature/l/70684/list-22.html.
        new("Велика бо користь буває людині од учення книжного.", "Повість минулих літ"),
        new("Се є джерела мудрості, бо є у книгах незмірна глибина.", "Повість минулих літ"),

        // A letter of 23 January 1895; l-ukrainka.name/uk/Corresp/1895/18950123mip.html.
        new("Біда наших українських писателів у тому, що вони більш пишуть, ніж читають.", "Леся Українка"),
    ];

    public static Saying Pick(IReadOnlyList<Saying> sayings, Random random) => sayings[random.Next(sayings.Count)];
}
