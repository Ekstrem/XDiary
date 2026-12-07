using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partners.Storage.Migrations
{
    /// <inheritdoc />
    public partial class Net10OutboxModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Только snapshot reconciliation для EF 10: legacy partners остался в старом snapshot,
            // но не принадлежит OutboxDbContext. DropTable удалил бы данные и запрещён.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Физическая схема не меняется, обратной операции нет.
        }
    }
}
