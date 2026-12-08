namespace GarminGateway.Api.Events;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using GarminGateway.Domain.Abstraction;
using GarminGateway.Domain.Implementation;
using GarminGateway.InternalContracts;

public static class GarminGatewayProjection
{
    public static void ApplyVos(GarminSyncReadModel m, IDictionary<string, IValueObject> vos)
    {
        if (vos.TryGetValue("Root", out var r) && r is IGarminSyncRoot root) { m.ClientId = root.ClientId; m.SourceId = root.SourceId; }
        if (vos.TryGetValue("Credentials", out var cr) && cr is ICredentials creds)
        {
            m.ApiKey = creds.ApiKey;
            m.TokenExpiry = creds.TokenExpiry;
        }
        if (vos.TryGetValue("SyncConfig", out var sc) && sc is ISyncConfig cfg) { m.Metrics = cfg.Metrics; m.WindowDays = cfg.WindowDays; }
        if (vos.TryGetValue("LastSync", out var ls) && ls is StringValueObject lsv) m.LastSync = lsv.Value;
        if (vos.TryGetValue("LastSyncStartedAt", out var lss) && lss is StringValueObject lssv) m.LastSyncStartedAt = lssv.Value;
    }
}
