namespace DailyMetrics.Api.Events;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DailyMetrics.Domain.Abstraction;
using DailyMetrics.Domain.Implementation;
using DailyMetrics.InternalContracts;

public static class DailyMetricsProjection
{
    public static void ApplyVos(DailyMetricsReadModel m, IDictionary<string, IValueObject> vos)
    {
        if (vos.TryGetValue("Root", out var r) && r is IDailyMetricsRoot root) m.Date = root.Date;
        if (vos.TryGetValue("Stress", out var s) && s is IntValueObject sv) m.Stress = sv.Value;
        if (vos.TryGetValue("RestingHr", out var hr) && hr is IntValueObject hrv) m.RestingHr = hrv.Value;
        if (vos.TryGetValue("Hrv", out var hv) && hv is IntValueObject hvv) m.Hrv = hvv.Value;
        if (vos.TryGetValue("Sleep", out var sl) && sl is ISleep sleep)
        {
            m.SleepScore = sleep.Score;
            m.SleepDurationMin = sleep.DurationMin;
            m.SleepDeepMin = sleep.DeepMin;
            m.SleepLightMin = sleep.LightMin;
            m.SleepRemMin = sleep.RemMin;
            m.SleepAwakeMin = sleep.AwakeMin;
        }
        if (vos.TryGetValue("ClientId", out var c) && c is ClientIdValueObject cv) m.ClientId = cv.Value;
    }
}
