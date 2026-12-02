using Xunit;

namespace Catalog.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class CatalogApiCollectionDefinition : ICollectionFixture<CatalogApiFixture>
{
    public const string Name = "catalog-api";
}
