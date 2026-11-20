using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.MedicalRecords.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProcessedMessageStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<DateTime>(
                name: "ProcessedAtUtc",
                table: "ProcessedIntegrationMessages",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Les claims « en cours » (ProcessedAtUtc nulle) deviennent des lignes « traitées » pour respecter la contrainte NOT NULL.
            migrationBuilder.Sql("UPDATE \"ProcessedIntegrationMessages\" SET \"ProcessedAtUtc\" = now() WHERE \"ProcessedAtUtc\" IS NULL;");

            migrationBuilder.AlterColumn<DateTime>(
                name: "ProcessedAtUtc",
                table: "ProcessedIntegrationMessages",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldNullable: true);
        }
    }
}
