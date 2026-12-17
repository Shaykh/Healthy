using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Patient.Infrastructure.Migrations
{
    /// <summary>
    /// Favoris (D8) et projection <c>directory_listings</c>. <c>favorites</c> : RLS <b>activée et forcée</b>, ligne visible et écrivable si <c>PatientId</c> égale <c>app.patient_id</c> (comme <c>Coverages</c>) ;
    /// aucune portée système. <c>directory_listings</c> : données publiques seulement (nom affiché, publication), <b>sans RLS</b> (exception comme <c>search_entries</c> de Directory).
    /// </summary>
    public partial class AddFavorites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "directory_listings",
                columns: table => new
                {
                    TargetKind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Published = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_directory_listings", x => new { x.TargetKind, x.TargetId });
                });

            migrationBuilder.CreateTable(
                name: "favorites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetKind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_favorites", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_favorites_Patient_Target",
                table: "favorites",
                columns: new[] { "PatientId", "TargetKind", "TargetId" },
                unique: true);

            // RLS par patient (D8, P4) : même politique que Coverages.
            migrationBuilder.Sql("""
                ALTER TABLE favorites ENABLE ROW LEVEL SECURITY;
                ALTER TABLE favorites FORCE ROW LEVEL SECURITY;
                CREATE POLICY patient_isolation ON favorites
                  USING ("PatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid)
                  WITH CHECK ("PatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "directory_listings");

            migrationBuilder.DropTable(
                name: "favorites");
        }
    }
}
