using System.Text.Json;

namespace ReadingTracker.Web.Services;

/// <summary>
/// What a token says of itself, read straight out of the payload without verifying anything. That
/// is not a shortcut: the Gateway verifies the token on every single request, and what is read here
/// only names the reader on the screen, or saves sending a token that has run out.
/// </summary>
public static class TokenClaims
{
    /// <summary>Null for no token, or for something that is not one.</summary>
    public static JsonElement? Of(string? token)
    {
        if (token?.Split('.') is not { Length: 3 } parts)
        {
            return null;
        }

        var payload = parts[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');

        try
        {
            using var document = JsonDocument.Parse(Convert.FromBase64String(payload));

            return document.RootElement.ValueKind is JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }
    }
}
