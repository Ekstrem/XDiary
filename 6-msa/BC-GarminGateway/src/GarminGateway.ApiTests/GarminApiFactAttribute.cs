using XDiary.Tests.E2E;
using Xunit;

namespace GarminGateway.ApiTests;

/// <summary>Живой Garmin→Journal тест: требует dev-стенд и реальный ключ из env, без значения в коде.</summary>
public sealed class GarminApiFactAttribute : FactAttribute
{
    public GarminApiFactAttribute()
    {
        if (!E2EInfra.Enabled)
            Skip = "XDIARY_E2E_BASE_URL не задан (нужен dev-стек).";
        else if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("XDIARY_E2E_GARMIN_KEY")))
            Skip = "XDIARY_E2E_GARMIN_KEY не задан; живой Garmin-тест выполняется только с ключом в dev-secrets.";
    }
}
