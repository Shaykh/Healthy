using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Patient.Infrastructure.Migrations
{
    /// <summary>
    /// Extension de <c>Patients</c> (compte d'identité, statut, adresse, contact d'urgence, suppression), couvertures, liens de responsabilité, demandes de suppression, idempotence
    /// des consommateurs ; RLS par <c>app.patient_id</c> et vue de support (D6, D9, D10).
    /// </summary>
    public partial class AddPatientAccounts : Migration
    {
        /// <summary>
        /// Politiques RLS (D6, P4). <c>Coverages</c> et <c>DeletionRequests</c> : ligne visible si <c>PatientId</c> égale <c>app.patient_id</c> (<c>ENABLE</c> et <c>FORCE</c>).
        /// <c>Dependencies</c> : ligne visible au responsable, à la personne à charge et aux <b>co-responsables</b> de celle-ci, ce qui permet de compter les responsables (RG-004) ;
        /// la politique ne peut pas se lire elle-même sans récursion, d'où la fonction <c>patient_is_guardian_of</c> (<c>SECURITY DEFINER</c>, <c>STABLE</c>, <c>search_path</c> fixé,
        /// propriétaire : le rôle de migration) qui lit la table hors RLS : <c>FORCE</c> n'est donc pas posé sur <c>Dependencies</c> (le propriétaire, que les services n'utilisent jamais, l'ignore ;
        /// <c>healthy_app</c> y est soumis). Les traitements sans contexte patient (synchronisation Keycloak, tâche de suppression, support) ne lisent que <c>Patients</c> (sans RLS) ou la vue
        /// <c>support_patient_accounts</c> ; la tâche de suppression se place sous le contexte du patient traité.
        /// </summary>
        internal const string RlsSql = """
            CREATE FUNCTION patient_is_guardian_of(dependent_id uuid) RETURNS boolean
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
              SELECT EXISTS (
                SELECT 1 FROM "Dependencies" d
                WHERE d."DependentPatientId" = dependent_id
                  AND d."GuardianPatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid)
            $$;
            REVOKE ALL ON FUNCTION patient_is_guardian_of(uuid) FROM PUBLIC;
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_app') THEN
                GRANT EXECUTE ON FUNCTION patient_is_guardian_of(uuid) TO healthy_app;
              END IF;
            END
            $$;

            ALTER TABLE "Coverages" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Coverages" FORCE ROW LEVEL SECURITY;
            CREATE POLICY patient_isolation ON "Coverages"
              USING ("PatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid)
              WITH CHECK ("PatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid);

            ALTER TABLE "DeletionRequests" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "DeletionRequests" FORCE ROW LEVEL SECURITY;
            CREATE POLICY patient_isolation ON "DeletionRequests"
              USING ("PatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid)
              WITH CHECK ("PatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid);

            ALTER TABLE "Dependencies" ENABLE ROW LEVEL SECURITY;
            CREATE POLICY patient_isolation ON "Dependencies"
              USING (
                "GuardianPatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid
                OR "DependentPatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid
                OR patient_is_guardian_of("DependentPatientId"))
              WITH CHECK (
                "GuardianPatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid
                OR "DependentPatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid
                OR patient_is_guardian_of("DependentPatientId"));
            """;

        /// <summary>
        /// Vue en lecture seule du support (D9, RG-019) : identité, téléphone (masqué par l'application), statut, nombre de proches et date d'inscription des comptes patients ; aucune couverture,
        /// aucun proche nominatif. Propriétaire : le rôle de migration (la vue n'est pas <c>security_invoker</c>) : le nombre de proches est lu hors RLS ; seul <c>healthy_app</c> reçoit <c>SELECT</c>.
        /// </summary>
        internal const string SupportViewSql = """
            CREATE VIEW support_patient_accounts AS
            SELECT p."Id" AS "PatientId",
                   p."FirstName" AS "FirstName",
                   p."LastName" AS "LastName",
                   p."DateOfBirth" AS "DateOfBirth",
                   p."PhoneNumber" AS "PhoneNumber",
                   p."Status" AS "Status",
                   (SELECT count(*) FROM "Dependencies" d WHERE d."GuardianPatientId" = p."Id") AS "DependentsCount",
                   p."CreatedAt" AS "RegisteredAt"
            FROM "Patients" p
            WHERE p."KeycloakUserId" IS NOT NULL AND p."DeletedAt" IS NULL;
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_app') THEN
                GRANT SELECT ON support_patient_accounts TO healthy_app;
              END IF;
            END
            $$;
            """;

        /// <summary>Retrait des politiques, de la vue et de la fonction (inverse de <see cref="RlsSql"/> et <see cref="SupportViewSql"/>).</summary>
        internal const string RevokeSql = """
            DROP VIEW IF EXISTS support_patient_accounts;
            DROP POLICY IF EXISTS patient_isolation ON "Dependencies";
            DROP POLICY IF EXISTS patient_isolation ON "DeletionRequests";
            DROP POLICY IF EXISTS patient_isolation ON "Coverages";
            DROP FUNCTION IF EXISTS patient_is_guardian_of(uuid);
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Patients",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CommuneCode",
                table: "Patients",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletionEffectiveAt",
                table: "Patients",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletionRequestedAt",
                table: "Patients",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactName",
                table: "Patients",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactPhone",
                table: "Patients",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Gender",
                table: "Patients",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KeycloakUserId",
                table: "Patients",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Patients",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.CreateTable(
                name: "Coverages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    InsurerCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Coverages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DeletionRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    KeycloakUserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EffectiveAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExecutedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeletionRequests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Dependencies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GuardianPatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    DependentPatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Relationship = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LegalRepresentative = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dependencies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProcessedIntegrationMessages",
                columns: table => new
                {
                    MessageId = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessedIntegrationMessages", x => x.MessageId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Patients_KeycloakUserId",
                table: "Patients",
                column: "KeycloakUserId",
                unique: true,
                filter: "\"KeycloakUserId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_PhoneNumber_ActiveAccounts",
                table: "Patients",
                column: "PhoneNumber",
                unique: true,
                filter: "\"KeycloakUserId\" IS NOT NULL AND \"Status\" = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_Status_DeletionEffectiveAt",
                table: "Patients",
                columns: new[] { "Status", "DeletionEffectiveAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Coverages_PatientId",
                table: "Coverages",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_DeletionRequests_PatientId",
                table: "DeletionRequests",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_Dependencies_DependentPatientId",
                table: "Dependencies",
                column: "DependentPatientId");

            migrationBuilder.CreateIndex(
                name: "IX_Dependencies_Guardian_Dependent",
                table: "Dependencies",
                columns: new[] { "GuardianPatientId", "DependentPatientId" },
                unique: true);

            migrationBuilder.Sql(RlsSql);
            migrationBuilder.Sql(SupportViewSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RevokeSql);

            migrationBuilder.DropTable(
                name: "Coverages");

            migrationBuilder.DropTable(
                name: "DeletionRequests");

            migrationBuilder.DropTable(
                name: "Dependencies");

            migrationBuilder.DropTable(
                name: "ProcessedIntegrationMessages");

            migrationBuilder.DropIndex(
                name: "IX_Patients_KeycloakUserId",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_PhoneNumber_ActiveAccounts",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_Status_DeletionEffectiveAt",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "CommuneCode",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "DeletionEffectiveAt",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "DeletionRequestedAt",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EmergencyContactName",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EmergencyContactPhone",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "Gender",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "KeycloakUserId",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Patients");
        }
    }
}
