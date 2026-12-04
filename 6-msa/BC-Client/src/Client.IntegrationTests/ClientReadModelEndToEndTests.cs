using Client.Api.Events;
using Client.Application.Abstraction;
using Client.Application.Commands;
using Client.Domain;
using Client.Domain.Abstraction;
using Client.Domain.Implementation;
using Client.DomainServices;
using Client.InternalContracts;
using Client.Storage;
using DigiTFactory.Libraries.CommandRepository.Postgres.Extensions;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.EventBus.InMemory.Extensions;
using DigiTFactory.Libraries.ReadRepository.Postgres.Extensions;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using XDiary.Contracts;
using Xunit;
using Xunit.Abstractions;

namespace Client.IntegrationTests;

/// <summary>
/// BE-140 L4: сквозная проводка `command → event → bus → projection → read` для Client на РЕАЛЬНОМ Postgres.
/// </summary>
public class ClientReadModelEndToEndTests
{
    private const string Phone = "+79000000000";
    private readonly ITestOutputHelper _out;
    public ClientReadModelEndToEndTests(ITestOutputHelper output) => _out = output;

    [Trait("Requires", "Postgres")]
    [Fact]
    public async Task Register_Then_Read_FromDb()
    {
        var cs = Environment.GetEnvironmentVariable("XDIARY_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(cs))
        {
            _out.WriteLine("SKIPPED: XDIARY_TEST_POSTGRES не задан — e2e работает только в CI.");
            return;
        }

        var options = new DbContextOptionsBuilder<ReadDbContext>().UseNpgsql(cs, o => o.EnableRetryOnFailure()).Options;
        using (var migrate = new ReadDbContext(options)) migrate.Database.Migrate();

        var sc = new ServiceCollection();
        sc.AddLogging();
        sc.AddEventBusInMemory();
        sc.AddDbContext<DigiTFactory.Libraries.CommandRepository.Postgres.EventStoreDbContext>(
            o => o.UseNpgsql(cs, x => x.MigrationsAssembly("Client.Storage").EnableRetryOnFailure()));
        sc.AddEventStorePostgres<IClients, IClientAnemicModel>(
            cs,
            configureOptions: null,
            configureNpgsql: npgsql => npgsql.MigrationsAssembly("Client.Storage").EnableRetryOnFailure());
        sc.AddScoped<IEventStoreRepository<IClients, IClientAnemicModel>, ClientEventSourcingRepository>();
        sc.AddScoped<IAnemicModelRepository<IClients, IClientAnemicModel>, ClientEventSourcingRepository>();
        sc.AddScoped<ClientEventReplay>();
        // BE-149 (CommandRepository.Postgres 0.3.0): доменный rehydrator Full ES.
        sc.AddScoped<DigiTFactory.Libraries.CommandRepository.Postgres.Repositories.IEventStreamRehydrator<IClients, IClientAnemicModel>, ClientEventRehydrator>();
        sc.AddReadStorePostgres<IClients, ClientReadModel, ReadDbContext>(cs, null);
        sc.AddSingleton<Microsoft.EntityFrameworkCore.DbContextOptions>(sp => sp.GetRequiredService<Microsoft.EntityFrameworkCore.DbContextOptions<DigiTFactory.Libraries.CommandRepository.Postgres.EventStoreDbContext>>());
        sc.AddScoped<IAggregateProvider<IClients, IClientAggregate>, AggregateProvider>();
        // BE-159: AggregateProvider и BusAdapter зависят от AggregateCompletion. В проде его регистрирует Autofac-модуль
        // DomainServices.RegisterDependencies, а тест собирает ServiceCollection вручную. Без этой строки:
        // "Unable to resolve service for type '...AggregateCompletion'". Тот же класс, что BE-156 в Journal.
        sc.AddScoped<Client.DomainServices.AggregateCompletion>();
        sc.AddScoped<IObserver<AggregateResult<IClients, IClientAnemicModel>>, BusAdapter>();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        sc.AddSingleton<IConfiguration>(config);
        sc.AddSingleton<IOtpSender, FakeOtpSender>();
        sc.AddSingleton<IOtpRateLimiter, FakeRateLimiter>();
        sc.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        using var sp = sc.BuildServiceProvider();
        // BE-159: тест пишет через event store, поэтому на свежей базе нужно применить ВСЕ цепочки миграций,
        // а не только read (иначе 42P01 «отношение Commands.DomainEvents не существует»).
        // EventStoreDbContext требует storeOptions из AddEventStorePostgres — вручную не собрать,
        // поэтому миграции выполняем через тот же контейнер, что и сам тест.
        using (var esScope = sp.CreateScope())
        {
            esScope.ServiceProvider.GetRequiredService<DigiTFactory.Libraries.CommandRepository.Postgres.EventStoreDbContext>().Database.Migrate();
        }

        var handler = new ClientEventHandler(sp.GetRequiredService<IServiceScopeFactory>());
        sp.GetRequiredService<IEventBusConsumer>().Subscribe(handler);

        var cmd = new RegisterClientHandler(
            sp.GetRequiredService<IAggregateProvider<IClients, IClientAggregate>>(),
            sp.GetRequiredService<IObserver<AggregateResult<IClients, IClientAnemicModel>>>(),
            sp.GetRequiredService<IReadRepository<IClients, ClientReadModel>>(),
            sp.GetRequiredService<IOtpSender>(),
            sp.GetRequiredService<IOtpRateLimiter>(),
            config,
            sp.GetRequiredService<ILogger<RegisterClientHandler>>());
        var res = await cmd.Handle(new RegisterClientCommand(Phone), default);
        Assert.True(res.Result.IsSuccess());

        await Task.Delay(700);

        var repo = sp.GetRequiredService<IReadRepository<IClients, ClientReadModel>>();
        var stored = await repo.GetByIdAsync(res.Result.Model().Id, default);
        Assert.NotNull(stored);
        Assert.Equal(Phone, stored!.Phone);
    }

    private sealed class FakeOtpSender : IOtpSender
    {
        public Task<bool> SendAsync(string phone, string code, CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class FakeRateLimiter : IOtpRateLimiter
    {
        public bool TryAcquire(string key, DateTime now) => true;
    }
}
