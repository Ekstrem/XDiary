using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminGateway.Storage.Migrations.ReadStore
{
    /// <inheritdoc />
    public partial class AddHasCredentialsToGarminSyncRead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasCredentials",
                table: "garmin_sync_read",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Заполнение из существующих строк, не из новых событий: HasCredentials=true там,
            // где до релиза был сохранён непустой ключ. Значения ApiKey и остальные данные не меняются.
            migrationBuilder.Sql(
                """
                UPDATE garmin_sync_read
                SET "HasCredentials" = (BTRIM(COALESCE("ApiKey", '')) <> '');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasCredentials",
                table: "garmin_sync_read");
        }
    }
}
