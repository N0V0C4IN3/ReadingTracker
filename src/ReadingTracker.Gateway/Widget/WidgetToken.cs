namespace ReadingTracker.Gateway.Widget;

/// <summary>
/// The secret in the address a Reader's home screen widget asks (ADR-0018). It opens that one
/// answer and nothing else: it is not a DeviceToken, and signs nobody in. A Reader has at most one,
/// and as with a DeviceToken only a hash of it is kept.
/// </summary>
public sealed class WidgetToken
{
    /// <summary>Whose figures it shows; the whole identity, since a Reader has one.</summary>
    public string ReaderId { get; private set; } = "";

    /// <summary>What a presented token is looked up by.</summary>
    public string SecretHash { get; private set; } = "";

    /// <summary>
    /// The IANA timezone whose midnights the widget's days run between. Kept here because only a
    /// browser knows it, and by the time the widget asks there is no browser.
    /// </summary>
    public string TimeZone { get; private set; } = "";

    public DateTimeOffset CreatedAt { get; private set; }

    private WidgetToken()
    {
    }

    public static WidgetToken Mint(string readerId, string secretHash, string timeZone, DateTimeOffset now) =>
        new()
        {
            ReaderId = readerId,
            SecretHash = secretHash,
            TimeZone = timeZone,
            CreatedAt = now,
        };
}
