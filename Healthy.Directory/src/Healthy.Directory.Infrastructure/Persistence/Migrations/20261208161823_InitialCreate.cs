using System;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace Healthy.Directory.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:postgis", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

            migrationBuilder.CreateTable(
                name: "EstablishmentDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstablishmentDocuments", x => x.Id);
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
                name: "Establishments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    LegalId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RejectionReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    SuspensionReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    SuspendedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedByKeycloakUserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Establishments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EstablishmentSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    BookingHorizonDays = table.Column<int>(type: "integer", nullable: false),
                    MinimumNoticeHours = table.Column<int>(type: "integer", nullable: false),
                    FreeCancellationHours = table.Column<int>(type: "integer", nullable: false),
                    OnSitePaymentAllowed = table.Column<bool>(type: "boolean", nullable: false),
                    DepositPercent = table.Column<int>(type: "integer", nullable: false),
                    Reminders = table.Column<string>(type: "jsonb", nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ChangedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstablishmentSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Exchange = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    RoutingKey = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    EventTypeName = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    PayloadJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    Error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    TraceParent = table.Column<string>(type: "text", nullable: true),
                    TraceState = table.Column<string>(type: "text", nullable: true),
                    LockedUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LockedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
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
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProfessionalStates", x => x.ProfessionalId);
                });

            migrationBuilder.CreateTable(
                name: "ReferentialEntries",
                columns: table => new
                {
                    Kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ParentCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresOrderRegistration = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReferentialEntries", x => new { x.Kind, x.Code });
                });

            migrationBuilder.CreateTable(
                name: "Sites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CommuneCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NeighbourhoodCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    AddressLine = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Landmark = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Latitude = table.Column<double>(type: "double precision", nullable: true),
                    Longitude = table.Column<double>(type: "double precision", nullable: true),
                    OpeningHoursJson = table.Column<string>(type: "jsonb", nullable: true),
                    Location = table.Column<Point>(type: "geography(Point,4326)", nullable: true),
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

            migrationBuilder.CreateIndex(
                name: "IX_EstablishmentDocuments_EstablishmentId",
                table: "EstablishmentDocuments",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EstablishmentPractitioners_EstablishmentId",
                table: "EstablishmentPractitioners",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EstablishmentPractitioners_ProfessionalId",
                table: "EstablishmentPractitioners",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_Establishments_Status",
                table: "Establishments",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_EstablishmentSettings_EstablishmentId_Version",
                table: "EstablishmentSettings",
                columns: new[] { "EstablishmentId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_ProcessedAtUtc_LockedUntilUtc_CreatedAtUtc",
                table: "OutboxMessages",
                columns: new[] { "ProcessedAtUtc", "LockedUntilUtc", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Sites_CommuneCode",
                table: "Sites",
                column: "CommuneCode");

            migrationBuilder.CreateIndex(
                name: "IX_Sites_EstablishmentId",
                table: "Sites",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Sites_Location",
                table: "Sites",
                column: "Location")
                .Annotation("Npgsql:IndexMethod", "gist");

            // Isolation par établissement (D3, DAT § 3) : RLS forcée et politique « establishment_isolation » sur chaque table multi-établissements.
            // L'établissement n'a pas de colonne EstablishmentId : c'est lui-même l'établissement (colonne Id).
            migrationBuilder.EnableEstablishmentRls("Establishments", establishmentColumn: "Id");
            migrationBuilder.EnableEstablishmentRls("Sites", establishmentColumn: "EstablishmentId");
            migrationBuilder.EnableEstablishmentRls("EstablishmentSettings", establishmentColumn: "EstablishmentId");
            migrationBuilder.EnableEstablishmentRls("EstablishmentDocuments", establishmentColumn: "EstablishmentId");
            migrationBuilder.EnableEstablishmentRls("EstablishmentPractitioners", establishmentColumn: "EstablishmentId");

            // Rôle système (D3) : deux vues security_invoker en lecture seule (file de vérification ; établissements d'un professionnel). Le rôle
            // healthy_directory_system n'a ni BYPASSRLS ni droit sur les tables : il lit des colonnes d'identifiants et de libellés par des politiques
            // SELECT dédiées, et ne voit jamais un champ de contact, une adresse ou un paramètre.
            migrationBuilder.Sql(PendingVerificationsViewSql);
            migrationBuilder.Sql(PractitionerEstablishmentsViewSql);
            migrationBuilder.Sql(SystemRoleGrantsSql);
        }

        private const string PendingVerificationsViewSql = """
            CREATE VIEW pending_establishment_verifications WITH (security_invoker = true) AS
            SELECT e."Id" AS "EstablishmentId",
                   e."Name" AS "Name",
                   COALESCE(e."SubmittedAt", e."CreatedAt") AS "SubmittedAt",
                   COALESCE(
                     (SELECT array_agg(d."Id" ORDER BY d."CreatedAt", d."Id") FROM "EstablishmentDocuments" d WHERE d."EstablishmentId" = e."Id"),
                     ARRAY[]::uuid[]) AS "DocumentIds"
            FROM "Establishments" e
            WHERE e."Status" = 'pending_verification';
            """;

        private const string PractitionerEstablishmentsViewSql = """
            CREATE VIEW practitioner_establishments WITH (security_invoker = true) AS
            SELECT p."EstablishmentId" AS "EstablishmentId",
                   p."ProfessionalId" AS "ProfessionalId"
            FROM "EstablishmentPractitioners" p
            WHERE p."ProfessionalId" IS NOT NULL AND p."Status" = 'active';
            """;

        private const string SystemRoleGrantsSql = """
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_directory_system') THEN
                GRANT SELECT ON pending_establishment_verifications, practitioner_establishments TO healthy_directory_system;
                GRANT SELECT ("Id", "Name", "Status", "SubmittedAt", "CreatedAt") ON "Establishments" TO healthy_directory_system;
                GRANT SELECT ("Id", "EstablishmentId", "CreatedAt") ON "EstablishmentDocuments" TO healthy_directory_system;
                GRANT SELECT ("EstablishmentId", "ProfessionalId", "Status") ON "EstablishmentPractitioners" TO healthy_directory_system;

                CREATE POLICY system_read_pending ON "Establishments" FOR SELECT TO healthy_directory_system
                  USING ("Status" = 'pending_verification');
                CREATE POLICY system_read_pending_documents ON "EstablishmentDocuments" FOR SELECT TO healthy_directory_system
                  USING (EXISTS (SELECT 1 FROM "Establishments" e WHERE e."Id" = "EstablishmentId" AND e."Status" = 'pending_verification'));
                CREATE POLICY system_read_active_members ON "EstablishmentPractitioners" FOR SELECT TO healthy_directory_system
                  USING ("Status" = 'active');
              END IF;
            END
            $$;
            """;

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS pending_establishment_verifications; DROP VIEW IF EXISTS practitioner_establishments;");

            migrationBuilder.DropTable(
                name: "EstablishmentDocuments");

            migrationBuilder.DropTable(
                name: "EstablishmentPractitioners");

            migrationBuilder.DropTable(
                name: "Establishments");

            migrationBuilder.DropTable(
                name: "EstablishmentSettings");

            migrationBuilder.DropTable(
                name: "OutboxMessages");

            migrationBuilder.DropTable(
                name: "ProcessedIntegrationMessages");

            migrationBuilder.DropTable(
                name: "ProfessionalStates");

            migrationBuilder.DropTable(
                name: "ReferentialEntries");

            migrationBuilder.DropTable(
                name: "Sites");
        }
    }
}
