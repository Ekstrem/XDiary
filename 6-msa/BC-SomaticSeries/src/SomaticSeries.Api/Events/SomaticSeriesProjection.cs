namespace SomaticSeries.Api.Events;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using SomaticSeries.Domain.Abstraction;
using SomaticSeries.Domain.Implementation;
using SomaticSeries.InternalContracts;

public static class SomaticSeriesProjection
{
    public static void ApplyVos(SomaticSeriesReadModel m, IDictionary<string, IValueObject> vos)
    {
        if (vos.TryGetValue("Root", out var r) && r is ISomaticPointRoot root) m.T = root.T;
        if (vos.TryGetValue("Hr", out var h) && h is IntValueObject hv) m.Hr = hv.Value;
        if (vos.TryGetValue("BodyBattery", out var b) && b is IntValueObject bv) m.BodyBattery = bv.Value;
        if (vos.TryGetValue("ClientId", out var c) && c is ClientIdValueObject cv) m.ClientId = cv.Value;
    }
}
