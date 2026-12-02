using XDiary.Contracts;
using GarminGateway.Api.Events;
using DigiTFactory.Libraries.CommandRepository.Postgres.Entities;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.EventBus.InMemory.Extensions;
using Microsoft.Extensions.DependencyInjection;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;
using GarminGateway.Domain.Implementation;
using GarminGateway.DomainServices;
using Xunit;

public class GarminGatewayBusAdapterVersionTests
{
    [Fact]
    public async Task TwoCommands_WhenSavedTwice_ShouldProduceDistinctVersions()
    {
        var id = Guid.NewGuid();
        var r1 = Aggregate.CreateInstance(new AnemicModel { Id = id }).Connect(Guid.NewGuid(), Credentials.CreateInstance("GCDC_x", "token-1", "2027-01-01T00:00"), global::AggregateTestCommand.Create("Connect", 1));
        var r2 = Aggregate.CreateInstance(r1.Model()).FetchActivities(global::AggregateTestCommand.Create("FetchActivities", 2));

        var store = new CountingStore();
        var sc = new ServiceCollection();
        sc.AddSingleton<IEventStoreRepository<IGarminGateway, IGarminGatewayAnemicModel>>(store);
        using var sp = sc.BuildServiceProvider();
        var handler = new GarminGatewayEventStoreHandler(sp.GetRequiredService<IServiceScopeFactory>());

        await handler.HandleAsync(r1.Event);
        await handler.HandleAsync(r2.Event);

        Assert.Equal(2, store.Saved.Count);
        Assert.Equal(r1.Event.Command.Version, store.Saved[0].Version);
        Assert.Equal(r2.Event.Command.Version, store.Saved[1].Version);
        Assert.True(store.Saved[1].Version > store.Saved[0].Version);
    }

    private sealed class CountingStore : IEventStoreRepository<IGarminGateway, IGarminGatewayAnemicModel>
    {
        public List<DomainEventEntry> Saved = new();
        public Task SaveEventAsync(DomainEventEntry entry, CancellationToken ct = default) { Saved.Add(entry); return Task.CompletedTask; }
        public Task SaveSnapshotAsync(Guid id, long version, string aggregateJson, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> GetEventCountAsync(Guid id, CancellationToken ct = default) => Task.FromResult(Saved.Count);
        public Task<List<IGarminGatewayAnemicModel>> GetById(Guid id, CancellationToken ct = default) => Task.FromResult(new List<IGarminGatewayAnemicModel>());
        public Task<IGarminGatewayAnemicModel> GetByIdAndVersion(Guid id, long version, CancellationToken ct = default) => Task.FromResult<IGarminGatewayAnemicModel>(null!);
        public Task<IGarminGatewayAnemicModel> GetByCorrelationToken(Guid correlationToken, CancellationToken ct = default) => Task.FromResult<IGarminGatewayAnemicModel>(null!);
    }
}