using System.Net.Http.Headers;

namespace ReadingTracker.Web.Services;

/// <summary>
/// Attaches the signed-in reader's ID token to every request to the Gateway. When there is no
/// token — signed out, or the session has ended — the request goes out with none, and the
/// Gateway's own 401 is what tells the rest of the application to say so.
/// </summary>
public sealed class GatewayAuthorizationHandler(IdTokenProvider tokens) : DelegatingHandler
{
    /// <summary>
    /// Set on a request that anybody may make (ADR-0019) to send it with no token at all. A stale
    /// token would be refused even there, since the Gateway takes a wrong token for no answer, and
    /// a page anybody may see should not tell a signed-in reader their session has ended.
    /// </summary>
    public static readonly HttpRequestOptionsKey<bool> Anonymously = new("ReadingTracker.Anonymously");

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (!(request.Options.TryGetValue(Anonymously, out var anonymously) && anonymously)
            && await tokens.GetTokenAsync() is { } token)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
