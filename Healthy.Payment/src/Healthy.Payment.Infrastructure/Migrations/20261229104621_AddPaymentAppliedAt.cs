using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Payment.Infrastructure.Migrations
{
    /// <summary>
    /// Date d'application d'un paiement au rendez-vous (REV-17-002) : colonne facultative, ajoutée à la vue de supervision. Une instance de la version précédente
    /// fonctionne avec ce schéma (elle ignore la colonne).
    /// </summary>
    public partial class AddPaymentAppliedAt : Migration
    {
        private const string PaymentColumns =
            """
            "Id", "AppointmentId", "AppointmentCode", "EstablishmentId", "PatientId", "AmountXof", "Channel", "Status", "FailureReason",
                   "PayerPhoneMasked", "Provider", "ProviderReference", "ProviderFeeXof", "PlatformCommissionXof", "RefundedAmountXof",
                   "CreatedAt", "CompletedAt", "UnappliedAt"
            """;

        /// <summary>
        /// Reprise : les succès déjà en base sont tenus pour appliqués, leur confirmation n'ayant pas été consommée. La table est en RLS <c>FORCE</c>, à laquelle le rôle de
        /// migration est soumis : sans la suspendre, la mise à jour ne verrait aucune ligne. Le tout est dans la transaction de la migration.
        /// </summary>
        internal const string BackfillSql = """
            ALTER TABLE "PaymentTransactions" NO FORCE ROW LEVEL SECURITY;
            UPDATE "PaymentTransactions" SET "AppliedAt" = "CompletedAt" WHERE "Status" = 'succeeded' AND "UnappliedAt" IS NULL;
            ALTER TABLE "PaymentTransactions" FORCE ROW LEVEL SECURITY;
            """;

        private const string GrantSql = """
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_payment_system') THEN
                GRANT SELECT ("AppliedAt") ON "PaymentTransactions" TO healthy_payment_system;
              END IF;
            END
            $$;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AppliedAt",
                table: "PaymentTransactions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql(BackfillSql);

            // Colonne ajoutée en fin de vue : les droits accordés sur la vue sont conservés.
            migrationBuilder.Sql($"""
                CREATE OR REPLACE VIEW platform_payments WITH (security_invoker = true) AS
                  SELECT {PaymentColumns}, "AppliedAt"
                  FROM "PaymentTransactions";
                """);
            migrationBuilder.Sql(GrantSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Une vue ne perd pas de colonne par remplacement : elle est recréée, et le droit de lecture reposé.
            migrationBuilder.Sql($"""
                DROP VIEW platform_payments;
                CREATE VIEW platform_payments WITH (security_invoker = true) AS
                  SELECT {PaymentColumns}
                  FROM "PaymentTransactions";
                """);
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_payment_system') THEN
                    GRANT SELECT ON platform_payments TO healthy_payment_system;
                  END IF;
                END
                $$;
                """);

            migrationBuilder.DropColumn(
                name: "AppliedAt",
                table: "PaymentTransactions");
        }
    }
}
