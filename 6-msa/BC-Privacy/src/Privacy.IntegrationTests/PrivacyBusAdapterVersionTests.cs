using XDiary.Contracts;
using DigiTFactory.Libraries.SeedWorks.Events;
using Privacy.Api.Events;
using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.EventBus.InMemory.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Privacy.Domain;
using Privacy.Domain.Abstraction;
using Privacy.Domain.Implementation;
using Privacy.DomainServices;
using Xunit;

public class PrivacyBusAdapterVersionTests
{
    [Fact]
    public async Task TwoCommands_WhenSavedTwice_ShouldProduceDistinctVersions()
    {
        var id = Guid.NewGuid();
        var command1 = CommandToAggregate.Commit(Guid.NewGuid(), "SetPin", "Privacy", 1);
        var command2 = CommandToAggregate.Commit(Guid.NewGuid(), "ChangePin", "Privacy", 2);
        var r1 = Aggregate.CreateInstance(new AnemicModel { Id = id, Version = 0 }).SetPin(Guid.NewGuid(), "salt", "hash", 100000, command1);
        var r2 = Aggregate.CreateInstance(r1.Model()).ChangePin("salt-2", "hash-2", 100000, command2);

        var store = new CountingStore();
        var sc = new ServiceCollection();
        sc.AddSingleton<IEventStoreRepository<IPrivacy, IPinCredentialAnemicModel>>(store);
        using var sp = sc.BuildServiceProvider();
        var handler = new PrivacyEventStoreHandler(sp.GetRequiredService<IServiceScopeFactory>());

        await handler.HandleAsync(r1.Event);
        await handler.HandleAsync(r2.Event);

        Assert.Equal(2, store.Saved.Count);
        Assert.Equal(command1.Version, r1.Model().Version);
        Assert.Equal(command2.Version, r2.Model().Version);
        Assert.Equal(r1.Event.Command.Version, store.Saved[0].Version);
        Assert.Equal(r2.Event.Command.Version, store.Saved[1].Version);
        Assert.True(store.Saved[1].Version > store.Saved[0].Version);
    }

    private sealed class CountingStore : IEventStoreRepository<IPrivacy, IPinCredentialAnemicModel>
    {
        public List<DomainEventEntry> Saved = new();
        public Task SaveEventAsync(DomainEventEntry entry, CancellationToken ct = default) { Saved.Add(entry); return Task.CompletedTask; }
        public Task SaveSnapshotAsync(Guid id, long version, string aggregateJson, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> GetEventCountAsync(Guid id, CancellationToken ct = default) => Task.FromResult(Saved.Count);
        public Task<List<IPinCredentialAnemicModel>> GetById(Guid id, CancellationToken ct = default) => Task.FromResult(new List<IPinCredentialAnemicModel>());
        public Task<IPinCredentialAnemicModel> GetByIdAndVersion(Guid id, long version, CancellationToken ct = default) => Task.FromResult<IPinCredentialAnemicModel>(null!);
        public Task<IPinCredentialAnemicModel> GetByCorrelationToken(Guid correlationToken, CancellationToken ct = default) => Task.FromResult<IPinCredentialAnemicModel>(null!);
    }
}
