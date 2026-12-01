using System.Net;
using Journal.IntegrationTests.Infrastructure;
using Xunit;

namespace Journal.IntegrationTests.Api;

/// <summary>
/// ADR-037 / BE-164: <c>GET /metrics</c> анонимно (как /health), формат Prometheus text/plain, ресурс сервиса
/// <c>target_info{service_name="journal", service_version=…}</c>, метры .NET 8 (runtime) и HTTP-гистограмма
/// после хотя бы одного запроса. Периметр и скрейп — @DO; здесь — контракт эндпоинта.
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
        Assert.Contains("target_info{", body, StringComparison.Ordinal);
        Assert.Contains("service_name=\"journal\"", body, StringComparison.Ordinal);
        Assert.Contains("service_version=\"", body, StringComparison.Ordinal);
        Assert.Contains("dotnet_", body, StringComparison.Ordinal);                       // runtime: GC/пулы/CPU/RSS
        Assert.Contains("http_server_request_duration_seconds_bucket", body, StringComparison.Ordinal); // ASP.NET Core 8: p50/p95 по маршрутам
    }
}
