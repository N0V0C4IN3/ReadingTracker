using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>The welcome page, and what its sample cards say of themselves.</summary>
public static class WelcomeWords
{
    public static string FirstToLast => Say("From the first page to the last", "Від першої сторінки до останньої");
    public static string PutOnShelf => Say("Put it on the shelf", "Поставте книгу на полицю");
    public static string PutOnShelfHow => Say("Want to read, reading or finished: you say where it goes.", "Хочу читати, читаю чи прочитано: місце вибираєте ви.");
    public static string SayWhereYouStopped => Say("Say where you stopped", "Позначте, де зупинилися");
    public static string SayWhereYouStoppedHow => Say("One slider, and the bar moves.", "Один повзунок, і смужка росте.");
    public static string KeepTheLine => Say("Keep the line you stopped at", "Збережіть рядок, що зачепив");
    public static string KeepTheLineHow => Say("The words, your note, and the place in the book they came from.", "Самі слова, ваша нотатка й місце в книзі, звідки вони.");
    public static string SeeWhereYouAre => Say("See where you are", "Побачте свій рік");
    public static string SeeWhereYouAreHow => Say("A dot for every day, bright on the days you read.", "Крапка на кожен день, яскрава в ті дні, коли ви читали.");

    /// <summary>The part set apart is kept on one line.</summary>
    public static Phrase LetItCount => Say<Phrase>(new("Let your ", "e-reader", " keep count"), new("Хай ", "читалка", " рахує за вас"));
    public static string LetItCountHow => Say("Read there, and the shelf knows how far you got.", "Читайте на ній, а полиця знатиме, де ви зупинилися.");
    public static string OneMoreForTheYear => Say("Finished, and one more for the year", "Прочитано, і ще одна до річної цілі");

    // The samples' own. Their quote is a book's, and stays as the book has it.
    public static string SampleNote => Say("The creature speaks better than its maker.", "Створіння говорить краще за свого творця.");
    public static string SampleChapter => Say("Chapter 10", "Розділ 10");
    public static string SampleDevice => Say("My e-reader", "Моя читалка");
}
