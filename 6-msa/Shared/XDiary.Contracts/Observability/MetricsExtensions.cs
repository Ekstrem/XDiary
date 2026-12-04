using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace XDiary.Contracts;

/// <summary>
/// ADR-037 (вариант C): метрики OpenTelemetry → <c>/metrics</c> (Prometheus-экспортер), **одна регистрация на BC**
/// — тот же принцип, что <c>UseXdiarySwagger</c>/<c>MapXdiaryVersion</c>: без второй регистрации рядом с ADR-014
/// (трассировка потом включается одной строкой в этом же helper). Набор: HTTP (гистограмма по маршруту/методу/коду
/// → p50/p95, доля 5xx), runtime (GC/JIT/пулы), Kestrel (соединения), процесс (CPU/RSS — два observable-счётчика
/// метра <c>XDiary.Process</c>, потому что Runtime 1.9.0 их не отдаёт, а официальная Instrumentation.Process —
/// только rc и тянет OTel ≥ 1.21 с M.E.* 11.x, несовместимую с DTF-пакетами; это 2 из ≤5 «кастомных»
/// ADR-037 §3, без PII).
/// </summary>
public static class MetricsExtensions
{
    public const string Route = "/metrics";

    /// <summary>Метр Kestrel (соединения) — в общий набор ASP.NET Core 8 не входит, подключается явно.</summary>
    private const string KestrelMeterName = "Microsoft.AspNetCore.Server.Kestrel";

    /// <summary>Наш метр процесса: CPU и RSS. Имена — с префиксом xdiary, чтобы не столкнуться с официальной
    /// Instrumentation.Process (dotnet.process.*), если она когда-нибудь станет доступной на нашей линии OTel.</summary>
    public const string ProcessMeterName = "XDiary.Process";
    public const string ProcessCpuMetric = "xdiary.process.cpu.time";                       // → xdiary_process_cpu_time_seconds_total
    public const string ProcessWorkingSetMetric = "xdiary.process.memory.working_set";      // → xdiary_process_memory_working_set_bytes

    private static readonly object ProcessMeterLock = new();
    private static Meter? _processMeter;

    /// <summary>
    /// Инструменты meter'а создаются **после** построения MeterProvider (hosted service стартует после
    /// <c>OpenTelemetryMetrics</c>, зарегистрированного <c>AddOpenTelemetry()</c> раньше): meter, созданный
    /// до слушателя, в этом SDK не слышен — проверено на настоящем хосте (метры отсутствовали в /metrics).
    /// </summary>
    internal static void EnsureProcessMeter()
    {
        if (_processMeter is not null) return;
        lock (ProcessMeterLock)
        {
            if (_processMeter is not null) return;
            var meter = new Meter(ProcessMeterName, typeof(MetricsExtensions).Assembly.GetName().Version?.ToString() ?? "1.0");
            meter.CreateObservableCounter(ProcessCpuMetric, () => UsingProcess(p => p.TotalProcessorTime.TotalSeconds), unit: "s",
                description: "Processor time consumed by the service process, seconds.");
            meter.CreateObservableGauge(ProcessWorkingSetMetric, () => UsingProcess(p => (long)p.WorkingSet64), unit: "By",
                description: "Physical memory used by the service process (working set), bytes.");
            _processMeter = meter;
        }
    }

    private static double UsingProcess(Func<Process, double> read)
    {
        using var process = Process.GetCurrentProcess();
        return read(process);
    }

    private sealed class ProcessMetricsHostedService : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            EnsureProcessMeter();
            DependencyMetrics.EnsureMeters();
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    public static IOpenTelemetryBuilder AddXdiaryMetrics(this IServiceCollection services, string serviceName, string serviceVersion)
    {
        var builder = services
            .AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName, serviceVersion: serviceVersion))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter("Npgsql")
                .AddMeter(KestrelMeterName)
                .AddMeter(ProcessMeterName)
                .AddMeter(DependencyMetrics.EventBusMeterName)
                .AddMeter(DependencyMetrics.ResilienceMeterName)
                // Npgsql 8.0.6 помечает pool_name полной connection string. Убираем её whitelist'ом:
                // pool_name может содержать Database/Username/Password, а для дашборда достаточно server.address.
                .AddView("db.client.*", new MetricStreamConfiguration
                {
                    TagKeys = new[] { "server.address", "server.port", "db.system.name", "state", "db.client.connection.state" }
                })
                .AddPrometheusExporter());

        // Регистрируется ПОСЛЕ AddOpenTelemetry(): hosted-сервисы стартуют по порядку регистрации,
        // значит наш meter создаётся уже при работающем слушателе SDK.
        services.AddHostedService<ProcessMetricsHostedService>();
        return builder;
    }

    /// <summary>
    /// <c>GET /metrics</c> анонимно, как <c>/health</c> (fallback-политика хоста требует пользователя на всех
    /// эндпоинтах). Периметр — внутренняя сеть: наружу Caddy/APIM его не маршрутизируют (@DO/@AR), в метриках
    /// нет идентификаторов пользователей (ADR-037 §3). Экспортер 1.9.0-beta.2 не отдаёт <c>target_info</c>
    /// (ресурс настроен — появится с обновлением экспортера), поэтому идентичность сервиса при скрейпе задаётся
    /// меткой цели в Prometheus (<c>service=&lt;имя в lock&gt;</c>) — @DO.
    /// </summary>
    public static IEndpointConventionBuilder MapXdiaryMetrics(this IEndpointRouteBuilder app)
        => app.MapPrometheusScrapingEndpoint(Route).AllowAnonymous();
}
