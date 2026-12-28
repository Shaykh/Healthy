using System;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Payment.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <summary>Tables sous double RLS (établissement, ou patient et personnes à charge).</summary>
        private static readonly string[] ProtectedTables = ["PaymentTransactions", "PaymentEvents", "Refunds", "PayableAppointments"];

        /// <summary>Le journal des transitions est en ajout seul pour le rôle applicatif (RG-069).</summary>
        internal const string AppendOnlySql = """
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_app') THEN
                REVOKE UPDATE, DELETE, TRUNCATE ON TABLE "PaymentEvents" FROM healthy_app;
              END IF;
            END
            $$;
            """;

        /// <summary>Vues de supervision (D15) : ni nom, ni motif, ni page de paiement.</summary>
        internal const string SupervisionViewsSql = """
            CREATE VIEW platform_payments WITH (security_invoker = true) AS
              SELECT "Id", "AppointmentId", "AppointmentCode", "EstablishmentId", "PatientId", "AmountXof", "Channel", "Status", "FailureReason",
                     "PayerPhoneMasked", "Provider", "ProviderReference", "ProviderFeeXof", "PlatformCommissionXof", "RefundedAmountXof",
                     "CreatedAt", "CompletedAt", "UnappliedAt"
              FROM "PaymentTransactions";
            CREATE VIEW platform_refunds WITH (security_invoker = true) AS
              SELECT "Id", "PaymentId", "AmountXof", "Status", "Cause", "CreatedAt", "CompletedAt" FROM "Refunds";
            CREATE VIEW platform_payment_events WITH (security_invoker = true) AS
              SELECT "PaymentId", "Kind", "FromStatus", "ToStatus", "Source", "OccurredAt" FROM "PaymentEvents";
            """;

        /// <summary>Le rôle de supervision lit les vues ; les colonnes de la politique patient (dont <c>guardianships</c>) lui sont nécessaires avec <c>security_invoker</c>.</summary>
        internal const string SystemRoleGrantsSql = """
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_payment_system') THEN
                GRANT SELECT ON platform_payments, platform_refunds, platform_payment_events TO healthy_payment_system;
                GRANT SELECT ("Id", "AppointmentId", "AppointmentCode", "EstablishmentId", "PatientId", "AmountXof", "Channel", "Status", "FailureReason",
                  "PayerPhoneMasked", "Provider", "ProviderReference", "ProviderFeeXof", "PlatformCommissionXof", "RefundedAmountXof",
                  "CreatedAt", "CompletedAt", "UnappliedAt") ON "PaymentTransactions" TO healthy_payment_system;
                GRANT SELECT ("Id", "PaymentId", "EstablishmentId", "PatientId", "AmountXof", "Status", "Cause", "CreatedAt", "CompletedAt")
                  ON "Refunds" TO healthy_payment_system;
                GRANT SELECT ("PaymentId", "EstablishmentId", "PatientId", "Kind", "FromStatus", "ToStatus", "Source", "OccurredAt")
                  ON "PaymentEvents" TO healthy_payment_system;
                GRANT SELECT (dependent_patient_id, guardian_patient_id, removed_at) ON guardianships TO healthy_payment_system;

                CREATE POLICY supervision_read ON "PaymentTransactions" FOR SELECT TO healthy_payment_system USING (true);
                CREATE POLICY supervision_read ON "Refunds" FOR SELECT TO healthy_payment_system USING (true);
                CREATE POLICY supervision_read ON "PaymentEvents" FOR SELECT TO healthy_payment_system USING (true);
              ELSE
                RAISE WARNING 'healthy_payment_system is missing: supervision grants skipped (see docs/RUNBOOKS.md)';
              END IF;
            END
            $$;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
                name: "PayableAppointments",
                columns: table => new
                {
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    BookedByPatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    AmountXof = table.Column<int>(type: "integer", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayableAppointments", x => x.AppointmentId);
                });

            migrationBuilder.CreateTable(
                name: "PaymentTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    BookedByPatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    AmountXof = table.Column<int>(type: "integer", nullable: false),
                    Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    FailureReason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    PayerPhoneMasked = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ProviderReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RedirectUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ProviderFeeXof = table.Column<int>(type: "integer", nullable: false),
                    PlatformCommissionXof = table.Column<int>(type: "integer", nullable: false),
                    RefundedAmountXof = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NextCheckAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UnappliedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentTransactions", x => x.Id);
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
                name: "PaymentEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    ToStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NotificationHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentEvents_PaymentTransactions_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "PaymentTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Refunds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    AmountXof = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Cause = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    ProviderReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NextAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Refunds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Refunds_PaymentTransactions_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "PaymentTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_guardianships_guardian",
                table: "guardianships",
                column: "guardian_patient_id");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_ProcessedAtUtc_LockedUntilUtc_CreatedAtUtc",
                table: "OutboxMessages",
                columns: new[] { "ProcessedAtUtc", "LockedUntilUtc", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PayableAppointments_PatientId",
                table: "PayableAppointments",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentEvents_PaymentId_OccurredAt",
                table: "PaymentEvents",
                columns: new[] { "PaymentId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_EstablishmentId_CreatedAt",
                table: "PaymentTransactions",
                columns: new[] { "EstablishmentId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_NextCheckAt",
                table: "PaymentTransactions",
                column: "NextCheckAt");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_OneOpenPerAppointment",
                table: "PaymentTransactions",
                column: "AppointmentId",
                unique: true,
                filter: "\"Status\" IN ('initiated', 'pending')");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_OneSucceededPerAppointment",
                table: "PaymentTransactions",
                column: "AppointmentId",
                unique: true,
                filter: "\"Status\" IN ('succeeded', 'refunded')");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_PatientId_CreatedAt",
                table: "PaymentTransactions",
                columns: new[] { "PatientId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_ProviderReference",
                table: "PaymentTransactions",
                column: "ProviderReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Refunds_NextAttemptAt",
                table: "Refunds",
                column: "NextAttemptAt");

            migrationBuilder.CreateIndex(
                name: "IX_Refunds_OneAutomaticPerPayment",
                table: "Refunds",
                column: "PaymentId",
                unique: true,
                filter: "\"Cause\" <> 'manual'");

            migrationBuilder.CreateIndex(
                name: "IX_Refunds_PaymentId",
                table: "Refunds",
                column: "PaymentId");

            foreach (var table in ProtectedTables)
            {
                migrationBuilder.EnableEstablishmentRls(table, establishmentColumn: "EstablishmentId");
                migrationBuilder.EnablePatientRls(table, "PatientId", includeGuardians: true);
            }

            // Lecture seule de tous les établissements pour les tâches et les contrôles d'appartenance (portée app.payment_system) ; toute écriture reste sous RLS.
            foreach (var table in (string[])["PaymentTransactions", "Refunds", "PayableAppointments"])
                migrationBuilder.Sql($"""
                    CREATE POLICY payment_system_read ON "{table}" FOR SELECT USING (current_setting('app.payment_system', true) = 'on');
                    """);

            migrationBuilder.Sql(AppendOnlySql);
            migrationBuilder.Sql(SupervisionViewsSql);
            migrationBuilder.Sql(SystemRoleGrantsSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS platform_payment_events, platform_refunds, platform_payments;");

            migrationBuilder.DropTable(
                name: "guardianships");

            migrationBuilder.DropTable(
                name: "OutboxMessages");

            migrationBuilder.DropTable(
                name: "PayableAppointments");

            migrationBuilder.DropTable(
                name: "PaymentEvents");

            migrationBuilder.DropTable(
                name: "ProcessedIntegrationMessages");

            migrationBuilder.DropTable(
                name: "Refunds");

            migrationBuilder.DropTable(
                name: "PaymentTransactions");
        }
    }
}
