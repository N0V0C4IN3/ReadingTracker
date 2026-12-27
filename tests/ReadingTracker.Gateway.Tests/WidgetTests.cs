using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ReadingTracker.Gateway.Persistence;

namespace ReadingTracker.Gateway.Tests;

/// <summary>
/// The one address that answers somebody nobody signed in as (ADR-0018). What matters is that it
/// answers only to a live token, gives away nothing about the rest, and opens nothing else.
/// </summary>
[Collection(GatewayCollection.Name)]
public sealed class WidgetTests(GatewayFixture fixture, WidgetTests.Paced paced) : IClassFixture<WidgetTests.Paced>
{
    private const string Figures = """{"streak":{"current":3,"best":9}}""";

    private static readonly string NeverMinted = "rw_" + new string('a', 43);

    [Fact]
    public async Task Gives_the_holder_of_the_address_the_figures_of_the_reader_who_made_it()
    {
        LibraryAnswers();
        var minted = await MintAsync("widget-owner", "Europe/Kyiv");

        var response = await Anyone().GetAsync(PathOf(minted));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Figures, await response.Content.ReadAsStringAsync());
        Assert.Equal("application/json", response.Content.Headers.ContentType!.ToString());
        Assert.Equal("public, max-age=300", response.Headers.CacheControl!.ToString());
        var asked = fixture.Downstream.Requests.Single();
        Assert.Equal("http://library.test/api/library/widget?timeZone=Europe%2FKyiv", asked.RequestUri!.AbsoluteUri);
        Assert.Equal("widget-owner", asked.Headers.GetValues("X-Reader-Id").Single());
    }

    [Fact]
    public async Task Hands_over_a_whole_address_once_and_keeps_only_a_hash()
    {
        var minted = await MintAsync("widget-once", "Europe/Kyiv");

        Assert.Matches("^https://readingtracker\\.test/api/widget/rw_[A-Za-z0-9_-]{43}$", minted.Url);
        var described = await paced.ClientFor("widget-once").GetStringAsync("/api/widget-token");
        Assert.Contains("Europe/Kyiv", described);
        Assert.DoesNotContain("rw_", described);
        using var scope = paced.App.Services.CreateScope();
        var kept = await scope.ServiceProvider.GetRequiredService<GatewayDbContext>()
            .WidgetTokens.SingleAsync(token => token.ReaderId == "widget-once");
        Assert.DoesNotContain(minted.Url[^43..], kept.SecretHash);
    }

    [Fact]
    public async Task Says_nothing_to_a_token_that_does_not_open_anything()
    {
        LibraryAnswers();
        var replaced = await MintAsync("widget-replaces", "Europe/Kyiv");
        var current = await MintAsync("widget-replaces", "Europe/Kyiv");
        var revoked = await MintAsync("widget-revokes", "Europe/Kyiv");
        Assert.Equal(HttpStatusCode.NoContent, (await paced.ClientFor("widget-revokes").DeleteAsync("/api/widget-token")).StatusCode);

        foreach (var path in new[]
        {
            PathOf(replaced), PathOf(revoked), "/api/widget/" + NeverMinted,
            "/api/widget/nonsense", "/api/widget/", "/api/widget", "/api/widget/a/b", PathOf(current) + "/more",
        })
        {
            var response = await Anyone().GetAsync(path);

            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{path}: {response.StatusCode}");
            Assert.Empty(await response.Content.ReadAsByteArrayAsync());
            Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
            Assert.Empty(response.Headers.WwwAuthenticate);
        }

        Assert.Empty(fixture.Downstream.Requests);
        Assert.Equal(HttpStatusCode.OK, (await Anyone().GetAsync(PathOf(current))).StatusCode);
    }

    [Fact]
    public async Task Is_not_a_way_to_sign_in()
    {
        LibraryAnswers();
        var token = (await MintAsync("widget-bearer", "Europe/Kyiv")).Url[^46..];
        var bearer = Anyone();
        bearer.DefaultRequestHeaders.Authorization = new("Bearer", token);

        Assert.Equal(HttpStatusCode.Unauthorized, (await bearer.GetAsync("/api/library")).StatusCode);
        Assert.Empty(fixture.Downstream.Requests);
    }

    [Fact]
    public async Task Is_managed_only_by_a_reader_in_person()
    {
        var device = paced.App.CreateClient();
        device.DefaultRequestHeaders.Authorization = new("Bearer", await fixture.MintDeviceTokenAsync("widget-device", "Kindle"));

        Assert.Equal(HttpStatusCode.Forbidden, (await device.GetAsync("/api/widget-token")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await device.PostAsJsonAsync("/api/widget-token", new { timeZone = "Europe/Kyiv" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await device.DeleteAsync("/api/widget-token")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anyone().GetAsync("/api/widget-token")).StatusCode);
    }

    [Fact]
    public async Task Says_whether_a_reader_has_one()
    {
        var reader = paced.ClientFor("widget-describes");

        Assert.Equal("""{"createdAt":null,"timeZone":null}""", await reader.GetStringAsync("/api/widget-token"));
        await MintAsync("widget-describes", "America/New_York");
        Assert.Contains("America/New_York", await reader.GetStringAsync("/api/widget-token"));
        await reader.DeleteAsync("/api/widget-token");
        Assert.Equal("""{"createdAt":null,"timeZone":null}""", await reader.GetStringAsync("/api/widget-token"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Mars/Olympus")]
    [InlineData("FLE Standard Time")]
    public async Task Insists_on_an_iana_timezone(string? timeZone)
    {
        var response = await paced.ClientFor("widget-nowhere").PostAsJsonAsync("/api/widget-token", new { timeZone });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Turns_each_token_away_past_its_own_pace_whether_or_not_it_is_real()
    {
        LibraryAnswers();
        var busy = PathOf(await MintAsync("widget-busy", "Europe/Kyiv"));
        var unknown = "/api/widget/rw_" + new string('b', 43);

        for (var n = 1; n <= Paced.PerHour; n++)
        {
            Assert.Equal(HttpStatusCode.OK, (await Anyone().GetAsync(busy)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Anyone().GetAsync(unknown)).StatusCode);
        }

        var refused = await Anyone().GetAsync(busy);
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        // An hour's allowance, so a wait longer than the other paces' minute.
        Assert.True(refused.Headers.RetryAfter!.Delta > TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Anyone().GetAsync(unknown)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Anyone().GetAsync(PathOf(await MintAsync("widget-calm", "Europe/Kyiv")))).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Says_so_and_keeps_nothing_when_library_cannot_answer(bool reachable)
    {
        fixture.Downstream.Respond = _ => reachable
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : throw new HttpRequestException("down");
        var minted = await MintAsync($"widget-library-down-{reachable}", "Europe/Kyiv");

        var response = await Anyone().GetAsync(PathOf(minted));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task Never_writes_the_token_in_the_log()
    {
        LibraryAnswers();
        var minted = await MintAsync("widget-logged", "Europe/Kyiv");
        await Anyone().GetAsync(PathOf(minted));
        fixture.Downstream.Respond = _ => throw new HttpRequestException("down");
        await Anyone().GetAsync(PathOf(minted));

        Assert.Contains(paced.Log, line => line.Contains("could not give a widget its figures"));
        Assert.DoesNotContain(paced.Log, line => line.Contains(minted.Url[^43..]));
    }

    private void LibraryAnswers()
    {
        fixture.Downstream.Requests.Clear();
        fixture.Downstream.Respond = _ => StubHttpMessageHandler.Json(Figures);
    }

    private HttpClient Anyone() => paced.App.CreateClient();

    private static string PathOf(Minted minted) => new Uri(minted.Url).AbsolutePath;

    private async Task<Minted> MintAsync(string reader, string timeZone)
    {
        var response = await paced.ClientFor(reader).PostAsJsonAsync("/api/widget-token", new { timeZone });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Minted>())!;
    }

    private sealed record Minted(string Url, DateTimeOffset CreatedAt, string TimeZone);

    /// <summary>
    /// The suite's Gateway with a widget's hour short enough to run out of, room for a class of
    /// signed-out callers at one address, and its log kept. It runs as production does, so the log
    /// is the one a deployment writes.
    /// </summary>
    public sealed class Paced : IDisposable
    {
        public const int PerHour = 4;

        private readonly GatewayFixture _fixture;

        public Paced(GatewayFixture fixture)
        {
            _fixture = fixture;
            App = fixture.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.UseSetting("RateLimits:WidgetRequestsPerHour", PerHour.ToString());
                builder.UseSetting("RateLimits:AnonymousRequestsPerMinute", "1000");
                builder.ConfigureLogging(logging => logging.AddProvider(new Keeper(Log)));
            });
        }

        public ConcurrentQueue<string> Log { get; } = [];

        public WebApplicationFactory<Program> App { get; }

        public HttpClient ClientFor(string reader)
        {
            var client = App.CreateClient();
            client.DefaultRequestHeaders.Authorization = new("Bearer", _fixture.Google.Token(reader));
            return client;
        }

        public void Dispose() => App.Dispose();

        private sealed class Keeper(ConcurrentQueue<string> log) : ILoggerProvider, ILogger
        {
            public ILogger CreateLogger(string categoryName) => this;

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                log.Enqueue($"{formatter(state, exception)} {exception}");

            public void Dispose()
            {
            }
        }
    }
}
