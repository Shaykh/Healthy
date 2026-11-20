using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.MedicalRecords.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RegistrationRecordUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_MedicalRecords_PatientId_Registration_Unique",
                table: "MedicalRecords",
                column: "PatientId",
                unique: true,
                filter: "\"RecordType\" = 'Registration'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MedicalRecords_PatientId_Registration_Unique",
                table: "MedicalRecords");
        }
    }
}
