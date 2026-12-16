using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Notification.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PurgedPatientContactHasNoPhone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_PatientContacts_PurgedHasNoPhone",
                table: "PatientContacts",
                sql: "\"DeletedAt\" IS NULL OR \"Phone\" = ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PatientContacts_PurgedHasNoPhone",
                table: "PatientContacts");
        }
    }
}
