using DigiTFactory.Libraries.SeedWorks.Definition;

namespace Catalog.Domain;

/// <summary>Описание ограниченного контекста партнёров.</summary>
public class CatalogBoundedContextDescription : IBoundedContextDescription
{
    public string ContextName => "Catalog";
    public int MicroserviceVersion => 1;
}
