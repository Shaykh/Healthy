using System;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Appointment.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAgenda : Migration
    {
        /// <summary>Tables de l'agenda soumises à la RLS (colonne <c>EstablishmentId</c>).</summary>
        internal static readonly string[] RlsTables =
            ["AvailabilityRules", "Slots", "Acts", "EstablishmentPractitioners", "BookingSettings", "Sites", "NextAvailabilities"];

        /// <summary>Contrainte d'exclusion <c>btree_gist</c> des périodes occupées (D3, RG-032, RG-033).</summary>
        internal const string ExclusionConstraintSql = """
            ALTER TABLE "Slots" ADD CONSTRAINT slots_no_overlap
              EXCLUDE USING gist ("ProfessionalId" WITH =, tstzrange("Start", "End", '[)') WITH &&);
            """;

        /// <summary>Vue système en lecture seule (D5) ; aucune autre colonne que celles prévues.</summary>
        internal const string WindowsViewSql = """
            CREATE VIEW professional_availability_windows WITH (security_invoker = true) AS
            SELECT r."ProfessionalId" AS "ProfessionalId",
                   r."EstablishmentId" AS "EstablishmentId",
                   r."Weekday" AS "Weekday",
                   r."StartTime" AS "StartTime",
                   r."EndTime" AS "EndTime",
                   r."ValidFrom" AS "ValidFrom",
                   r."ValidTo" AS "ValidTo"
            FROM "AvailabilityRules" r;
            """;

        /// <summary>Vue système des périodes occupées (RG-033) : début et fin seulement, sans établissement, site, état ni motif.</summary>
        internal const string OccupiedPeriodsViewSql = """
            CREATE VIEW professional_occupied_periods WITH (security_invoker = true) AS
            SELECT s."ProfessionalId" AS "ProfessionalId",
                   s."Start" AS "Start",
                   s."End" AS "End"
            FROM "Slots" s;
            """;

        /// <summary>Droits du rôle système sur la vue et sur les colonnes de base, avec une politique de lecture dédiée (le rôle n'a ni <c>BYPASSRLS</c> ni droit sur les autres colonnes).</summary>
        internal const string SystemRoleGrantsSql = """
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_appointment_system') THEN
                GRANT SELECT ON professional_availability_windows TO healthy_appointment_system;
                GRANT SELECT ("ProfessionalId", "EstablishmentId", "Weekday", "StartTime", "EndTime", "ValidFrom", "ValidTo") ON "AvailabilityRules" TO healthy_appointment_system;

                CREATE POLICY system_read_windows ON "AvailabilityRules" FOR SELECT TO healthy_appointment_system USING (true);

                GRANT SELECT ON professional_occupied_periods TO healthy_appointment_system;
                GRANT SELECT ("ProfessionalId", "Start", "End") ON "Slots" TO healthy_appointment_system;

                CREATE POLICY system_read_occupied ON "Slots" FOR SELECT TO healthy_appointment_system USING (true);
              ELSE
                RAISE WARNING 'healthy_appointment_system is missing: system grants skipped (see docs/RUNBOOKS.md, section Agenda)';
              END IF;
            END
            $$;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

            migrationBuilder.CreateTable(
                name: "Acts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    OnlineBooking = table.Column<bool>(type: "boolean", nullable: false),
                    Deleted = table.Column<bool>(type: "boolean", nullable: false),
                    LastEventAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Acts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AvailabilityRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Weekday = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    ActIds = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    OnlineBooking = table.Column<bool>(type: "boolean", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvailabilityRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BookingSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingHorizonDays = table.Column<int>(type: "integer", nullable: false),
                    MinimumNoticeHours = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EstablishmentPractitioners",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: true),
                    Roles = table.Column<string>(type: "jsonb", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LastEventAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstablishmentPractitioners", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NextAvailabilities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    NextAvailableAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NextAvailabilities", x => x.Id);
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

            migrationBuilder.CreateTable(
                name: "ProfessionalStates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Suspended = table.Column<bool>(type: "boolean", nullable: false),
                    SuspendedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SuspensionEventAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ProfileEventAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProfessionalStates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Sites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    LastEventAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sites", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Slots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: true),
                    Start = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    End = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    State = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Slots", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Acts_EstablishmentId",
                table: "Acts",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Acts_ProfessionalId",
                table: "Acts",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityRules_EstablishmentId",
                table: "AvailabilityRules",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityRules_ProfessionalId_Weekday",
                table: "AvailabilityRules",
                columns: new[] { "ProfessionalId", "Weekday" });

            migrationBuilder.CreateIndex(
                name: "IX_BookingSettings_EstablishmentId",
                table: "BookingSettings",
                column: "EstablishmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EstablishmentPractitioners_EstablishmentId",
                table: "EstablishmentPractitioners",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EstablishmentPractitioners_ProfessionalId",
                table: "EstablishmentPractitioners",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_NextAvailabilities_EstablishmentId",
                table: "NextAvailabilities",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_NextAvailabilities_ProfessionalId_SiteId",
                table: "NextAvailabilities",
                columns: new[] { "ProfessionalId", "SiteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sites_EstablishmentId",
                table: "Sites",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Slots_EstablishmentId",
                table: "Slots",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Slots_ProfessionalId_Start",
                table: "Slots",
                columns: new[] { "ProfessionalId", "Start" });

            // Isolation par établissement (D1, DAT § 3) : RLS forcée et politique « establishment_isolation » sur chaque table de l'agenda rattachée à un établissement.
            // ProfessionalStates est transverse (événements sans établissement, décision du 21/12/2026) : hors RLS, exception figée par un test d'architecture.
            foreach (var table in RlsTables)
                migrationBuilder.EnableEstablishmentRls(table, establishmentColumn: "EstablishmentId");

            // RG-032 et RG-033 : un praticien n'a jamais deux périodes occupées qui se recoupent, tous établissements confondus (aucune condition d'établissement ;
            // une contrainte s'applique en dehors de la RLS).
            migrationBuilder.Sql(ExclusionConstraintSql);

            // Vue système (D5) : plages d'un praticien dans tous les établissements, pour refuser un chevauchement entre établissements (RG-033).
            migrationBuilder.Sql(WindowsViewSql);
            migrationBuilder.Sql(OccupiedPeriodsViewSql);
            migrationBuilder.Sql(SystemRoleGrantsSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS professional_occupied_periods;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS professional_availability_windows;");

            migrationBuilder.DropTable(
                name: "Acts");

            migrationBuilder.DropTable(
                name: "AvailabilityRules");

            migrationBuilder.DropTable(
                name: "BookingSettings");

            migrationBuilder.DropTable(
                name: "EstablishmentPractitioners");

            migrationBuilder.DropTable(
                name: "NextAvailabilities");

            migrationBuilder.DropTable(
                name: "ProcessedIntegrationMessages");

            migrationBuilder.DropTable(
                name: "ProfessionalStates");

            migrationBuilder.DropTable(
                name: "Sites");

            migrationBuilder.DropTable(
                name: "Slots");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
        }
    }
}
