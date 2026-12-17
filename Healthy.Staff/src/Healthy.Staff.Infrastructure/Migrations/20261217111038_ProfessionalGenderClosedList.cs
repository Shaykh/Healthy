using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Staff.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProfessionalGenderClosedList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Itération 14 : le genre devient une liste fermée ; les valeurs reconnues (insensibles à la casse et aux espaces) sont normalisées, les autres passent à « non renseigné ».
            migrationBuilder.Sql("""
                UPDATE "Professionals"
                SET "Gender" = CASE lower(btrim("Gender")) WHEN 'female' THEN 'female' WHEN 'male' THEN 'male' ELSE NULL END
                WHERE "Gender" IS NOT NULL;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Professionals_Gender",
                table: "Professionals",
                sql: "\"Gender\" IN ('female', 'male')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Professionals_Gender",
                table: "Professionals");
        }
    }
}
