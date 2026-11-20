using Healthy.Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(BillingDbContext))]
    [Migration("20260302120000_AddAppointmentIdToInvoices")]
    public partial class AddAppointmentIdToInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AppointmentId",
                table: "Invoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_AppointmentId_Status",
                table: "Invoices",
                columns: new[] { "AppointmentId", "Status" },
                filter: "\"AppointmentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_AppointmentId_Draft_Unique",
                table: "Invoices",
                column: "AppointmentId",
                unique: true,
                filter: "\"AppointmentId\" IS NOT NULL AND \"Status\" = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Invoices_AppointmentId_Draft_Unique",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_AppointmentId_Status",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "AppointmentId",
                table: "Invoices");
        }
    }
}
