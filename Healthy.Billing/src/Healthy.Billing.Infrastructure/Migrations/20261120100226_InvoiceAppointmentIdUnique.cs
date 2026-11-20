using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceAppointmentIdUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Invoices_AppointmentId_Draft_Unique",
                table: "Invoices");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_AppointmentId_Unique",
                table: "Invoices",
                column: "AppointmentId",
                unique: true,
                filter: "\"AppointmentId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Invoices_AppointmentId_Unique",
                table: "Invoices");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_AppointmentId_Draft_Unique",
                table: "Invoices",
                column: "AppointmentId",
                unique: true,
                filter: "\"AppointmentId\" IS NOT NULL AND \"Status\" = 0");
        }
    }
}
