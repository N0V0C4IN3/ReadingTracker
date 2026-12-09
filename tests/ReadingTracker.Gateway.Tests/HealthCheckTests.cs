using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ReadingTracker.Gateway.Tests;

[Collection(GatewayCollection.Name)]
public sealed class HealthCheckTests(GatewayFixture fixture)
{
    [Fact]
    public async Task Says_which_build_it_is_in_its_health_check()
    {
        var response = await fixture.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var health = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", health.GetProperty("status").GetString());
        // The build's own version, as tools/version.sh stamped it (0.0.0-dev in a build without).
        Assert.Matches(@"^\d+\.\d+\.\d+", health.GetProperty("version").GetString());
    }
}
