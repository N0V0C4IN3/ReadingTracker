using System.Text;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>The token a script is given: the reader's, but never one that has run out.</summary>
public class ReaderTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static string Token(string payload) =>
        $"e30.{Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.signed";

    private static Task<string?> Given(string? held) => new ReaderToken(() => Task.FromResult(held), new Clock()).GetAsync();

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(60, true)]
    public async Task Is_given_until_it_runs_out(int secondsLeft, bool given)
    {
        var token = Token($$"""{"sub":"dana","exp":{{Now.ToUnixTimeSeconds() + secondsLeft}}}""");

        Assert.Equal(given ? token : null, await Given(token));
    }

    [Fact]
    public async Task Leaves_one_that_does_not_say_to_the_Gateway()
    {
        Assert.Null(await Given(null));
        Assert.Equal("not a token", await Given("not a token"));
        Assert.Equal(Token("""{"sub":"dana"}"""), await Given(Token("""{"sub":"dana"}""")));
    }
}
