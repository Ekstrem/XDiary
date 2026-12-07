using Xunit;

namespace Partners.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class PartnersApiCollectionDefinition : ICollectionFixture<PartnersApiFixture>
{
    public const string Name = "partners-api";
}
