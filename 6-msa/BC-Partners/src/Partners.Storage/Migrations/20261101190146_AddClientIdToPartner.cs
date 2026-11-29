using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Partners.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AddClientIdToPartner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // BE-158 (решение @AR 2026-11-29 10:52): идемпотентный дроп вместо DropColumn.
            // Исходная миграция 20261101185012_AddSelfToPartner, создававшая колонку Self, была переименована
            // в эту в 81745bb85, поэтому на пустой базе колонки Self нет и DropColumn падал с 42703.
            // IF EXISTS закрывает все три класса баз одной схемой, без процедур для существующих.
            migrationBuilder.Sql("ALTER TABLE \"partners\" DROP COLUMN IF EXISTS \"Self\";");

            migrationBuilder.AddColumn<Guid>(
                name: "ClientId",
                table: "partners",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "partners");

            migrationBuilder.AddColumn<bool>(
                name: "Self",
                table: "partners",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
