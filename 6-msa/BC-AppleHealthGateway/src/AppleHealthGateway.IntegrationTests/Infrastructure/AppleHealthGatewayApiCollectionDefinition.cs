using Xunit;

namespace AppleHealthGateway.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class AppleHealthGatewayApiCollectionDefinition : ICollectionFixture<AppleHealthGatewayApiFixture>
{
    public const string Name = "apple-health-api";
}
