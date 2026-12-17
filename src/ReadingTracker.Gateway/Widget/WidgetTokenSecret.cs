using ReadingTracker.Gateway.Devices;

namespace ReadingTracker.Gateway.Widget;

/// <summary>The secret half of a WidgetToken: a DeviceToken's in all but its prefix.</summary>
public static class WidgetTokenSecret
{
    /// <summary>
    /// Unlike a DeviceToken's, so that one sent as a bearer token is never looked up as one, and a
    /// leaked one can be told for what it is.
    /// </summary>
    public const string Prefix = "rw_";

    public static string Generate() => DeviceTokenSecret.Generate(Prefix);

    /// <summary>Whether it is worth looking up, so that junk in the address never reaches the database.</summary>
    public static bool IsShapedLike(string? token) =>
        token is { Length: < 100 } && token.StartsWith(Prefix, StringComparison.Ordinal);

    /// <inheritdoc cref="DeviceTokenSecret.Hash"/>
    public static string Hash(string secret) => DeviceTokenSecret.Hash(secret);
}
