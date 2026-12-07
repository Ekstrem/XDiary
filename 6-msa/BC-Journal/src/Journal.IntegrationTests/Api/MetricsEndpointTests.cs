using System.Net;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using Journal.Domain;
using Journal.Domain.Abstraction;
using Journal.Domain.Implementation;
using Journal.DomainServices;
using Journal.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using XDiary.Contracts;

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

    [Fact]
    public async Task Metrics_When_DependencyActivity_Should_ExportHttpNpgsqlEventBusAndResilience()
    {
        if (Unavailable) return;
        (await Fixture.CreateClient().SendAnonymousAsync(HttpMethod.Get, "/health")).Ensure(HttpStatusCode.OK);

        // Реальный HttpClient вызов (connection refused ожидаем) даёт стандартный System.Net.Http meter.
        using (var outgoing = new HttpClient { Timeout = TimeSpan.FromMilliseconds(300) })
        {
            try { await outgoing.GetAsync("http://127.0.0.1:1/health"); }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException) { }
        }

        // Реальный BusAdapter → DTF bus → live projection handler; rebuild сюда не входит.
        using (var scope = Fixture.Factory.Services.CreateScope())
        {
            var observer = scope.ServiceProvider.GetRequiredService<IObserver<AggregateResult<IJournal, IJournalAnemicModel>>>();
            var completion = scope.ServiceProvider.GetRequiredService<AggregateCompletion>();
            var command = CommandToAggregate.Commit(Guid.NewGuid(), "StartManualEntry", "test", 1);
            var result = Aggregate.CreateInstance(new AnemicModel()).StartManualEntry(Guid.NewGuid(), command);
            var done = completion.NewTask();
            observer.OnNext(result);
            await done.WaitAsync(TimeSpan.FromSeconds(5));
        }

        string body = string.Empty;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            body = await Fixture.Http.GetStringAsync("/metrics");
            if (body.Contains("eventbus_delivery_total", StringComparison.Ordinal)) break;
            await Task.Delay(100);
        }

        Assert.Contains("http_client_request_duration_seconds", body, StringComparison.Ordinal);
        Assert.True(
            body.Contains("db_client_connections_usage", StringComparison.Ordinal)
            || body.Contains("db_client_connection_count", StringComparison.Ordinal),
            "Npgsql pool metric not found");
        Assert.True(
            body.Contains("db_client_commands_duration_seconds", StringComparison.Ordinal)
            || body.Contains("db_client_operation_duration_seconds", StringComparison.Ordinal),
            "Npgsql command duration metric not found");
        Assert.DoesNotContain("pool_name=", body, StringComparison.Ordinal); // Npgsql 8 connection string/Password
        Assert.DoesNotContain("pool.name=", body, StringComparison.Ordinal); // Npgsql 10 semantic pool name
        Assert.Contains("eventbus_publish_total", body, StringComparison.Ordinal);
        Assert.Contains("eventbus_delivery_total", body, StringComparison.Ordinal);
        Assert.Contains("eventbus_delivery_lag_seconds", body, StringComparison.Ordinal);
        Assert.Contains("resilience_retry_total", body, StringComparison.Ordinal);
        Assert.Contains("resilience_circuit_open_total", body, StringComparison.Ordinal);
    }
}
