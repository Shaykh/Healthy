using System;
using System.Linq;
using Healthy.Appointment.Domain.Booking;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Appointment.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBooking : Migration
    {
        /// <summary>Contrainte d'exclusion des rendez-vous actifs d'un même patient (D4) : partielle, sur les statuts actifs seulement, sans condition d'établissement.</summary>
        internal static readonly string PatientExclusionSql = $"""
            ALTER TABLE "Appointments" ADD CONSTRAINT appointments_patient_no_overlap
              EXCLUDE USING gist ("PatientId" WITH =, tstzrange("Start", "End", '[)') WITH &&)
              WHERE ("Status" IN ({string.Join(", ", AppointmentStatusRules.ActiveWire.Select(status => $"'{status}'"))}));
            """;

        /// <summary>Politique de la portée système nommée sur une table de liste d'attente (D12, V13) : lecture et écriture quand <c>app.appointment_system</c> vaut <c>on</c>.</summary>
        internal static string SystemScopePolicySql(string table) => $"""
            CREATE POLICY appointment_system_access ON "{table}"
              USING (current_setting('app.appointment_system', true) = 'on')
              WITH CHECK (current_setting('app.appointment_system', true) = 'on');
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Appointments");

            migrationBuilder.AddColumn<int>(
                name: "FreeCancellationHours",
                table: "BookingSettings",
                type: "integer",
                nullable: false,
                defaultValue: 24);

            migrationBuilder.AddColumn<bool>(
                name: "OnSitePaymentAllowed",
                table: "BookingSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "Suspended",
                table: "BookingSettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "SuspendedUntil",
                table: "BookingSettings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SuspensionEventAt",
                table: "BookingSettings",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "DepositXof",
                table: "Acts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FeeXof",
                table: "Acts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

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

            migrationBuilder.CreateTable(
                name: "Listings",
                columns: table => new
                {
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Published = table.Column<bool>(type: "boolean", nullable: false),
                    LastEventAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Listings", x => new { x.Kind, x.TargetId });
                });

            migrationBuilder.CreateTable(
                name: "WaitlistEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    RegisteredByPatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalDisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    WantedFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    WantedTo = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaitlistEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WaitlistOffers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientPatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    SlotEstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SiteName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ProfessionalDisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Start = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    End = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SlotId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaitlistOffers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Appointments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    BookedByPatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Start = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    End = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PaymentMode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    AmountXof = table.Column<int>(type: "integer", nullable: false),
                    ActLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ProfessionalDisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SiteName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CancellableFreeUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelledBy = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Appointments", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_Code",
                table: "Appointments",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_EstablishmentId_ProfessionalId_Start",
                table: "Appointments",
                columns: new[] { "EstablishmentId", "ProfessionalId", "Start" });

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_PatientId_Start",
                table: "Appointments",
                columns: new[] { "PatientId", "Start" });

            migrationBuilder.CreateIndex(
                name: "ix_guardianships_guardian",
                table: "guardianships",
                column: "guardian_patient_id");

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistEntries_PatientId_ProfessionalId",
                table: "WaitlistEntries",
                columns: new[] { "PatientId", "ProfessionalId" },
                unique: true,
                filter: "\"Status\" = 'active'");

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistEntries_ProfessionalId_Status",
                table: "WaitlistEntries",
                columns: new[] { "ProfessionalId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistOffers_EntryId_SlotId",
                table: "WaitlistOffers",
                columns: new[] { "EntryId", "SlotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistOffers_Status_ExpiresAt",
                table: "WaitlistOffers",
                columns: new[] { "Status", "ExpiresAt" });


            // Rendez-vous : double RLS, permissive (établissement actif OU patient actif et personnes à sa charge). Politiques « establishment_isolation » et « patient_isolation » de Shared.
            migrationBuilder.EnableEstablishmentRls("Appointments", establishmentColumn: "EstablishmentId");
            migrationBuilder.EnablePatientRls("Appointments", "PatientId", includeGuardians: true);
            // D10 : lecture seule sous la portée système, pour retrouver les établissements des rendez-vous d'un praticien suspendu (l'annulation passe par la politique d'établissement).
            migrationBuilder.Sql("""
                CREATE POLICY appointment_system_read ON "Appointments" FOR SELECT
                  USING (current_setting('app.appointment_system', true) = 'on');
                """);

            // Liste d'attente : RLS par patient (avec les personnes à charge) ; la portée système nommée (app.appointment_system, motifs fermés) ouvre la lecture et l'écriture au-delà du patient actif.
            foreach (var table in new[] { "WaitlistEntries", "WaitlistOffers" })
            {
                migrationBuilder.EnablePatientRls(table, "PatientId", includeGuardians: true);
                migrationBuilder.Sql(SystemScopePolicySql(table));
            }

            // Contrainte d'exclusion des rendez-vous actifs d'un même patient, tous établissements (D4, RG-034) : le patient ne peut être à deux endroits à la fois.
            migrationBuilder.Sql(PatientExclusionSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Les politiques disparaissent avec les tables.

            migrationBuilder.DropTable(
                name: "guardianships");

            migrationBuilder.DropTable(
                name: "Listings");

            migrationBuilder.DropTable(
                name: "WaitlistEntries");

            migrationBuilder.DropTable(
                name: "WaitlistOffers");

            migrationBuilder.DropTable(
                name: "Appointments");

            migrationBuilder.DropColumn(
                name: "FreeCancellationHours",
                table: "BookingSettings");

            migrationBuilder.DropColumn(
                name: "OnSitePaymentAllowed",
                table: "BookingSettings");

            migrationBuilder.DropColumn(
                name: "Suspended",
                table: "BookingSettings");

            migrationBuilder.DropColumn(
                name: "SuspendedUntil",
                table: "BookingSettings");

            migrationBuilder.DropColumn(
                name: "SuspensionEventAt",
                table: "BookingSettings");

            migrationBuilder.DropColumn(
                name: "DepositXof",
                table: "Acts");

            migrationBuilder.DropColumn(
                name: "FeeXof",
                table: "Acts");

            migrationBuilder.CreateTable(
                name: "Appointments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Appointments", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_Code",
                table: "Appointments",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_DateRange",
                table: "Appointments",
                columns: new[] { "StartTime", "EndTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_PatientId",
                table: "Appointments",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_StaffId",
                table: "Appointments",
                column: "StaffId");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_StartTime",
                table: "Appointments",
                column: "StartTime");
        }
    }
}
