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
            m.HasCredentials = !string.IsNullOrWhiteSpace(creds.ApiKey);
            // BE-178 шаг 5 фаза 1: read-store больше не получает новый plaintext-ключ.
            // Колонка остаётся до фазы 2 только ради обратной совместимости схемы.
            m.ApiKey = string.Empty;
            m.TokenExpiry = creds.TokenExpiry;
        }
        if (vos.TryGetValue("SyncConfig", out var sc) && sc is ISyncConfig cfg) { m.Metrics = cfg.Metrics; m.WindowDays = cfg.WindowDays; }
        if (vos.TryGetValue("LastSync", out var ls) && ls is StringValueObject lsv) m.LastSync = lsv.Value;
        if (vos.TryGetValue("LastSyncStartedAt", out var lss) && lss is StringValueObject lssv) m.LastSyncStartedAt = lssv.Value;
    }

    public static void ApplyJobVos(GarminSyncJobReadModel model, ISyncJob job, Guid aggregateId)
    {
        model.AggregateId = aggregateId;
        model.ClientId = job.ClientId;
        model.Status = job.Status;
        model.Mode = job.Mode;
        model.From = job.From;
        model.To = job.To;
        model.LoadedDays = job.LoadedDays;
        model.TotalDays = job.TotalDays;
        model.StartedAt = job.StartedAt;
        model.FinishedAt = job.FinishedAt;
        model.Error = job.Error;
    }
}
