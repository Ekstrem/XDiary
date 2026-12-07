using System.Data;
using DigiTFactory.Libraries.CommandRepository.Postgres;
using DigiTFactory.Libraries.CommandRepository.Postgres.Extensions;
using DigiTFactory.Libraries.ReadRepository.Postgres.Extensions;
using Partners.Domain;
using Partners.Domain.Abstraction;
using Partners.IntegrationTests.Infrastructure;
using Partners.InternalContracts;
using Partners.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Partners.IntegrationTests;

/// <summary>
/// BE-118 (создание объектов БД): EventStore + Command + Read мигрируются на СВЕЖЕМ Postgres —
/// «пустая база» теперь обеспечена конструкцией (BE-158, часть B): класс создаёт одноразовую базу
/// <see cref="PartnersTestDatabase"/> перед тестом и удаляет после, а не делит XDIARY_TEST_POSTGRES с остальными.
/// Гоняется там, где есть Postgres (env XDIARY_TEST_POSTGRES); без БД — пропуск.
/// </summary>
public sealed class DatabaseCreationTests : IAsyncLifetime
{
    private readonly ITestOutputHelper _out;
    private string _databaseName = string.Empty;

    public DatabaseCreationTests(ITestOutputHelper output) => _out = output;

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
    public void Migrate_CreatesSchema_OnFreshDatabase()
    {
        if (!PartnersTestDatabase.Available)
        {
            _out.WriteLine("SKIPPED: XDIARY_TEST_POSTGRES не задан — тест создания БД работает только там, где есть Postgres.");
            return;
        }

        var cs = PartnersTestDatabase.ConnectionStringFor(_databaseName);
        var services = new ServiceCollection();
        services.AddDbContext<EventStoreDbContext>(o => o.UseNpgsql(cs, x => x.MigrationsAssembly("Partners.Storage").EnableRetryOnFailure()));
        services.AddEventStorePostgres<IPartners, IPartnerAnemicModel>(
            cs,
            configureOptions: null,
            configureNpgsql: npgsql => npgsql.MigrationsAssembly("Partners.Storage").EnableRetryOnFailure());
        services.AddReadStorePostgres<IPartners, PartnersReadModel, ReadDbContext>(cs, null);
        services.AddDbContext<OutboxDbContext>(o => o.UseNpgsql(cs, o => o.EnableRetryOnFailure()));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        var es = sp.GetRequiredService<EventStoreDbContext>();
        es.Database.Migrate();
        Assert.Empty(es.Database.GetPendingMigrations());
        Assert.NotEmpty(es.Database.GetAppliedMigrations());

        var cmd = sp.GetRequiredService<OutboxDbContext>();
        cmd.Database.Migrate();
        Assert.Empty(cmd.Database.GetPendingMigrations());
        Assert.Contains("20261030112254_InitialCreate", cmd.Database.GetAppliedMigrations());
        Assert.True(TableExists(cmd, "partners"));

        var read = sp.GetRequiredService<ReadDbContext>();
        read.Database.Migrate();
        Assert.Empty(read.Database.GetPendingMigrations());
        Assert.Contains("20261105170447_AddReadStores", read.Database.GetAppliedMigrations());
        Assert.True(TableExists(read, "partners_read"));
    }

    private static bool TableExists(DbContext ctx, string table)
    {
        var conn = ctx.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open) conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = @t)";
        var p = cmd.CreateParameter();
        p.ParameterName = "t";
        p.Value = table;
        cmd.Parameters.Add(p);
        return (bool)cmd.ExecuteScalar()!;
    }
}
