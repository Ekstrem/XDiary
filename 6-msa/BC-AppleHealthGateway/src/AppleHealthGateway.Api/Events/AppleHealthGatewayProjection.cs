namespace AppleHealthGateway.Api.Events;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using AppleHealthGateway.Domain.Abstraction;
using AppleHealthGateway.Domain.Implementation;
using AppleHealthGateway.InternalContracts;

public static class AppleHealthGatewayProjection
{
    public static void ApplyVos(AppleImportReadModel m, IDictionary<string, IValueObject> vos)
    {
        if (vos.TryGetValue("Root", out var r) && r is IAppleImportRoot root) { m.ClientId = root.ClientId; m.SourceId = root.SourceId; }
        if (vos.TryGetValue("ImportConfig", out var c) && c is IImportConfig cfg) m.Metrics = cfg.Metrics;
        if (vos.TryGetValue("LastImport", out var li) && li is StringValueObject liv) m.LastImport = liv.Value;
        if (vos.TryGetValue("ProcessedFiles", out var pf) && pf is StringListValueObject pfv) m.ProcessedFiles = pfv.Value;
    }
}
