using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;
using NpgsqlTypes;

#nullable disable

namespace Healthy.Directory.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Itération 14, D3 et D4 : projection de recherche publique de l'annuaire. Tables <c>SearchEntries</c> (position et vecteur de texte générés, index GIN, trigrammes, GiST, btree),
    /// <c>PractitionerProfiles</c>, <c>PublicActs</c>, <c>PractitionerAvailabilities</c> et <c>CoverageCatalogStates</c>. <b>Aucune de ces tables n'est sous RLS</b> : données publiques
    /// seulement (exception figée par <c>PublicTablesArchitectureTests</c>). Le rôle applicatif y accède par les droits par défaut du propriétaire des migrations.
    /// </summary>
    public partial class AddSearchProjection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CoverageCatalogStates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    VersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ImportedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ConventionedEstablishmentIds = table.Column<Guid[]>(type: "uuid[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoverageCatalogStates", x => x.Id);
                    table.CheckConstraint("CK_CoverageCatalogStates_Singleton", "\"Id\" = 1");
                });

            migrationBuilder.CreateTable(
                name: "PractitionerAvailabilities",
                columns: table => new
                {
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    NextAvailableAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PractitionerAvailabilities", x => new { x.ProfessionalId, x.SiteId });
                });

            migrationBuilder.CreateTable(
                name: "PractitionerProfiles",
                columns: table => new
                {
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Gender = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    Profession = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SpecialtyCodes = table.Column<string[]>(type: "text[]", nullable: false),
                    Bio = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PractitionerProfiles", x => x.ProfessionalId);
                });

            migrationBuilder.CreateTable(
                name: "PublicActs",
                columns: table => new
                {
                    ActId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    FeeXof = table.Column<int>(type: "integer", nullable: false),
                    DepositXof = table.Column<int>(type: "integer", nullable: false),
                    CmuCovered = table.Column<bool>(type: "boolean", nullable: false),
                    OnlineBooking = table.Column<bool>(type: "boolean", nullable: false),
                    Deleted = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicActs", x => x.ActId);
                });

            migrationBuilder.CreateTable(
                name: "SearchEntries",
                columns: table => new
                {
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EstablishmentKind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    NameNormalized = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SearchText = table.Column<string>(type: "text", nullable: false),
                    SpecialtyCodes = table.Column<string[]>(type: "text[]", nullable: false),
                    ProfessionCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Gender = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    CommuneCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NeighbourhoodCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SiteName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AddressLine = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Landmark = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    OpeningHoursJson = table.Column<string>(type: "jsonb", nullable: true),
                    Latitude = table.Column<double>(type: "double precision", nullable: true),
                    Longitude = table.Column<double>(type: "double precision", nullable: true),
                    FeeMinXof = table.Column<int>(type: "integer", nullable: true),
                    AcceptsCmu = table.Column<bool>(type: "boolean", nullable: false),
                    Modes = table.Column<string[]>(type: "text[]", nullable: false),
                    PaymentMeans = table.Column<string[]>(type: "text[]", nullable: false),
                    Verified = table.Column<bool>(type: "boolean", nullable: false),
                    Published = table.Column<bool>(type: "boolean", nullable: false),
                    NextAvailableAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SponsoredUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Location = table.Column<Point>(type: "geography(Point,4326)", nullable: true, computedColumnSql: "CASE WHEN \"Latitude\" IS NULL OR \"Longitude\" IS NULL THEN NULL ELSE ST_SetSRID(ST_MakePoint(\"Longitude\", \"Latitude\"), 4326)::geography END", stored: true),
                    SearchVector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true, computedColumnSql: "to_tsvector('french', \"SearchText\")", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchEntries", x => new { x.Kind, x.TargetId, x.SiteId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_PublicActs_EstablishmentId",
                table: "PublicActs",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_PublicActs_ProfessionalId",
                table: "PublicActs",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchEntries_CommuneCode",
                table: "SearchEntries",
                column: "CommuneCode");

            migrationBuilder.CreateIndex(
                name: "IX_SearchEntries_EstablishmentId",
                table: "SearchEntries",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchEntries_Kind_TargetId",
                table: "SearchEntries",
                columns: new[] { "Kind", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_SearchEntries_Location",
                table: "SearchEntries",
                column: "Location")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "IX_SearchEntries_NameNormalized",
                table: "SearchEntries",
                column: "NameNormalized")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_SearchEntries_NextAvailableAt",
                table: "SearchEntries",
                column: "NextAvailableAt");

            migrationBuilder.CreateIndex(
                name: "IX_SearchEntries_SearchVector",
                table: "SearchEntries",
                column: "SearchVector")
                .Annotation("Npgsql:IndexMethod", "gin");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CoverageCatalogStates");

            migrationBuilder.DropTable(
                name: "PractitionerAvailabilities");

            migrationBuilder.DropTable(
                name: "PractitionerProfiles");

            migrationBuilder.DropTable(
                name: "PublicActs");

            migrationBuilder.DropTable(
                name: "SearchEntries");
        }
    }
}
