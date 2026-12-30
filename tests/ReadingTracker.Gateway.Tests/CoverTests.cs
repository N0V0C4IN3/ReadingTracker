using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using ReadingTracker.Gateway.Covers;

namespace ReadingTracker.Gateway.Tests;

/// <summary>
/// The cover endpoint fetches a jacket on the browser's behalf so the book page can read its
/// colours. Anybody may ask, for a Book's public page (ADR-0019), so it is a narrow thing on
/// purpose — the hosts covers come from, images, so large — and these hold it to that, since the
/// easy mistake is for it to become a proxy for anything.
/// </summary>
[Collection(GatewayCollection.Name)]
public sealed class CoverTests(GatewayFixture fixture)
{
    private const string GoogleCover = "https://books.google.com/books/content?id=abc&printsec=frontcover&img=1";

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];

    private void CoverHostAnswers(HttpStatusCode status, byte[] body, string mediaType)
    {
        fixture.CoverHosts.Requests.Clear();
        fixture.CoverHosts.Respond = _ => new HttpResponseMessage(status)
        {
            Content = new ByteArrayContent(body) { Headers = { ContentType = new MediaTypeHeaderValue(mediaType) } },
        };
    }

    [Fact]
    public async Task Hands_the_cover_back_as_the_image_it_is_and_lets_the_browser_keep_it()
    {
        CoverHostAnswers(HttpStatusCode.OK, Jpeg, "image/jpeg");

        var response = await fixture.ClientFor("reader")
            .GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Jpeg, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(TimeSpan.FromDays(1), response.Headers.CacheControl?.MaxAge);
        Assert.Equal(GoogleCover, fixture.CoverHosts.Requests.Single().RequestUri!.ToString());
    }

    [Fact]
    public async Task Fetches_from_a_cover_host_only()
    {
        CoverHostAnswers(HttpStatusCode.OK, Jpeg, "image/jpeg");

        var response = await fixture.ClientFor("reader")
            .GetAsync("/api/covers?url=" + Uri.EscapeDataString("https://internal.example/secret.png"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(fixture.CoverHosts.Requests);
    }

    /// <summary>The shelf's covers are loaded by the browser itself, which the deployed site lets load from these hosts and no other.</summary>
    [Theory]
    [InlineData("https://books.google.com")]
    [InlineData("https://covers.openlibrary.org")]
    public async Task The_sites_policy_lets_a_browser_load_from_every_cover_host(string host)
    {
        CoverHostAnswers(HttpStatusCode.OK, Jpeg, "image/jpeg");
        var repository = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(repository.FullName, "ReadingTracker.slnx")))
        {
            repository = repository.Parent!;
        }

        var pictures = (await File.ReadAllLinesAsync(Path.Combine(repository.FullName, "deploy", "pi", "web", "csp.py")))
            .Single(line => line.Contains("img-src", StringComparison.Ordinal));

        Assert.Equal(HttpStatusCode.OK, (await fixture.ClientFor("reader").GetAsync($"/api/covers?url={host}/a.jpg")).StatusCode);
        Assert.Contains($" {host} ", pictures, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hands_back_nothing_that_is_not_an_image()
    {
        CoverHostAnswers(HttpStatusCode.OK, "<html>not a cover</html>"u8.ToArray(), "text/html");

        var response = await fixture.ClientFor("reader")
            .GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    /// <summary>An SVG can carry a script, which opened at this address would run as the app's own.</summary>
    [Fact]
    public async Task Hands_back_no_image_that_can_carry_a_script()
    {
        CoverHostAnswers(HttpStatusCode.OK, "<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray(), "image/svg+xml");

        var response = await fixture.ClientFor("reader")
            .GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task Tells_the_browser_to_take_the_cover_for_the_image_it_is_and_nothing_else()
    {
        CoverHostAnswers(HttpStatusCode.OK, Jpeg, "image/jpeg");

        var response = await fixture.ClientFor("reader")
            .GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("default-src 'none'; sandbox", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    /// <summary>Open Library keeps its covers on the Internet Archive, and answers with where each one is.</summary>
    [Theory]
    [InlineData("ia800100.us")]
    [InlineData("dn721807.ca")]
    public async Task Follows_open_library_to_where_it_keeps_its_covers(string machine)
    {
        CoverHostSendsOnTo("https://archive.org/download/l_covers_0012/l_covers_0012_45.zip/1-L.jpg", $"https://{machine}.archive.org/view_archive.php?archive=/14/items/l_covers_0012/l_covers_0012_45.zip&file=1-L.jpg");

        var response = await fixture.ClientFor("reader")
            .GetAsync("/api/covers?url=" + Uri.EscapeDataString("https://covers.openlibrary.org/b/id/1-L.jpg"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Jpeg, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(3, fixture.CoverHosts.Requests.Count);
    }

    [Theory]
    [InlineData("https://internal.example/secret.png")]
    [InlineData("http://192.168.0.1/secret.png")]
    [InlineData("https://notarchive.org/secret.png")]
    [InlineData("https://archive.org.example/secret.png")]
    [InlineData("https://archive.org:8443/download/olcovers1/1-L.jpg")]
    [InlineData("https://archive.org/download/somebodys_upload/1.jpg")]
    [InlineData("https://web.archive.org/web/2020im_/https://internal.example/secret.png")]
    [InlineData("https://ia800100.us.archive.org/14/items/somebodys_upload/1.jpg")]
    [InlineData("http://archive.org/download/olcovers1/olcovers1-L.zip/1-L.jpg")]
    [InlineData("file:///etc/passwd")]
    public async Task Is_not_sent_anywhere_else_by_a_cover_host(string elsewhere)
    {
        CoverHostSendsOnTo(elsewhere);

        var response = await fixture.ClientFor("reader")
            .GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(GoogleCover, fixture.CoverHosts.Requests.Single().RequestUri!.ToString());
    }

    [Fact]
    public async Task Gives_up_on_a_cover_host_that_keeps_sending_it_on()
    {
        CoverHostSendsOnTo([.. Enumerable.Range(0, 50).Select(i => $"https://archive.org/download/olcovers{i}/1-L.jpg")]);

        var response = await fixture.ClientFor("reader")
            .GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.InRange(fixture.CoverHosts.Requests.Count, 2, 10);
    }

    [Theory]
    [InlineData("//")]
    [InlineData(null)]
    public async Task Is_sent_nowhere_by_a_cover_host_that_does_not_say_where(string? location)
    {
        fixture.CoverHosts.Requests.Clear();
        fixture.CoverHosts.Respond = _ => new HttpResponseMessage(HttpStatusCode.Found)
        {
            Headers = { Location = location is null ? null : new Uri(location, UriKind.RelativeOrAbsolute) },
        };

        var response = await fixture.ClientFor("reader")
            .GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Single(fixture.CoverHosts.Requests);
    }

    /// <summary>
    /// The tests above put their own cover hosts in the client's place, so none of them would notice
    /// the real one following a request on by itself, past every check.
    /// </summary>
    [Fact]
    public void The_real_client_follows_nothing_by_itself()
    {
        using var services = new ServiceCollection().AddCoverFetching().BuildServiceProvider();
        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(CoverEndpoints.ClientName);

        while (handler is DelegatingHandler { InnerHandler: { } inner })
        {
            handler = inner;
        }

        Assert.False(Assert.IsType<SocketsHttpHandler>(handler).AllowAutoRedirect);
    }

    /// <summary>Each request is sent on to the next of these addresses, and the last answers with a cover.</summary>
    private void CoverHostSendsOnTo(params string[] addresses)
    {
        fixture.CoverHosts.Requests.Clear();
        var next = 0;
        fixture.CoverHosts.Respond = _ => next < addresses.Length
            ? new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri(addresses[next++]) } }
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(Jpeg) { Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") } },
            };
    }

    [Fact]
    public async Task Says_the_host_failed_rather_than_passing_its_failure_off_as_a_cover()
    {
        CoverHostAnswers(HttpStatusCode.NotFound, [], "image/jpeg");

        var response = await fixture.ClientFor("reader")
            .GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task Is_for_anybody_a_reader_their_linked_device_or_a_visitor_signed_in_as_nobody()
    {
        CoverHostAnswers(HttpStatusCode.OK, Jpeg, "image/jpeg");
        var deviceToken = await fixture.MintDeviceTokenAsync("kindle-owner", "Kindle");

        var anonymous = await fixture.CreateClient().GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");
        var device = await fixture.ClientWithToken(deviceToken).GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal(HttpStatusCode.OK, anonymous.StatusCode);
        Assert.Equal(Jpeg, await anonymous.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.OK, device.StatusCode);
        Assert.Equal(Jpeg, await device.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Turns_away_a_device_once_it_is_revoked()
    {
        CoverHostAnswers(HttpStatusCode.OK, Jpeg, "image/jpeg");
        var reader = fixture.ClientFor("revokes-a-cover-reading-kindle");
        var minted = await (await reader.PostAsJsonAsync("/api/devices", new { name = "Kindle" }))
            .Content.ReadFromJsonAsync<Minted>();
        await reader.DeleteAsync($"/api/devices/{minted!.Id}");

        var response = await fixture.ClientWithToken(minted.Token)
            .GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(fixture.CoverHosts.Requests);
    }

    [Fact]
    public async Task Holds_a_device_to_the_same_cover_hosts_and_images()
    {
        var device = fixture.ClientWithToken(await fixture.MintDeviceTokenAsync("kindle-reader", "Kindle"));

        CoverHostAnswers(HttpStatusCode.OK, Jpeg, "image/jpeg");
        var elsewhere = await device.GetAsync("/api/covers?url=" + Uri.EscapeDataString("https://internal.example/secret.png"));
        Assert.Equal(HttpStatusCode.BadRequest, elsewhere.StatusCode);
        Assert.Empty(fixture.CoverHosts.Requests);

        CoverHostAnswers(HttpStatusCode.OK, "<html>not a cover</html>"u8.ToArray(), "text/html");
        var notAnImage = await device.GetAsync($"/api/covers?url={Uri.EscapeDataString(GoogleCover)}");
        Assert.Equal(HttpStatusCode.BadGateway, notAnImage.StatusCode);
    }

    private sealed record Minted(Guid Id, string Token);
}
