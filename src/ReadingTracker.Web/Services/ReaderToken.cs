using System.Text.Json;

namespace ReadingTracker.Web.Services;

/// <summary>
/// The signed-in reader's token, from whichever sign-in this build has (ADR-0009), for a script
/// that asks the Gateway itself. A client's requests have theirs from its handler.
/// </summary>
public sealed class ReaderToken(Func<Task<string?>> held, TimeProvider clock)
{
    /// <summary>
    /// Null when nobody is signed in, or the token has run out: sent, that would be refused, and the
    /// refusal counted against the pace everybody at the address shares.
    /// </summary>
    public async Task<string?> GetAsync()
    {
        var token = await held();

        return TokenClaims.Of(token) is { } claims
            && claims.TryGetProperty("exp", out var expires)
            && expires.ValueKind is JsonValueKind.Number
            && expires.TryGetInt64(out var seconds)
            && seconds <= clock.GetUtcNow().ToUnixTimeSeconds()
            ? null
            : token;
    }
}
