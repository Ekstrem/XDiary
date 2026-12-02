using System.Net;
using DailyMetrics.IntegrationTests.Infrastructure;
using Xunit;

namespace DailyMetrics.IntegrationTests.Api;

[Collection(DailyMetricsApiCollectionDefinition.Name)]
public abstract class DailyMetricsApiTestBase
{
    protected DailyMetricsApiTestBase(DailyMetricsApiFixture fixture) => Fixture = fixture;
    protected DailyMetricsApiFixture Fixture { get; }
    protected bool Unavailable => !Fixture.Available;

    protected static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {body}");
    }
}
