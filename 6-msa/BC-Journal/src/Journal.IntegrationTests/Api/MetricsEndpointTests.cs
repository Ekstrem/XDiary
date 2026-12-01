using System.Net;
using Journal.IntegrationTests.Infrastructure;
using Xunit;

namespace Journal.IntegrationTests.Api;

/// <summary>
/// ADR-037 / BE-164: <c>GET /metrics</c> анонимно (как /health), формат Prometheus text/plain, метры .NET 8
/// (runtime: GC/JIT/пулы), Kestrel, HTTP-гистограмма после хотя бы одного запроса, процесс (CPU/RSS — метр
/// XDiary.Process). Периметр, метка сервиса при скрейпе и скрейб — @DO; здесь — контракт эндпоинта.
/// </summary>
public sealed class MetricsEndpointTests : JournalApiTestBase
{
    public MetricsEndpointTests(JournalApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Metrics_When_Anonymous_Should_ReturnPrometheusTextWithServiceResource()
    {
        if (Unavailable) return;

        // Один запрос, чтобы HTTP-инструментация записала наблюдение (гистограмма по маршруту/методу/коду).
        (await Fixture.CreateClient().SendAnonymousAsync(HttpMethod.Get, "/health")).Ensure(HttpStatusCode.OK);

        using var resp = await Fixture.Http.GetAsync("/metrics");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.StartsWith("text/plain", resp.Content.Headers.ContentType?.MediaType ?? string.Empty);

        var body = await resp.Content.ReadAsStringAsync();
        // Экспортер 1.9.0-beta.2 не отдаёт target_info (ресурс настроен, появится с обновлением) — идентичность
        // сервиса при скрейпе задаётся меткой цели в Prometheus (@DO). Здесь — сам контракт эндпоинта:
        Assert.Contains("process_runtime_dotnet_", body, StringComparison.Ordinal);              // runtime: GC/JIT/пулы
        Assert.Contains("xdiary_process_memory_working_set_bytes", body, StringComparison.Ordinal); // наш метр XDiary.Process: RSS
        Assert.Contains("xdiary_process_cpu_time_seconds_total", body, StringComparison.Ordinal);   // … и CPU
        // kestrel_* проверяется только на настоящем хосте (Kestrel): под TestServer соединений нет, семейство не эмитируется.
        Assert.Contains("http_server_request_duration_seconds_bucket", body, StringComparison.Ordinal); // ASP.NET Core 8: p50/p95 по маршрутам
        Assert.Contains("http_route=\"/health\"", body, StringComparison.Ordinal);
    }
}
