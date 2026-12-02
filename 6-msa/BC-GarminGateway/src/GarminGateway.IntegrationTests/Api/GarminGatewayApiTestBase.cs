using System.Net;
using GarminGateway.IntegrationTests.Infrastructure;
using Xunit;

namespace GarminGateway.IntegrationTests.Api;

[Collection(GarminGatewayApiCollectionDefinition.Name)]
public abstract class GarminGatewayApiTestBase
{
    protected GarminGatewayApiTestBase(GarminGatewayApiFixture fixture) => Fixture = fixture;
    protected GarminGatewayApiFixture Fixture { get; }
    protected bool Unavailable => !Fixture.Available;

    protected static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {body}");
    }
}
