using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;
using GarminGateway.Domain.Implementation;
using GarminGateway.Storage;
using XDiary.Contracts;
using Xunit;

namespace GarminGateway.IntegrationTests;

/// <summary>
/// BE-178 шаг 1: состояние агрегата обязано переживать replay из Event Store.
/// Регрессия, пойманная интеграционным прогоном: replay не знал про LastSyncStartedAt, восстановленный
/// агрегат «забывал» о запуске Sync, и троттлинг не срабатывал между HTTP-запросами, хотя доменные
/// тесты были зелёными. Тест закрывает класс: каждый VO из GetValueObjects должен восстанавливаться.
/// </summary>
public sealed class GarminGatewayReplayTests
{
    private static DomainEventEntry Entry(Guid id, long version, IDictionary<string, IValueObject> vos)
        => new()
        {
            Id = id,
            Version = version,
            CorrelationToken = Guid.NewGuid(),
            ChangedValueObjectsJson = string.Empty,
            Result = "Success",
        };

    [Fact]
    public void Replay_WhenSyncStarted_ShouldRestoreLastSyncStartedAt()
    {
        var id = Guid.NewGuid();
        var startedAt = DateTimeOffset.UtcNow.AddSeconds(-10).ToString("o");

        var m = new AnemicModel { Id = id };
        m = GarminGatewayEventReplay.Apply(m, new Dictionary<string, IValueObject>
        {
            ["LastSyncStartedAt"] = new StringValueObject(startedAt),
            ["LastSync"] = new StringValueObject(string.Empty),
        }, Entry(id, 2, null!));

        Assert.Equal(startedAt, m.LastSyncStartedAt);
        Assert.Equal(2, m.Version);
    }

    [Fact]
    public void Replay_WhenRestoringThrottledAggregate_ShouldKeepThrottleActive()
    {
        // Сквозная проверка правила: после replay агрегат по-прежнему знает, что Sync недавно запускался.
        var id = Guid.NewGuid();
        var recent = DateTimeOffset.UtcNow.AddSeconds(-30).ToString("o");
        var m = GarminGatewayEventReplay.Apply(new AnemicModel { Id = id }, new Dictionary<string, IValueObject>
        {
            ["LastSyncStartedAt"] = new StringValueObject(recent),
        }, Entry(id, 1, null!));

        var aggregate = Aggregate.CreateInstance(m);

        Assert.InRange(aggregate.SyncRetryAfterSeconds, 1, 300);
    }

    [Fact]
    public void Replay_WhenEventLacksLastSyncStartedAt_ShouldLeaveItEmpty()
    {
        // Старые события, записанные до BE-178, не содержат ключа: replay обязан оставить значение пустым,
        // а не упасть и не выдумать дату — иначе клиент получит ложный 429 после обновления.
        var id = Guid.NewGuid();

        var m = GarminGatewayEventReplay.Apply(new AnemicModel { Id = id }, new Dictionary<string, IValueObject>
        {
            ["LastSync"] = new StringValueObject("2026-01-01T00:00:00.0000000+00:00"),
        }, Entry(id, 1, null!));

        Assert.Equal(string.Empty, m.LastSyncStartedAt);
        Assert.Null(m.CurrentJob);
        Assert.Equal(0, Aggregate.CreateInstance(m).SyncRetryAfterSeconds);
    }

    [Fact]
    public void Replay_WhenEveryValueObjectPresent_ShouldRestoreAllState()
    {
        // Каждый ключ GetValueObjects() проходит через replay — защита от повторения того же пропуска
        // со следующим добавленным VO.
        var id = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        var model = Aggregate.CreateInstance(new AnemicModel { Id = id })
            .Connect(clientId, Credentials.CreateInstance("key", "token", "2999-01-01T00:00:00+00:00"),
                global::AggregateTestCommand.Create("Connect"))
            .Model();
        var synced = Aggregate.CreateInstance(model)
            .Sync(SyncConfig.CreateInstance(new[] { "hr" }, 30), global::AggregateTestCommand.Create("Sync"))
            .Model();

        var vos = new Dictionary<string, IValueObject>(synced.GetValueObjects());
        var restored = GarminGatewayEventReplay.Apply(new AnemicModel { Id = id }, vos, Entry(id, 2, null!));

        Assert.Equal(clientId, restored.Root.ClientId);
        Assert.Equal(synced.Credentials.ApiKey, restored.Credentials.ApiKey);
        Assert.Equal(synced.SyncConfig.Metrics, restored.SyncConfig.Metrics);
        Assert.Equal(synced.LastSync, restored.LastSync);
        Assert.Equal(synced.LastSyncStartedAt, restored.LastSyncStartedAt);
        Assert.Equal(synced.CurrentJob?.JobId, restored.CurrentJob?.JobId);
        Assert.Equal(synced.CurrentJob?.Mode, restored.CurrentJob?.Mode);
        Assert.Equal(synced.CurrentJob?.From, restored.CurrentJob?.From);
        Assert.Equal(synced.CurrentJob?.To, restored.CurrentJob?.To);
    }
}
