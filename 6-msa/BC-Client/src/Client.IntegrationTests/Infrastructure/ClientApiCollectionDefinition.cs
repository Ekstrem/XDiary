using Xunit;

namespace Client.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class ClientApiCollectionDefinition : ICollectionFixture<ClientApiFixture>
{
    public const string Name = "client-api";
}
