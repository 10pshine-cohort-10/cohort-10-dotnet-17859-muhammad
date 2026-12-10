using System.Net;
using Docket.Tests.Infrastructure;
using FluentAssertions;

namespace Docket.Tests.Realtime;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RealtimeEndpointTests
{
    private readonly ApiFixture _fixture;

    public RealtimeEndpointTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Hub_negotiate_accepts_the_access_token_from_the_query_string()
    {
        var client = ApiTestClient.CreateClient(_fixture.Factory);
        var session = await client.RegisterAsync();

        var response = await client.PostAsync(
            $"/hubs/notifications/negotiate?negotiateVersion=1&access_token={Uri.EscapeDataString(session.AccessToken)}",
            content: null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("connectionToken");
        body.Should().Contain("connectionId");
    }

    [Fact]
    public async Task Hub_negotiate_rejects_anonymous_callers()
    {
        var client = ApiTestClient.CreateClient(_fixture.Factory);

        var response = await client.PostAsync(
            "/hubs/notifications/negotiate?negotiateVersion=1",
            content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
