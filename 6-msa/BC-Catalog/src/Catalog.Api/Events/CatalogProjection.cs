namespace Catalog.Api.Events;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Catalog.Domain.Abstraction;
using Catalog.Domain.Implementation;
using Catalog.InternalContracts;

public static class CatalogProjection
{
    // per-field: применяет только поля, которые реально есть в diff (отсутствие ключа ≠ пропуск).
    public static void ApplyVos(CatalogReadModel m, IDictionary<string, IValueObject> vos)
    {
        if (vos.TryGetValue("Root", out var r) && r is ICatalogItemRoot root) { m.Kind = root.Kind; m.Name = root.Name; }
        if (vos.TryGetValue("ClientId", out var c) && c is ClientIdValueObject cv) m.ClientId = cv.Value;
        if (vos.TryGetValue("Photo", out var p) && p is StringValueObject pv) m.Photo = pv.Value;
        if (vos.TryGetValue("Notes", out var n) && n is StringValueObject nv) m.Notes = nv.Value;
        if (vos.TryGetValue("Brand", out var b) && b is StringValueObject bv) m.Brand = bv.Value;
        if (vos.TryGetValue("Archived", out var a) && a is BoolValueObject av) m.Archived = av.Value;
        if (vos.TryGetValue("FantasyPartner", out var f) && f is StringValueObject fv) m.FantasyPartner = fv.Value;
    }
}
