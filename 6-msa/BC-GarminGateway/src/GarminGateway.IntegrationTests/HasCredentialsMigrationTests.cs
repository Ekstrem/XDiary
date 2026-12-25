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

/// <summary>BE-178 шаг 5 фаза 1: HasCredentials из существующих ApiKey без потери строк/данных.</summary>
public sealed class HasCredentialsMigrationTests(ITestOutputHelper output)
{
    [Trait("Requires", "Postgres")]
    [Fact]
    public async Task Migrate_FromPreviousSchemaWithKeys_ShouldPreserveRowsAndFillHasCredentials()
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
                var target = old.Database.GetMigrations().Single(x => x.EndsWith("_AddSyncJobAndActivityReadStores"));
                old.Database.Migrate(target);
                Assert.DoesNotContain(await old.Database.GetAppliedMigrationsAsync(), x => x.EndsWith("_AddHasCredentialsToGarminSyncRead"));
            }

            var rows = new[]
            {
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), ApiKey: "legacy-key", Expected: true, LastSync: "2026-11-01T10:00:00.0000000+00:00"),
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), ApiKey: "", Expected: false, LastSync: ""),
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), ApiKey: "   ", Expected: false, LastSync: "2026-10-01T10:00:00.0000000+00:00"),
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
                            (@id, 1, @clientId, 'garmin', @apiKey, '2999-01-01T00:00:00+00:00', '["hr"]', 7, @lastSync, '2026-11-01T09:55:00.0000000+00:00')
                        """;
                    command.Parameters.AddWithValue("id", row.Id);
                    command.Parameters.AddWithValue("clientId", row.ClientId);
                    command.Parameters.AddWithValue("apiKey", row.ApiKey);
                    command.Parameters.AddWithValue("lastSync", row.LastSync);
                    await command.ExecuteNonQueryAsync();
                }
            }

            await using (var upgraded = NewContext(cs))
            {
                upgraded.Database.Migrate();
                Assert.Contains(await upgraded.Database.GetAppliedMigrationsAsync(), x => x.EndsWith("_AddHasCredentialsToGarminSyncRead"));
                Assert.Empty(await upgraded.Database.GetPendingMigrationsAsync());
            }

            await using var verify = NewContext(cs);
            var stored = await verify.Items.AsNoTracking().ToListAsync();
            Assert.Equal(rows.Length, stored.Count);
            foreach (var expected in rows)
            {
                var row = stored.Single(x => x.Id == expected.Id);
                Assert.Equal(expected.Expected, row.HasCredentials);
                Assert.Equal(expected.ApiKey, row.ApiKey);
                Assert.Equal(expected.ClientId, row.ClientId);
                Assert.Equal(expected.LastSync, row.LastSync);
                Assert.Equal("2999-01-01T00:00:00+00:00", row.TokenExpiry);
                Assert.Equal(7, row.WindowDays);
                Assert.Equal(1, row.Version);
            }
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
}
