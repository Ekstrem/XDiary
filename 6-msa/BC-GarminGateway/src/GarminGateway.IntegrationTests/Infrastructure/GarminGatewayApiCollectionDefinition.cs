using Xunit;

namespace GarminGateway.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class GarminGatewayApiCollectionDefinition : ICollectionFixture<GarminGatewayApiFixture>
{
    public const string Name = "garmin-api";
}
