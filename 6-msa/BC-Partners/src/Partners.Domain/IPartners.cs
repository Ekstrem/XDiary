using DigiTFactory.Libraries.SeedWorks.Definition;

namespace Partners.Domain;

/// <summary>
/// Ограниченный контекст «Партнёры».
/// Единственный агрегат контекста — Partner (профиль партнёра).
/// </summary>
public interface IPartners : IBoundedContext { }
