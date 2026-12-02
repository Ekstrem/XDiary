namespace Privacy.Api.Events;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Privacy.Domain.Abstraction;
using Privacy.Domain.Implementation;
using Privacy.InternalContracts;

public static class PrivacyProjection
{
    public static void ApplyVos(PinCredentialReadModel m, IDictionary<string, IValueObject> vos)
    {
        if (vos.TryGetValue("Root", out var r) && r is IPinCredentialRoot root)
        {
            m.ClientId = root.ClientId;
            m.SourceId = "pin";
            m.Salt = root.Salt;
            m.Hash = root.Hash;
            m.Iterations = root.Iterations;
        }
        if (vos.TryGetValue("Locked", out var l) && l is BoolValueObject lv) m.Locked = lv.Value;
    }
}
