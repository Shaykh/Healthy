using Healthy.Staff.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Staff.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(StaffDbContext))]
    [Migration("20260217170000_AddServiceAndSpecialties")]
    public partial class AddServiceAndSpecialties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Service",
                table: "Staff",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Specialties",
                table: "Staff",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateIndex(
                name: "IX_Staff_Service",
                table: "Staff",
                column: "Service");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Staff_Service",
                table: "Staff");

            migrationBuilder.DropColumn(
                name: "Service",
                table: "Staff");

            migrationBuilder.DropColumn(
                name: "Specialties",
                table: "Staff");
        }
    }
}
