using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Appointment.Infrastructure.Migrations
{
    /// <summary>Paiement en ligne (itération 17) : montant figé, retenue et paiement appliqué sur le rendez-vous, pourcentage d'acompte des paramètres ; aucune politique RLS nouvelle (colonnes de tables déjà protégées).</summary>
    public partial class AddOnlinePayment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DepositPercent",
                table: "BookingSettings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "HoldExpiresAt",
                table: "Appointments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OnlineAmountKind",
                table: "Appointments",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OnlineAmountXof",
                table: "Appointments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PaymentId",
                table: "Appointments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<List<Guid>>(
                name: "UnappliedPaymentIds",
                table: "Appointments",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'::uuid[]");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_PendingHold",
                table: "Appointments",
                column: "HoldExpiresAt",
                filter: "\"Status\" = 'pending_payment'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Appointments_PendingHold",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "DepositPercent",
                table: "BookingSettings");

            migrationBuilder.DropColumn(
                name: "HoldExpiresAt",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "OnlineAmountKind",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "OnlineAmountXof",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "PaymentId",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "UnappliedPaymentIds",
                table: "Appointments");
        }
    }
}
