using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Compliance.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CoverageCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "coverage_catalog_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    reference_date = table.Column<DateOnly>(type: "date", nullable: false),
                    imported_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    imported_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    conventioned_establishment_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coverage_catalog_versions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "coverage_catalog_services",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    patient_share_rate = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coverage_catalog_services", x => new { x.version_id, x.code });
                    table.ForeignKey(
                        name: "FK_coverage_catalog_services_coverage_catalog_versions_version~",
                        column: x => x.version_id,
                        principalTable: "coverage_catalog_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_coverage_catalog_versions_imported_at",
                table: "coverage_catalog_versions",
                column: "imported_at");
            // D9 : versions du catalogue en ajout seul (une version importée n'est jamais modifiée ni supprimée). Même schéma que admin_audit_log :
            // on retire UPDATE, DELETE et TRUNCATE à healthy_app ; le bloc DO tolère un environnement sans ce rôle.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_app') THEN
                        REVOKE UPDATE, DELETE, TRUNCATE ON TABLE coverage_catalog_versions, coverage_catalog_services FROM healthy_app;
                    END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "coverage_catalog_services");

            migrationBuilder.DropTable(
                name: "coverage_catalog_versions");
        }
    }
}
