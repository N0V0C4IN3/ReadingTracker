using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using ReadingTracker.Gateway.Devices;

namespace ReadingTracker.Gateway.Widget;

/// <summary>The secret half of a WidgetToken: made, recognised and hashed as a DeviceToken's is.</summary>
public static class WidgetTokenSecret
{
    /// <summary>
    /// Unlike a DeviceToken's, so that one sent as a bearer token is never looked up as one, and a
    /// leaked one can be told for what it is.
    /// </summary>
    public const string Prefix = "rw_";

    /// <summary>256 bits: guessing one is hopeless, which is all that guards the address.</summary>
    private const int RandomBytes = 32;

    /// <summary>The prefix and 32 bytes in unpadded base64url.</summary>
    private static readonly int Length = Prefix.Length + WebEncoders.Base64UrlEncode(new byte[RandomBytes]).Length;

    public static string Generate() =>
        Prefix + WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(RandomBytes));

    public static bool IsShapedLike(string? token) =>
        token is not null && token.Length == Length && token.StartsWith(Prefix, StringComparison.Ordinal);

    /// <inheritdoc cref="DeviceTokenSecret.Hash"/>
    public static string Hash(string secret) => DeviceTokenSecret.Hash(secret);
}
