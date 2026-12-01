using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace XDiary.Contracts;

/// <summary>
/// ADR-037 (вариант C): метрики OpenTelemetry → <c>/metrics</c> (Prometheus-экспортер), **одна регистрация на BC**
/// — тот же принцип, что <c>UseXdiarySwagger</c>/<c>MapXdiaryVersion</c>: без второй регистрации рядом с ADR-014
/// (трассировка потом включается одной строкой в этом же helper). Первый набор — встроенные метры .NET 8:
/// HTTP (гистограмма по маршруту/методу/коду → p50/p95, доля 5xx), runtime (CPU/RSS/GC/пулы), Kestrel (соединения);
/// кастомные счётчики — не здесь (ADR-037 §3: ≤5, без PII; добавляются по калибровке).
/// </summary>
public static class MetricsExtensions
{
    public const string Route = "/metrics";

    /// <summary>Метр Kestrel (соединения) — в общий набор ASP.NET Core 8 не входит, подключается явно.</summary>
    private const string KestrelMeterName = "Microsoft.AspNetCore.Server.Kestrel";

    public static IOpenTelemetryBuilder AddXdiaryMetrics(this IServiceCollection services, string serviceName, string serviceVersion)
        => services
            .AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName, serviceVersion: serviceVersion))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(KestrelMeterName)
                .AddPrometheusExporter());

    /// <summary>
    /// <c>GET /metrics</c> анонимно, как <c>/health</c> (fallback-политика хоста требует пользователя на всех
    /// эндпоинтах). Периметр — внутренняя сеть: наружу Caddy/APIM его не маршрутизируют (@DO/@AR), в метриках
    /// нет идентификаторов пользователей (ADR-037 §3).
    /// </summary>
    public static IEndpointConventionBuilder MapXdiaryMetrics(this IEndpointRouteBuilder app)
        => app.MapPrometheusScrapingEndpoint(Route).AllowAnonymous();
}
