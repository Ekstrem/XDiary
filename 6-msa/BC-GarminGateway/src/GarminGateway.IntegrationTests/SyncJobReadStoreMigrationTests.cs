using DigiTFactory.Libraries.ReadRepository.Postgres.Extensions;
using GarminGateway.Domain;
using GarminGateway.InternalContracts;
using GarminGateway.IntegrationTests.Infrastructure;
using GarminGateway.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace GarminGateway.IntegrationTests;

/// <summary>
/// BE-178 шаг 3: новые read-таблицы не должны терять существующие garmin_sync_read данные.
/// Переход проверяется из реального предыдущего состояния (_AddLastSyncStartedAt...), не из первой миграции.
/// </summary>
public sealed class SyncJobReadStoreMigrationTests(ITestOutputHelper output)
{
    [Trait("Requires", "Postgres")]
    [Fact]
    public async Task Migrate_FromPreviousSchemaWithData_ShouldKeepRowsAndCreateReadStores()
    {
        if (!GarminGatewayTestDatabase.Available)
        {
            output.WriteLine("SKIPPED: XDIARY_TEST_POSTGRES не задан.");
            return;
        }

        var database = GarminGatewayTestDatabase.NewDatabaseName();
        var cs = GarminGatewayTestDatabase.ConnectionStringFor(database);
        await GarminGatewayTestDatabase.CreateAsync(database);
        try
        {
            await using (var old = NewContext(cs))
            {
                var target = old.Database.GetMigrations().Single(x => x.EndsWith("_AddLastSyncStartedAtToGarminSyncRead"));
                old.Database.Migrate(target);
                Assert.DoesNotContain(await old.Database.GetAppliedMigrationsAsync(), x => x.EndsWith("_AddSyncJobAndActivityReadStores"));
            }

            var rows = new[]
            {
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), LastSync: "2026-11-01T10:00:00.0000000+00:00", Started: "2026-11-01T09:55:00.0000000+00:00"),
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), LastSync: "", Started: ""),
            };
            await using (var connection = new NpgsqlConnection(cs))
            {
                await connection.OpenAsync();
                foreach (var row in rows)
                {
                    await using var command = connection.CreateCommand();
                    command.CommandText = """
                        INSERT INTO garmin_sync_read
                            ("Id","Version","ClientId","SourceId","ApiKey","TokenExpiry","Metrics","WindowDays","LastSync","LastSyncStartedAt")
                        VALUES
                            (@id, 1, @clientId, 'garmin', 'legacy-key', '2999-01-01T00:00:00+00:00', '["hr"]', 7, @lastSync, @started)
                        """;
                    command.Parameters.AddWithValue("id", row.Id);
                    command.Parameters.AddWithValue("clientId", row.ClientId);
                    command.Parameters.AddWithValue("lastSync", row.LastSync);
                    command.Parameters.AddWithValue("started", row.Started);
                    await command.ExecuteNonQueryAsync();
                }
            }

            await using (var upgraded = NewContext(cs))
            {
                upgraded.Database.Migrate();
                Assert.Contains(await upgraded.Database.GetAppliedMigrationsAsync(), x => x.EndsWith("_AddSyncJobAndActivityReadStores"));
                Assert.Empty(await upgraded.Database.GetPendingMigrationsAsync());
            }

            await using (var verify = NewContext(cs))
            {
                var stored = await verify.Items.AsNoTracking().ToListAsync();
                Assert.Equal(rows.Length, stored.Count);
                foreach (var expected in rows)
                {
                    var row = stored.Single(x => x.Id == expected.Id);
                    Assert.Equal(expected.ClientId, row.ClientId);
                    Assert.Equal("legacy-key", row.ApiKey);
                    Assert.Equal(expected.LastSync, row.LastSync);
                    Assert.Equal(expected.Started, row.LastSyncStartedAt);
                    Assert.Equal(7, row.WindowDays);
                    Assert.Equal(1, row.Version);
                }
            }

            await using var check = new NpgsqlConnection(cs);
            await check.OpenAsync();
            Assert.Equal("garmin_sync_job", await Scalar<string>(check, "SELECT to_regclass('public.garmin_sync_job')::text"));
            Assert.Equal("garmin_activity", await Scalar<string>(check, "SELECT to_regclass('public.garmin_activity')::text"));
            Assert.True(await Scalar<bool>(check, "SELECT indisunique FROM pg_index WHERE indexrelid = 'public.\"IX_garmin_activity_client_activity\"'::regclass"));
            var definition = await Scalar<string>(check, "SELECT pg_get_indexdef('public.\"IX_garmin_activity_client_activity\"'::regclass)");
            Assert.Contains("\"ClientId\", \"ActivityId\"", definition);
        }
        finally
        {
            await GarminGatewayTestDatabase.DropAsync(database);
        }
    }

    private static ReadDbContext NewContext(string cs)
    {
        var services = new ServiceCollection();
        services.AddReadStorePostgres<IGarminGateway, GarminSyncReadModel, ReadDbContext>(cs, null);
        return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<ReadDbContext>();
    }

    private static async Task<T> Scalar<T>(NpgsqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (T)(await command.ExecuteScalarAsync())!;
    }
}
