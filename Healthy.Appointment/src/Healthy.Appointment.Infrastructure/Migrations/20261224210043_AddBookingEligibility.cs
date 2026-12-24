using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Appointment.Infrastructure.Migrations
{
    /// <summary>Projections des contrôles de réservation (US-003 c1, US-005 c1) : consentements au traitement des données et champs de profil manquants, hors RLS (identifiants et noms de champs).</summary>
    public partial class AddBookingEligibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BookingConsents",
                columns: table => new
                {
                    ConsentId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revoked = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingConsents", x => x.ConsentId);
                });

            migrationBuilder.CreateTable(
                name: "BookingProfiles",
                columns: table => new
                {
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    MissingFields = table.Column<List<string>>(type: "text[]", nullable: true),
                    Erased = table.Column<bool>(type: "boolean", nullable: false),
                    LastEventAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingProfiles", x => x.PatientId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BookingConsents_PatientId",
                table: "BookingConsents",
                column: "PatientId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookingConsents");

            migrationBuilder.DropTable(
                name: "BookingProfiles");
        }
    }
}
