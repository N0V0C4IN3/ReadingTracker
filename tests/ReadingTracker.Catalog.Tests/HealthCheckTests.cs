using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ReadingTracker.Catalog.Tests;

[Collection(CatalogApiCollection.Name)]
public sealed class HealthCheckTests(CatalogApiFixture fixture)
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
}
