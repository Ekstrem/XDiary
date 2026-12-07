namespace Journal.Storage;
using System.Text.Json;
using Journal.InternalContracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

public sealed class ReadDbContext : DbContext
{
    public ReadDbContext(DbContextOptions<ReadDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder b)
    {
        // BE-072: read-контекст описывает только read-таблицы, без command-сущности RecordEntity.
        b.Entity<JournalReadModel>(e =>
        {
            e.ToTable("journal_read");
            e.HasKey(x => x.Id);
            // BE-178 шаг 0: dedup StartFromGarmin и query-time imported идут по паре (ClientId, GarminId) —
            // без индекса это скан всей journal_read (в main индексов не было).
            e.HasIndex(x => new { x.ClientId, x.GarminId }).HasDatabaseName("IX_journal_read_garmin_id");
            e.Property(x => x.Partners).HasConversion(StringList());
            e.Property(x => x.PartnersNames).HasConversion(StringList());
            e.Property(x => x.Positions).HasConversion(StringList());
            e.Property(x => x.Tags).HasConversion(StringList());
            e.Property(x => x.Costumes).HasConversion(StringList());
            e.Property(x => x.Toys).HasConversion(StringList());
            e.Property(x => x.Fantasies).HasConversion(StringList());
            e.Property(x => x.Contraceptives).HasConversion(StringList());
            e.Property(x => x.Orgasms).HasConversion(Orgasms());
        });

        b.Entity<PartnersDirectoryReadModel>(e =>
        {
            e.ToTable("partners_directory");
            // @DO 14:28: ключ — Id (как ожидает PostgresReadModelStore.UpsertAsync), колонка в БД остаётся "PartnerId".
            e.Property(x => x.Id).HasColumnName("PartnerId");
            e.HasKey(x => x.Id);
        });

        b.Entity<JournalDefaultsReadModel>(e =>
        {
            e.ToTable("journal_defaults");
            e.HasKey(x => x.Id);
            e.Property(x => x.Places).HasConversion(StringList());
            e.Property(x => x.Fantasies).HasConversion(StringList());
            e.Property(x => x.Positions).HasConversion(StringList());
            e.Property(x => x.Tags).HasConversion(StringList());
            e.Property(x => x.Contraceptives).HasConversion(StringList());
        });
    }

    private static ValueConverter<IReadOnlyList<string>, string> StringList()
        => new(v => JsonSerializer.Serialize(v ?? new List<string>(), (JsonSerializerOptions)null!),
               s => JsonSerializer.Deserialize<List<string>>(s ?? "[]", (JsonSerializerOptions)null!) ?? new List<string>());

    private static ValueConverter<IReadOnlyList<OrgasmsReadModel>, string> Orgasms()
        => new(v => JsonSerializer.Serialize(v ?? new List<OrgasmsReadModel>(), (JsonSerializerOptions)null!),
               s => JsonSerializer.Deserialize<List<OrgasmsReadModel>>(s ?? "[]", (JsonSerializerOptions)null!) ?? new List<OrgasmsReadModel>());
}
