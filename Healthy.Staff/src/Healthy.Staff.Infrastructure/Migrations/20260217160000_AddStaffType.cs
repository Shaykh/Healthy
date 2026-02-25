using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Staff.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StaffType",
                table: "Staff",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Staff_StaffType",
                table: "Staff",
                column: "StaffType");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Staff_StaffType",
                table: "Staff");

            migrationBuilder.DropColumn(
                name: "StaffType",
                table: "Staff");
        }
    }
}
