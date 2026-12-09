using DigiTFactory.Libraries.ReadRepository.Postgres.Extensions;
using GarminGateway.Domain;
using GarminGateway.InternalContracts;
using GarminGateway.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace GarminGateway.IntegrationTests;

/// <summary>
/// BE-178 шаг 1 (требование владельца 07.12): миграция LastSyncStartedAt не должна терять данные.
/// Схема поднимается ДО новой миграции, заполняется строками, затем применяются все миграции —
/// строки и их значения обязаны остаться на месте. Реальный PostgreSQL.
/// </summary>
public sealed class LastSyncStartedAtMigrationTests
{
    private const string Database = "garmin_test_be178mig";
    private const string NewMigrationSuffix = "_AddLastSyncStartedAtToGarminSyncRead";

    private readonly ITestOutputHelper _out;
    public LastSyncStartedAtMigrationTests(ITestOutputHelper output) => _out = output;

    [Trait("Requires", "Postgres")]
    [Fact]
    public async Task Migrate_FromSchemaWithData_ShouldKeepRowsAndAddColumn()
    {
        var admin = Environment.GetEnvironmentVariable("XDIARY_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(admin))
        {
            _out.WriteLine("SKIPPED: XDIARY_TEST_POSTGRES не задан — миграционный тест работает только с Postgres.");
            return;
        }

        var cs = new NpgsqlConnectionStringBuilder(admin) { Database = Database }.ConnectionString;
        await DropDatabaseAsync(admin);
        await using (var c = new NpgsqlConnection(admin))
        {
            await c.OpenAsync();
            await using var cmd = c.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{Database}\"";
            await cmd.ExecuteNonQueryAsync();
        }

        try
        {
            // 1) Старая схема: все миграции, КРОМЕ новой — так выглядит прод до релиза.
            await using (var old = NewContext(cs))
            {
                var target = old.Database.GetMigrations().Single(m => m.EndsWith("_Net10ModelChanges"));
                old.Database.Migrate(target);
                Assert.DoesNotContain(await old.Database.GetAppliedMigrationsAsync(), m => m.EndsWith(NewMigrationSuffix));
            }

            // 2) Данные в старой схеме: колонки LastSyncStartedAt ещё нет.
            var rows = new[]
            {
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), LastSync: "2026-11-01T10:00:00.0000000+00:00"),
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), LastSync: ""),
            };
            await using (var conn = new NpgsqlConnection(cs))
            {
                await conn.OpenAsync();
                foreach (var r in rows)
                {
                    await using var cmd = conn.CreateCommand();
                    // NOT NULL колонки схемы ровно на момент _Net10ModelChanges (прод до релиза):
                    // AddReadStores + Version (20261119) − OauthToken (20261125). ApiKey в старой схеме лежал
                    // открытым текстом — шаг 5 уберёт его позже; здесь он проверяется как сохранённое значение.
                    cmd.CommandText = """
                        INSERT INTO garmin_sync_read ("Id","Version","ClientId","SourceId","ApiKey","TokenExpiry","Metrics","WindowDays","LastSync")
                        VALUES (@id, 1, @cid, 'garmin', 'legacy-key', '2999-01-01T00:00:00+00:00', '["hr"]', 7, @lastSync)
                        """;
                    cmd.Parameters.AddWithValue("id", r.Id);
                    cmd.Parameters.AddWithValue("cid", r.ClientId);
                    cmd.Parameters.AddWithValue("lastSync", r.LastSync);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            // 3) Применяем все миграции — как это сделает релиз.
            await using (var upgraded = NewContext(cs))
            {
                upgraded.Database.Migrate();
                Assert.Contains(await upgraded.Database.GetAppliedMigrationsAsync(), m => m.EndsWith(NewMigrationSuffix));
                Assert.Empty(await upgraded.Database.GetPendingMigrationsAsync());
            }

            // 4) Данные на месте: столько же строк, значения не изменились, новая колонка пустая (не выдумана).
            await using (var verify = NewContext(cs))
            {
                var stored = await verify.Set<GarminSyncReadModel>().AsNoTracking().ToListAsync();
                Assert.Equal(rows.Length, stored.Count);
                foreach (var r in rows)
                {
                    var row = stored.Single(x => x.Id == r.Id);
                    Assert.Equal(r.ClientId, row.ClientId);
                    Assert.Equal("garmin", row.SourceId);
                    Assert.Equal(r.LastSync, row.LastSync);
                    Assert.Equal(7, row.WindowDays);
                    Assert.Equal("2999-01-01T00:00:00+00:00", row.TokenExpiry);
                    Assert.Equal(new[] { "hr" }, row.Metrics);
                    Assert.Equal(1, row.Version);
                    Assert.Equal("legacy-key", row.ApiKey);
                    Assert.Equal(string.Empty, row.LastSyncStartedAt);
                }
            }
        }
        finally
        {
            await DropDatabaseAsync(admin);
        }
    }

    private static ReadDbContext NewContext(string cs)
    {
        var services = new ServiceCollection();
        services.AddReadStorePostgres<IGarminGateway, GarminSyncReadModel, ReadDbContext>(cs, null);
        return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<ReadDbContext>();
    }

    private static async Task DropDatabaseAsync(string admin)
    {
        NpgsqlConnection.ClearAllPools();
        await using var c = new NpgsqlConnection(admin);
        await c.OpenAsync();
        await using var cmd = c.CreateCommand();
        cmd.CommandText = $"DROP DATABASE IF EXISTS \"{Database}\" WITH (FORCE)";
        await cmd.ExecuteNonQueryAsync();
    }
}
