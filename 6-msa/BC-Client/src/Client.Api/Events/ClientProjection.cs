namespace Client.Api.Events;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Client.Domain.Abstraction;
using Client.Domain.Implementation;
using Client.InternalContracts;

public static class ClientProjection
{
    // per-field: применяет только поля, которые реально есть в diff.
    public static void ApplyVos(ClientReadModel m, IDictionary<string, IValueObject> vos)
    {
        if (vos.TryGetValue("Root", out var r) && r is IClientRoot root) m.Phone = root.Phone;
        if (vos.TryGetValue("DisplayName", out var d) && d is StringValueObject dv) m.DisplayName = dv.Value;
        if (vos.TryGetValue("Gender", out var g) && g is StringValueObject gv) m.Gender = gv.Value;
        if (vos.TryGetValue("PhotoUrl", out var p) && p is NullableStringValueObject pv) m.PhotoUrl = pv.Value;
        if (vos.TryGetValue("Verified", out var v) && v is BoolValueObject vv) m.Verified = vv.Value;
    }
}
