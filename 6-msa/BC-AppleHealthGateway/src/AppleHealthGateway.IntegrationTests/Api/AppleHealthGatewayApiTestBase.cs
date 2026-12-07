using System.Net;
using AppleHealthGateway.IntegrationTests.Infrastructure;
using Xunit;

namespace AppleHealthGateway.IntegrationTests.Api;

[Collection(AppleHealthGatewayApiCollectionDefinition.Name)]
public abstract class AppleHealthGatewayApiTestBase
{
    protected AppleHealthGatewayApiTestBase(AppleHealthGatewayApiFixture fixture) => Fixture = fixture;
    protected AppleHealthGatewayApiFixture Fixture { get; }
    protected bool Unavailable => !Fixture.Available;

    protected static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {body}");
    }
}
