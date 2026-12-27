using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    // Adım 8: liste/filtre/sıralama index'leri. Öncesi/sonrası ölçümleri README'de (EXPLAIN ANALYZE).
    public partial class AddListIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateIndex(
                name: "IX_deals_amount",
                table: "deals",
                column: "amount");

            migrationBuilder.CreateIndex(
                name: "IX_deals_created_at_id",
                table: "deals",
                columns: new[] { "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_deals_owner_id_stage_created_at",
                table: "deals",
                columns: new[] { "owner_id", "stage", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_deals_stage_expected_close_date",
                table: "deals",
                columns: new[] { "stage", "expected_close_date" });

            migrationBuilder.CreateIndex(
                name: "IX_companies_created_at_id",
                table: "companies",
                columns: new[] { "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_companies_industry_name",
                table: "companies",
                columns: new[] { "industry", "name" });

            migrationBuilder.CreateIndex(
                name: "IX_companies_name_id",
                table: "companies",
                columns: new[] { "name", "id" });

            // Trigram GIN index: lower(name) LIKE '%yazılım%' aramasını hızlandırır. Metin 3'lü harf gruplarına bölünür
            // ("yaz","azı","zıl"...), index hangi satırlarda bu grupların geçtiğini tutar. EF modeli ifade (expression)
            // index'ini tanımlayamadığı için elle SQL. Sorgu da AYNI ifadeyi kullanmalı: lower(c.name) (bkz. SearchPattern).
            migrationBuilder.Sql("CREATE INDEX ix_companies_name_trgm ON companies USING gin (lower(name) gin_trgm_ops);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_companies_name_trgm;");

            migrationBuilder.DropIndex(
                name: "IX_deals_amount",
                table: "deals");

            migrationBuilder.DropIndex(
                name: "IX_deals_created_at_id",
                table: "deals");

            migrationBuilder.DropIndex(
                name: "IX_deals_owner_id_stage_created_at",
                table: "deals");

            migrationBuilder.DropIndex(
                name: "IX_deals_stage_expected_close_date",
                table: "deals");

            migrationBuilder.DropIndex(
                name: "IX_companies_created_at_id",
                table: "companies");

            migrationBuilder.DropIndex(
                name: "IX_companies_industry_name",
                table: "companies");

            migrationBuilder.DropIndex(
                name: "IX_companies_name_id",
                table: "companies");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        }
    }
}
