namespace ReadingTracker.Web.Services;

/// <summary>
/// The signed-in reader's token, from whichever sign-in this build has (ADR-0009), for a script
/// that asks the Gateway itself. A client's requests have theirs from its handler. Null when
/// nobody is signed in.
/// </summary>
public sealed class ReaderToken(Func<Task<string?>> held)
{
    public Task<string?> GetAsync() => held();
}
