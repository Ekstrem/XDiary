using System.Diagnostics;
using System.Reflection;
using DigiTFactory.Libraries.CommandRepository.Postgres;
using DigiTFactory.Libraries.CommandRepository.Postgres.Configuration;
using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Extensions;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.EventBus.Postgres;
using DigiTFactory.Libraries.EventBus.Postgres.Extensions;
using DigiTFactory.Libraries.SeedWorks.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace NetBugRepro;

public class PostgresTests
{
    private const string Port = "55432";

    private static string Cs(string db) => $"Host=127.0.0.1;Port={Port};Database={db};Username=postgres";

    private static async Task EnsureDatabaseAsync(string db)
    {
        if (Environment.GetEnvironmentVariable("PROBE_PG") is null)
            throw new InvalidOperationException("Стенд: ожидает локальный PostgreSQL на 127.0.0.1:" + Port);

        await using var conn = new NpgsqlConnection(Cs("postgres"));
        await conn.OpenAsync();
        await using (var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @n", conn))
        {
            exists.Parameters.AddWithValue("n", db);
            if (await exists.ExecuteScalarAsync() is not null) return;
        }

        await using var create = new NpgsqlCommand($"CREATE DATABASE {db}", conn);
        await create.ExecuteNonQueryAsync();
    }

    private static DomainEventEntry Entry(Guid id, long version)
        => new()
        {
            Id = id,
            Version = version,
            CorrelationToken = Guid.NewGuid(),
            BoundedContext = "Probe",
            CommandName = "AddPartner",
            SubjectName = "Probe",
            ChangedValueObjectsJson = "{\"Partner\":{\"Value\":\"Ivanov\"}}",
            Result = "Success",
            CreatedAt = DateTime.UtcNow
        };

    private sealed class NoRehydrator : IEventStreamRehydrator<IProbe, ProbeModel>
    {
        public IReadOnlyList<ProbeModel> Rehydrate(IReadOnlyList<DomainEventEntry> events) => Array.Empty<ProbeModel>();
    }

    // ---------- NET-04: Postgres outbox ----------

    [Fact]
    public async Task NET04_PublishedEvent_MustBeDispatchedAndProcessed()
    {
        await EnsureDatabaseAsync("probe_outbox");

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(new FileLoggerProvider(Probe.LogPath)));
        services.AddEventBusPostgres(o =>
        {
            o.ConnectionString = Cs("probe_outbox");
            o.PollingInterval = TimeSpan.FromSeconds(1);
            o.BatchSize = 10;
        });
        await using var sp = services.BuildServiceProvider();

        var hosted = sp.GetServices<IHostedService>().Single();
        await hosted.StartAsync(CancellationToken.None);
        await sp.GetRequiredService<IEventBus>().PublishAsync(Probe.NewEvent());
        await Task.Delay(TimeSpan.FromSeconds(7));

        await using (var conn = new NpgsqlConnection(Cs("probe_outbox")))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(
                "SELECT count(*), count(*) FILTER (WHERE processed_at IS NULL) FROM public.domain_events_outbox", conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            await reader.ReadAsync();

            var lines = File.Exists(Probe.LogPath) ? await File.ReadAllLinesAsync(Probe.LogPath) : Array.Empty<string>();
            var errors = lines.Where(l => l.Contains("[Error]", StringComparison.Ordinal)).ToList();
            Probe.Record($"NET-04 EventBus.Postgres {typeof(PostgresEventBus).Assembly.GetName().Version}, outbox после 7 с: " +
                         $"rows={reader.GetInt64(0)}, unprocessed={reader.GetInt64(1)}, error-строк лога={errors.Count}");
            foreach (var e in errors.Take(2)) Probe.Record("NET-04   лог: " + e);

            Assert.Equal(1, reader.GetInt64(0));
            Assert.Equal(0, reader.GetInt64(1));
        }

        await hosted.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task NET04_StopAsync_MustOwnThePollingLoop()
    {
        await EnsureDatabaseAsync("probe_outbox_stop");

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(new FileLoggerProvider(Probe.LogPath)));
        services.AddEventBusPostgres(o => { o.ConnectionString = Cs("probe_outbox_stop"); o.PollingInterval = TimeSpan.FromSeconds(1); });
        await using var sp = services.BuildServiceProvider();

        var hosted = sp.GetServices<IHostedService>().Single();
        await hosted.StartAsync(CancellationToken.None);

        var field = hosted.GetType().GetField("_pollingTask", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var task = (Task?)field.GetValue(hosted);
        var isTaskOfTask = task is Task<Task>;

        var sw = Stopwatch.StartNew();
        await hosted.StopAsync(CancellationToken.None);
        sw.Stop();

        Probe.Record($"NET-04 hosted service {hosted.GetType().FullName}: поле _pollingTask = Task<Task>? {isTaskOfTask}; " +
                     $"StopAsync вернулся за {sw.ElapsedMilliseconds} мс; outer status={task?.Status}");
        Assert.False(isTaskOfTask, "Task.Factory.StartNew(async-лямбда) даёт Task<Task>: await внешней задачи не ждёт цикл опроса");
    }

    // ---------- NET-05: стратегии хранилища ----------

    private static async Task<ServiceProvider> BuildStoreAsync(string db, EventStoreStrategy strategy, int interval = 10)
    {
        await EnsureDatabaseAsync(db);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IEventStreamRehydrator<IProbe, ProbeModel>>(new NoRehydrator());
        services.AddEventStorePostgres<IProbe, ProbeModel>(Cs(db), o => { o.Strategy = strategy; o.SnapshotInterval = interval; });
        var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();
        await scope.ServiceProvider.GetRequiredService<EventStoreDbContext>().Database.EnsureCreatedAsync();
        return sp;
    }

    [Fact]
    public async Task NET05_SnapshotAfterN_MustCreateSnapshotAndRead()
    {
        await using var sp = await BuildStoreAsync("probe_es_snapshot", EventStoreStrategy.SnapshotAfterN, interval: 2);
        using var scope = sp.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IEventStoreRepository<IProbe, ProbeModel>>();
        var ctx = scope.ServiceProvider.GetRequiredService<EventStoreDbContext>();
        var id = Guid.NewGuid();

        await repo.SaveEventAsync(Entry(id, 1));
        await repo.SaveEventAsync(Entry(id, 2));

        var events = await repo.GetEventCountAsync(id);
        var snapshots = await ctx.Snapshots.CountAsync(s => s.Id == id);
        var models = await repo.GetById(id, CancellationToken.None);

        Probe.Record($"NET-05 SnapshotAfterN (SnapshotInterval=2), CommandRepository.Postgres " +
                     $"{typeof(EventStoreDbContext).Assembly.GetName().Version}: events={events}, snapshotsCreated={snapshots}, " +
                     $"GetById вернул моделей={models.Count}");
        Assert.Equal(2, events);
        Assert.Equal(1, snapshots);
        Assert.NotEmpty(models);
    }

    [Fact]
    public async Task NET05_StateOnly_MustStoreAndReadAggregate()
    {
        await using var sp = await BuildStoreAsync("probe_es_state", EventStoreStrategy.StateOnly);
        using var scope = sp.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IEventStoreRepository<IProbe, ProbeModel>>();
        var ctx = scope.ServiceProvider.GetRequiredService<EventStoreDbContext>();
        var id = Guid.NewGuid();

        await repo.SaveEventAsync(Entry(id, 1));

        var state = await ctx.AggregateStates.AsNoTracking().SingleAsync(s => s.Id == id);
        var models = await repo.GetById(id, CancellationToken.None);

        Probe.Record($"NET-05 StateOnly: сохранённый AggregateJson={state.AggregateJson}; GetById вернул моделей={models.Count}");
        Assert.NotEmpty(models);
    }

    [Fact]
    public async Task NET05_FullES_DuplicateVersion_ExceptionType_Recorder()
    {
        await using var sp = await BuildStoreAsync("probe_es_full", EventStoreStrategy.FullEventSourcing);
        using var scope = sp.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IEventStoreRepository<IProbe, ProbeModel>>();
        var id = Guid.NewGuid();

        // Два разных scope = два разных DbContext, как два параллельных запроса: вторая вставка должна дойти до БД,
        // а не споткнуться о change tracker первого контекста.
        using (var first = sp.CreateScope())
            await first.ServiceProvider.GetRequiredService<IEventStoreRepository<IProbe, ProbeModel>>().SaveEventAsync(Entry(id, 5));
        string outcome;
        try
        {
            using var second = sp.CreateScope();
            await second.ServiceProvider.GetRequiredService<IEventStoreRepository<IProbe, ProbeModel>>().SaveEventAsync(Entry(id, 5));
            outcome = "second insert SUCCEEDED";
        }
        catch (Exception ex)
        {
            outcome = $"second insert threw {ex.GetType().Name} (is DbUpdateException={ex is DbUpdateException}); " +
                      $"inner={(ex.InnerException?.GetType().Name ?? "-")};" +
                      $" message={First(ex.InnerException?.Message ?? ex.Message, 160)}";
        }

        Probe.Record($"NET-05 FullES, повторный (Id, Version=5): {outcome}");
    }

    private static string First(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}
