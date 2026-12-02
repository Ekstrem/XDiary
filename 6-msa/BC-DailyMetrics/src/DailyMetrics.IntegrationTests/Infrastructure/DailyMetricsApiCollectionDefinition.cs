using Xunit;

namespace DailyMetrics.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class DailyMetricsApiCollectionDefinition : ICollectionFixture<DailyMetricsApiFixture>
{
    public const string Name = "daily-metrics-api";
}
