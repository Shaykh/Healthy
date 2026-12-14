using System;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Compliance.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ConsentsAndGuardianships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "consents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    granted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    granted_by_patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revoked_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consents", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "guardianships",
                columns: table => new
                {
                    dependent_patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    relationship = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    removed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_event_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guardianships", x => new { x.dependent_patient_id, x.guardian_patient_id });
                });

            migrationBuilder.CreateIndex(
                name: "ix_consents_patient",
                table: "consents",
                columns: new[] { "patient_id", "granted_at" });

            migrationBuilder.CreateIndex(
                name: "ux_consents_active",
                table: "consents",
                columns: new[] { "patient_id", "kind" },
                unique: true,
                filter: "revoked_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_guardianships_guardian",
                table: "guardianships",
                column: "guardian_patient_id");

            // RLS par patient (DAT § 3, D4) : un patient voit et écrit ses consentements et ceux des personnes dont il est responsable
            // (projection guardianships, créée ci-dessus) ; sans contexte patient (app.patient_id), aucune ligne. Les événements consommés
            // (guardianships) n'écrivent pas dans consents.
            migrationBuilder.EnablePatientRls("consents", "patient_id", includeGuardians: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "consents");

            migrationBuilder.DropTable(
                name: "guardianships");
        }
    }
}
