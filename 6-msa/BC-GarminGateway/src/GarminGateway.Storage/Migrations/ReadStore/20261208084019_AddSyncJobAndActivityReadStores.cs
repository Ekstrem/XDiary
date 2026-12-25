using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminGateway.Storage.Migrations.ReadStore
{
    /// <inheritdoc />
    public partial class AddSyncJobAndActivityReadStores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "garmin_activity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActivityId = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Type = table.Column<string>(type: "text", nullable: false),
                    StartTimeLocal = table.Column<string>(type: "text", nullable: false),
                    DurationSeconds = table.Column<int>(type: "integer", nullable: false),
                    IsFavorite = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_garmin_activity", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "garmin_sync_job",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AggregateId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Mode = table.Column<string>(type: "text", nullable: false),
                    From = table.Column<string>(type: "text", nullable: false),
                    To = table.Column<string>(type: "text", nullable: false),
                    LoadedDays = table.Column<int>(type: "integer", nullable: false),
                    TotalDays = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<string>(type: "text", nullable: false),
                    FinishedAt = table.Column<string>(type: "text", nullable: false),
                    Error = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_garmin_sync_job", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_garmin_activity_client_activity",
                table: "garmin_activity",
                columns: new[] { "ClientId", "ActivityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_garmin_activity_client_start",
                table: "garmin_activity",
                columns: new[] { "ClientId", "StartTimeLocal" });

            migrationBuilder.CreateIndex(
                name: "IX_garmin_sync_job_aggregate",
                table: "garmin_sync_job",
                column: "AggregateId");

            migrationBuilder.CreateIndex(
                name: "IX_garmin_sync_job_client_started",
                table: "garmin_sync_job",
                columns: new[] { "ClientId", "StartedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "garmin_activity");

            migrationBuilder.DropTable(
                name: "garmin_sync_job");
        }
    }
}
