using System.Data;
using DigiTFactory.Libraries.ReadRepository.Postgres.Extensions;
using Journal.Domain;
using Journal.IntegrationTests.Infrastructure;
using Journal.InternalContracts;
using Journal.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace Journal.IntegrationTests;

/// <summary>
/// BE-178 шаг 0 (требование владельца 07.12): миграция не должна терять данные.
/// Схема поднимается ДО новой миграции, заполняется строками, затем применяются все миграции —
/// строки и их значения обязаны остаться на месте, индекс — появиться.
/// Реальный PostgreSQL; без XDIARY_TEST_POSTGRES — пропуск, не «зелёный по тишине».
/// </summary>
public sealed class GarminIdIndexMigrationTests
{
    private const string Database = "journal_test_" + "be178mig";
    private const string NewMigration = "20261207201543_AddGarminIdIndexToJournalRead";

    private readonly ITestOutputHelper _out;
    public GarminIdIndexMigrationTests(ITestOutputHelper output) => _out = output;

    [Trait("Requires", "Postgres")]
    [Fact]
    public async Task Migrate_FromSchemaWithData_ShouldKeepRowsAndAddIndex()
    {
        var admin = Environment.GetEnvironmentVariable(JournalTestDatabase.ConnectionStringEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(admin))
        {
            _out.WriteLine("SKIPPED: XDIARY_TEST_POSTGRES не задан — миграционный тест работает только с Postgres.");
            return;
        }

        var cs = JournalTestDatabase.ConnectionStringFor(Database);
        await JournalTestDatabase.CreateAsync(Database);
        try
        {
            // 1) Старая схема: применяем всё, КРОМЕ новой миграции — так выглядит прод до релиза.
            await using (var old = NewContext(cs))
            {
                var migrations = old.Database.GetMigrations().ToList();
                var target = migrations.Single(m => m.EndsWith("_AddVersionToJournalRead"));
                old.Database.Migrate(target);
                Assert.DoesNotContain(NewMigration, await old.Database.GetAppliedMigrationsAsync());
            }

            // 2) Данные в старой схеме: три клиента, у двоих одинаковый GarminId — ровно случай, ради которого индекс.
            var rows = new[]
            {
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), GarminId: "act-shared", StartedAt: "2026-10-01T10:00:00Z", Duration: 30, Place: "дома", Count: 0),
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), GarminId: "act-shared", StartedAt: "2026-10-02T11:00:00Z", Duration: 45, Place: "отель", Count: 2),
                (Id: Guid.NewGuid(), ClientId: Guid.NewGuid(), GarminId: "act-manual", StartedAt: "2026-10-03T12:00:00Z", Duration: 60, Place: "", Count: 1),
            };
            await using (var conn = new NpgsqlConnection(cs))
            {
                await conn.OpenAsync();
                foreach (var r in rows)
                {
                    await using var cmd = conn.CreateCommand();
                    // Все NOT NULL колонки старой схемы (миграция AddReadStores); списковые — в JSON-формате
                    // их же конвертера, чтобы данные были реальными, а не формально непустыми.
                    cmd.CommandText = """
                        INSERT INTO journal_read ("Id","Version","ClientId","Partners","PartnersNames","StartedAt","DurationMin","Place",
                                                  "Positions","Tags","Costumes","Toys","Fantasies","Contraceptives","ContraceptiveCount","Orgasms",
                                                  "Garmin","GarminId","CreatedAt","UpdatedAt","Deleted","State")
                        VALUES (@id, 1, @cid, '[]', '[]', @started, @dur, @place,
                                '[]', '[]', '[]', '[]', '[]', '[]', @count, '[]',
                                true, @gid, '2026-10-01T00:00:00Z', '2026-10-01T00:00:00Z', false, 1)
                        """;
                    cmd.Parameters.AddWithValue("id", r.Id);
                    cmd.Parameters.AddWithValue("cid", r.ClientId);
                    cmd.Parameters.AddWithValue("started", r.StartedAt);
                    cmd.Parameters.AddWithValue("dur", r.Duration);
                    cmd.Parameters.AddWithValue("place", r.Place);
                    cmd.Parameters.AddWithValue("count", r.Count);
                    cmd.Parameters.AddWithValue("gid", r.GarminId);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            // 3) Применяем все миграции — как это сделает релиз.
            await using (var upgraded = NewContext(cs))
            {
                upgraded.Database.Migrate();
                Assert.Contains(NewMigration, await upgraded.Database.GetAppliedMigrationsAsync());
                Assert.Empty(await upgraded.Database.GetPendingMigrationsAsync());
            }

            // 4) Данные на месте: столько же строк, ключевые значения не изменились.
            await using (var verify = NewContext(cs))
            {
                var stored = await verify.Set<JournalReadModel>().AsNoTracking().ToListAsync();
                Assert.Equal(rows.Length, stored.Count);
                foreach (var r in rows)
                {
                    var row = stored.Single(x => x.Id == r.Id);
                    Assert.Equal(r.ClientId, row.ClientId);
                    Assert.Equal(r.GarminId, row.GarminId);
                    Assert.Equal(r.StartedAt, row.StartedAt);
                    Assert.Equal(r.Duration, row.DurationMin);
                    Assert.Equal(r.Place, row.Place);
                    Assert.Equal(r.Count, row.ContraceptiveCount);
                    Assert.True(row.Garmin);
                    Assert.False(row.Deleted);
                    // Списковые колонки читаются обратно через тот же конвертер — «данные на месте» проверено и для них.
                    Assert.Empty(row.Partners);
                    Assert.Empty(row.Positions);
                    Assert.Empty(row.Orgasms);
                }
            }

            // 5) Индекс появился и стоит на нужной паре колонок.
            await using (var conn = new NpgsqlConnection(cs))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                // pg_get_indexdef — штатное определение индекса; так же его видит EF/миграция.
                // Имя индекса — в смешанном регистре (EF создал "IX_journal_read_garmin_id"), поэтому в SQL оно
                // обязано быть экранировано: незакавыченный идентификатор PostgreSQL приводит к нижнему регистру.
                cmd.CommandText = "SELECT pg_get_indexdef(i.indexrelid) FROM pg_index i WHERE i.indrelid = 'public.journal_read'::regclass AND i.indexrelid = 'public.\"IX_journal_read_garmin_id\"'::regclass";
                var definition = (string?)await cmd.ExecuteScalarAsync();
                Assert.NotNull(definition);
                Assert.Contains("ON public.journal_read USING btree (", definition);
                Assert.Contains("\"ClientId\", \"GarminId\")", definition);
            }
        }
        finally
        {
            await JournalTestDatabase.DropAsync(Database);
        }
    }

    private static ReadDbContext NewContext(string cs)
    {
        var services = new ServiceCollection();
        services.AddReadStorePostgres<IJournal, JournalReadModel, ReadDbContext>(cs, null);
        return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<ReadDbContext>();
    }
}
