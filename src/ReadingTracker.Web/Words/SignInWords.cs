using static ReadingTracker.Web.Words.Spoken;

namespace ReadingTracker.Web.Words;

/// <summary>Signing in and out, and what a page says that needs it.</summary>
public static class SignInWords
{
    public static string SignIn => Say("Sign in", "Увійти");
    public static string Again => Say("Sign in again", "Увійти знову");
    public static string WithGoogle => Say("Sign in with Google", "Увійти через Google");
    public static string SignOut => Say("Sign out", "Вийти");

    /// <summary>The development sign-in's button (ADR-0009). English in either language.</summary>
    public static string Dev => "Sign in (dev)";

    public static string NotAllowed => Say("You are signed in, but not allowed to see this.", "Ви ввійшли, але не маєте доступу до цієї сторінки.");
    public static string Needed => Say("You need to sign in to see this.", "Щоб побачити це, потрібно ввійти.");

    /// <summary>The development sign-in's too.</summary>
    public static string SwitchedOff => "Google sign-in is switched off for this build. Sign in as any reader id you like.";
    public static string BackToSite => Say("Back to ReadingTracker", "Назад до ReadingTracker");

    public static string DidNotComplete => Say("Sign-in did not complete", "Вхід не завершено");
    public static string CouldNotBeFinished => Say("Google sent us back, but the sign-in could not be finished.", "Google повернув нас сюди, але завершити вхід не вдалося.");
    public static string TryAgainWhy => Say(
        "Signing in again usually settles it: a sign-in that was started in another tab, already used once, or left half-finished cannot be completed here.",
        "Зазвичай допомагає ввійти ще раз: вхід, який почали в іншій вкладці, уже використали або не довели до кінця, завершити тут не можна.");
    public static string OutDidNotComplete => Say("Sign-out did not complete", "Вихід не завершено");

    public static string SessionEnded => Say("Your session has ended. Sign in again.", "Сеанс завершено. Увійдіть знову.");
}
