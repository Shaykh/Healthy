using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Staff.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DepartmentRepresentsService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Staff_Service",
                table: "Staff");

            migrationBuilder.DropColumn(
                name: "Service",
                table: "Staff");

            migrationBuilder.CreateIndex(
                name: "IX_Staff_Department",
                table: "Staff",
                column: "Department");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Staff_Department",
                table: "Staff");

            migrationBuilder.AddColumn<string>(
                name: "Service",
                table: "Staff",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Staff_Service",
                table: "Staff",
                column: "Service");
        }
    }
}
