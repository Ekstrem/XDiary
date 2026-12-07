using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarminGateway.Storage.Migrations.ReadStore
{
    /// <inheritdoc />
    public partial class Net10ModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Только snapshot reconciliation для EF 10: OauthToken уже удалён миграцией 20261125184349.
            // Повторный DropColumn на существующих БД был бы ошибкой, поэтому операций нет.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Обратная операция не требуется: физическая схема не меняется.
        }
    }
}
