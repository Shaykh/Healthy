using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Directory.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Migration de données (itération 14, D7) : quartiers principaux des 13 communes d'Abidjan, validés par l'utilisateur le 17/12/2026 et lus dans la ressource
    /// embarquée <c>Seed/neighbourhoods.json</c> ; <c>parentCode</c> est le code de la commune amorcée par <see cref="SeedReferentials"/>, le code d'un quartier est
    /// <c>&lt;commune&gt;-&lt;quartier&gt;</c>. À vérifier auprès d'un référent local en recette : une correction passe par une migration ultérieure (désactivation, jamais suppression).
    /// Comme <see cref="SeedReferentials"/>, pas de fichier Designer et types de colonnes explicites ; <c>ReferentialEntries</c> est transverse (sans RLS).
    /// </summary>
    [DbContext(typeof(DirectoryDbContext))]
    [Migration("20261217130000_SeedNeighbourhoods")]
    public partial class SeedNeighbourhoods : Migration
    {
        private const string ResourceName = "Healthy.Directory.Seed.neighbourhoods.json";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var seed = ReadSeed();
            var values = new object[seed.Count, 6];
            for (var i = 0; i < seed.Count; i++)
            {
                values[i, 0] = seed[i].Kind;
                values[i, 1] = seed[i].Code;
                values[i, 2] = seed[i].Label;
                values[i, 3] = seed[i].ParentCode;
                values[i, 4] = true;
                values[i, 5] = null;
            }

            migrationBuilder.InsertData(
                table: "ReferentialEntries",
                columns: ["Kind", "Code", "Label", "ParentCode", "Active", "RequiresOrderRegistration"],
                columnTypes: ["character varying(50)", "character varying(100)", "character varying(200)", "character varying(100)", "boolean", "boolean"],
                values: values);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var entry in ReadSeed())
            {
                migrationBuilder.DeleteData(
                    table: "ReferentialEntries",
                    keyColumns: ["Kind", "Code"],
                    keyColumnTypes: ["character varying(50)", "character varying(100)"],
                    keyValues: [entry.Kind, entry.Code]);
            }
        }

        private static List<SeedEntry> ReadSeed()
        {
            using var stream = typeof(SeedNeighbourhoods).GetTypeInfo().Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' not found.");
            return JsonSerializer.Deserialize<List<SeedEntry>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidOperationException("The neighbourhoods seed is empty.");
        }

        private sealed record SeedEntry(string Kind, string Code, string Label, string ParentCode);
    }
}
