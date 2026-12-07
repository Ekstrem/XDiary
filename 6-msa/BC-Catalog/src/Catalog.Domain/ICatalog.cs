using DigiTFactory.Libraries.SeedWorks.Definition;

namespace Catalog.Domain;

/// <summary>
/// Ограниченный контекст «Партнёры».
/// Единственный агрегат контекста — CatalogItem (профиль партнёра).
/// </summary>
public interface ICatalog : IBoundedContext { }
