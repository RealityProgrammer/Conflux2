using Conflux.IntegrationTests.Infrastructure;
using System.Net;

namespace Conflux.IntegrationTests;

internal sealed class Test : TestsBase {
    [Test]
    public async Task Something() {
        var client = Factory.CreateClient();

        var response = await client.GetAsync("api/healthcheck");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
