using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Crm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    // Adım 10: created_by/updated_at/updated_by, soft delete kolonları, audit_logs, silinmemişler arasında benzersiz vergi no.
    public partial class AddAuditAndSoftDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_companies_tax_number",
                table: "companies");

            migrationBuilder.AddColumn<int>(
                name: "created_by",
                table: "products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "updated_at",
                table: "products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "updated_by",
                table: "products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "created_by",
                table: "leads",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "leads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "deleted_by",
                table: "leads",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_deleted",
                table: "leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "updated_at",
                table: "leads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "updated_by",
                table: "leads",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "created_by",
                table: "deals",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "deals",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "deleted_by",
                table: "deals",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_deleted",
                table: "deals",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "updated_at",
                table: "deals",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "updated_by",
                table: "deals",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "created_by",
                table: "contacts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "contacts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "deleted_by",
                table: "contacts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_deleted",
                table: "contacts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "updated_at",
                table: "contacts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "updated_by",
                table: "contacts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "created_by",
                table: "companies",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "companies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "deleted_by",
                table: "companies",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_deleted",
                table: "companies",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "updated_at",
                table: "companies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "updated_by",
                table: "companies",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "created_by",
                table: "activities",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "activities",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "deleted_by",
                table: "activities",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_deleted",
                table: "activities",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "updated_at",
                table: "activities",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "updated_by",
                table: "activities",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    entity_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    changes = table.Column<string>(type: "jsonb", nullable: false),
                    user_id = table.Column<int>(type: "integer", nullable: true),
                    timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_logs", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_companies_tax_number",
                table: "companies",
                column: "tax_number",
                unique: true,
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_entity_type_entity_id_timestamp",
                table: "audit_logs",
                columns: new[] { "entity_type", "entity_id", "timestamp" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropIndex(
                name: "IX_companies_tax_number",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "products");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "products");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "products");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "deleted_by",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "is_deleted",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "deals");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "deals");

            migrationBuilder.DropColumn(
                name: "deleted_by",
                table: "deals");

            migrationBuilder.DropColumn(
                name: "is_deleted",
                table: "deals");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "deals");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "deals");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "contacts");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "contacts");

            migrationBuilder.DropColumn(
                name: "deleted_by",
                table: "contacts");

            migrationBuilder.DropColumn(
                name: "is_deleted",
                table: "contacts");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "contacts");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "contacts");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "deleted_by",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "is_deleted",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "deleted_by",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "is_deleted",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "activities");

            migrationBuilder.CreateIndex(
                name: "IX_companies_tax_number",
                table: "companies",
                column: "tax_number",
                unique: true);
        }
    }
}
