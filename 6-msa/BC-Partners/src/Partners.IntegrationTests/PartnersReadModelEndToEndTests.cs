using Partners.Api.Events;
using Partners.Application;
using Partners.Application.Commands;
using Partners.Domain;
using Partners.Domain.Abstraction;
using Partners.DomainServices;
using Partners.IntegrationTests.Infrastructure;
using Partners.InternalContracts;
using Partners.Storage;
using DigiTFactory.Libraries.CommandRepository.Postgres.Extensions;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.EventBus.InMemory.Extensions;
using DigiTFactory.Libraries.ReadRepository.Postgres.Extensions;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XDiary.Contracts;
using Xunit;
using Xunit.Abstractions;

namespace Partners.IntegrationTests;

/// <summary>
/// BE-140 L4: сквозная проводка `command → event → bus → projection → read` для Partners на РЕАЛЬНОМ Postgres.
/// Главное — `ClientId` из актора доходит до read-модели.
/// BE-158 (часть B): своя одноразовая база на класс; BE-159 (тот же класс в Catalog/Client): регистрация
/// <see cref="AggregateCompletion"/> и миграция event store через тот же контейнер.
/// </summary>
public class PartnersReadModelEndToEndTests : IAsyncLifetime
{
    private readonly ITestOutputHelper _out;
    private string _databaseName = string.Empty;

    public PartnersReadModelEndToEndTests(ITestOutputHelper output) => _out = output;

    public async Task InitializeAsync()
    {
        if (!PartnersTestDatabase.Available) return;
        _databaseName = PartnersTestDatabase.NewDatabaseName();
        await PartnersTestDatabase.CreateAsync(_databaseName);
    }

    public async Task DisposeAsync()
    {
        if (PartnersTestDatabase.Available) await PartnersTestDatabase.DropAsync(_databaseName);
    }

    [Trait("Requires", "Postgres")]
    [Fact]
    public async Task Register_Then_Read_FromDb_KeepsClientId()
    {
        if (!PartnersTestDatabase.Available)
        {
            _out.WriteLine("SKIPPED: XDIARY_TEST_POSTGRES не задан — e2e работает только там, где есть Postgres.");
            return;
        }

        var cs = PartnersTestDatabase.ConnectionStringFor(_databaseName);
        var options = new DbContextOptionsBuilder<ReadDbContext>().UseNpgsql(cs, o => o.EnableRetryOnFailure()).Options;
        using (var migrate = new ReadDbContext(options)) migrate.Database.Migrate();

        var sc = new ServiceCollection();
        sc.AddLogging();
        sc.AddEventBusInMemory();
        sc.AddDbContext<DigiTFactory.Libraries.CommandRepository.Postgres.EventStoreDbContext>(
            o => o.UseNpgsql(cs, x => x.MigrationsAssembly("Partners.Storage").EnableRetryOnFailure()));
        sc.AddEventStorePostgres<IPartners, IPartnerAnemicModel>(
            cs,
            configureOptions: null,
            configureNpgsql: npgsql => npgsql.MigrationsAssembly("Partners.Storage").EnableRetryOnFailure());
        sc.AddScoped<IEventStoreRepository<IPartners, IPartnerAnemicModel>, PartnersEventSourcingRepository>();
        sc.AddScoped<IAnemicModelRepository<IPartners, IPartnerAnemicModel>, PartnersEventSourcingRepository>();
        sc.AddScoped<PartnersEventReplay>();
        // BE-149 (CommandRepository.Postgres 0.3.0): доменный rehydrator Full ES.
        sc.AddScoped<DigiTFactory.Libraries.CommandRepository.Postgres.Repositories.IEventStreamRehydrator<IPartners, IPartnerAnemicModel>, PartnersEventRehydrator>();
        sc.AddReadStorePostgres<IPartners, PartnersReadModel, ReadDbContext>(cs, null);
        sc.AddSingleton<Microsoft.EntityFrameworkCore.DbContextOptions>(sp => sp.GetRequiredService<Microsoft.EntityFrameworkCore.DbContextOptions<DigiTFactory.Libraries.CommandRepository.Postgres.EventStoreDbContext>>());
        sc.AddScoped<IAggregateProvider<IPartners, IPartnerAggregate>, AggregateProvider>();
        // BE-159: AggregateProvider и BusAdapter зависят от AggregateCompletion. В проде его регистрирует Autofac-модуль
        // DomainServices.RegisterDependencies, а тест собирает ServiceCollection вручную. Без этой строки:
        // "Unable to resolve service for type '...AggregateCompletion'". Тот же класс, что BE-156 в Journal.
        sc.AddScoped<AggregateCompletion>();
        sc.AddScoped<IObserver<AggregateResult<IPartners, IPartnerAnemicModel>>, BusAdapter>();

        var actor = new StubActor { ClientId = Guid.NewGuid() };
        sc.AddSingleton<IActorProvider>(actor);
        sc.AddSingleton<IPartnerEventPublisher, FakePublisher>();
        using var sp = sc.BuildServiceProvider();

        // BE-159: тест пишет через event store, поэтому на свежей базе нужно применить ВСЕ цепочки миграций,
        // а не только read (иначе 42P01 «отношение … DomainEvents не существует»). EventStoreDbContext требует
        // storeOptions из AddEventStorePostgres — вручную не собрать, поэтому миграции выполняем через контейнер теста.
        using (var esScope = sp.CreateScope())
        {
            esScope.ServiceProvider.GetRequiredService<DigiTFactory.Libraries.CommandRepository.Postgres.EventStoreDbContext>().Database.Migrate();
        }

        // ВНИМАНИЕ (BE-140, найдено тестом): PartnerEventHandler регистрируется AddSingleton,
        // а в ctor берёт scoped-зависимости — это класс BE-134 (долгоживущий DbContext).
        // Здесь собираем его с явными зависимостями из ОТДЕЛЬНОГО scope, чтобы e2e не зависел от этого дефекта
        // и чтобы фоновой projection не делила DbContext с чтением теста (BE-158: иначе поллинг ловит
        // «A second operation was started on this context instance before a previous operation completed»).
        using var handlerScope = sp.CreateScope();
        var hsp = handlerScope.ServiceProvider;
        var handler = new PartnerEventHandler(
            hsp.GetRequiredService<IEventStoreRepository<IPartners, IPartnerAnemicModel>>(),
            hsp.GetRequiredService<IReadModelStore<IPartners, PartnersReadModel>>(),
            hsp.GetRequiredService<IReadRepository<IPartners, PartnersReadModel>>(),
            hsp.GetRequiredService<IPartnerEventPublisher>(),
            hsp.GetRequiredService<IAnemicModelRepository<IPartners, IPartnerAnemicModel>>());
        sp.GetRequiredService<IEventBusConsumer>().Subscribe(handler);

        var partnerId = Guid.NewGuid();
        var cmd = new RegisterPartnerHandler(
            sp.GetRequiredService<IAggregateProvider<IPartners, IPartnerAggregate>>(),
            sp.GetRequiredService<IObserver<AggregateResult<IPartners, IPartnerAnemicModel>>>(),
            actor);
        var res = await cmd.Handle(new RegisterPartnerCommand(partnerId, "Аня"), default);
        Assert.True(res.IsSuccess());

        // Ждём появления в read-модели поллингом с условием; каждое чтение — из своего scope (свой DbContext).
        var deadline = DateTime.UtcNow.AddSeconds(5);
        PartnersReadModel? stored = null;
        while (stored is null && DateTime.UtcNow < deadline)
        {
            using var readScope = sp.CreateScope();
            stored = await readScope.ServiceProvider.GetRequiredService<IReadRepository<IPartners, PartnersReadModel>>().GetByIdAsync(partnerId, default);
            if (stored is null) await Task.Delay(100);
        }
        Assert.NotNull(stored);
        Assert.Equal("Аня", stored!.Name);
        Assert.Equal(actor.ClientId, stored.ClientId);
    }

    private sealed class StubActor : IActorProvider
    {
        public Guid ClientId { get; set; }
    }

    private sealed class FakePublisher : IPartnerEventPublisher
    {
        public Task PublishAsync(Guid id, string name, Guid? clientId, DateTime? deletedAt, CancellationToken ct = default)
            => Task.CompletedTask;
    }
}
