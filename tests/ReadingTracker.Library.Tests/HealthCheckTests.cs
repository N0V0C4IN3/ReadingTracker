using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ReadingTracker.Library.Tests;

[Collection(LibraryApiCollection.Name)]
public sealed class HealthCheckTests(LibraryApiFixture fixture)
{
    [Fact]
    public async Task Reports_healthy_when_the_service_can_reach_its_own_database()
    {
        var client = fixture.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var health = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", health.GetProperty("status").GetString());
        // The build's own version, as tools/version.sh stamped it (0.0.0-dev in a build without).
        Assert.Matches(@"^\d+\.\d+\.\d+", health.GetProperty("version").GetString());
    }

    [Fact]
    public async Task Stays_healthy_when_catalog_cannot_be_reached()
    {
        // Library's own health does not depend on Catalog: a Catalog outage should degrade
        // book details, never take this service down.
        fixture.Catalog.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        var response = await fixture.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
