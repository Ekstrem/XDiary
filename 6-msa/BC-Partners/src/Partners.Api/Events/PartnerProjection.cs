namespace Partners.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;
using Partners.Domain;
using Partners.Domain.Abstraction;
using Partners.Domain.Implementation;

public static class PartnerProjection
{
    /// <summary>DIFF проекции: null в поле = «не менялось» (TE-102 — не затираем пустым).</summary>
    public sealed record Diff(string? Name, string? Photo, string? Gender, string? Notes, Guid? ClientId, DateTime? DeletedAt);

    public static Diff? Project(IDomainEvent<IPartners> domainEvent)
    {
        var vos = domainEvent.ChangedValueObjects;
        if (vos is null || vos.Count == 0) return null;
        string? name = null, photo = null, gender = null, notes = null;
        Guid? clientId = null; DateTime? deletedAt = null;

        if (vos.TryGetValue("Root", out var r) && r is IPartnerRoot root) name = root.Name;
        if (vos.TryGetValue("Photo", out var p) && p is StringValueObject pv) photo = pv.Value;
        if (vos.TryGetValue("Gender", out var g) && g is StringValueObject gv) gender = gv.Value;
        if (vos.TryGetValue("Notes", out var n) && n is StringValueObject nv) notes = nv.Value;
        if (vos.TryGetValue("ClientId", out var c) && c is ClientIdValueObject cv) clientId = cv.Value;
        if (vos.TryGetValue("DeletedAt", out var d) && d is DeletedAtValueObject dv) deletedAt = dv.Value;

        return new Diff(name, photo, gender, notes, clientId, deletedAt);
    }
}
