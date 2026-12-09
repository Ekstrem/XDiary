namespace GarminGateway.Storage;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using GarminGateway.InternalContracts;
public sealed class ReadDbContext : DbContext
{
    public ReadDbContext(DbContextOptions<ReadDbContext> options) : base(options) { }
    public DbSet<GarminSyncReadModel> Items => Set<GarminSyncReadModel>();
    public DbSet<GarminSyncJobReadModel> SyncJobs => Set<GarminSyncJobReadModel>();
    public DbSet<GarminActivityReadModel> Activities => Set<GarminActivityReadModel>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<GarminSyncReadModel>(e =>
        {
            e.ToTable("garmin_sync_read");
            e.HasKey(x => x.Id);
            e.Property(x => x.Metrics).HasConversion(StringList());
        });
        b.Entity<GarminSyncJobReadModel>(e =>
        {
            e.ToTable("garmin_sync_job");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ClientId, x.StartedAt }).HasDatabaseName("IX_garmin_sync_job_client_started");
            e.HasIndex(x => x.AggregateId).HasDatabaseName("IX_garmin_sync_job_aggregate");
        });
        b.Entity<GarminActivityReadModel>(e =>
        {
            e.ToTable("garmin_activity");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ClientId, x.ActivityId })
                .IsUnique()
                .HasDatabaseName("IX_garmin_activity_client_activity");
            e.HasIndex(x => new { x.ClientId, x.StartTimeLocal }).HasDatabaseName("IX_garmin_activity_client_start");
        });
    }
    private static ValueConverter<IReadOnlyList<string>, string> StringList()
        => new(v => JsonSerializer.Serialize(v ?? new List<string>(), (JsonSerializerOptions)null!),
               s => JsonSerializer.Deserialize<List<string>>(s ?? "[]", (JsonSerializerOptions)null!) ?? new List<string>());
}
