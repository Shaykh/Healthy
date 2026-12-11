using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Directory.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Migration de données : référentiels initiaux (D15, validés le 08/12/2026) lus dans la ressource embarquée <c>Seed/referentials.json</c> :
    /// 13 communes du district d'Abidjan, 10 professions (<c>requiresOrderRegistration</c> : oui pour médecin, chirurgien-dentiste, pharmacien et sage-femme ;
    /// non pour les autres, dont infirmier), 22 spécialités. Les types de colonnes sont donnés explicitement : la migration n'a pas de modèle cible (pas de fichier Designer). <c>ReferentialEntries</c> est transverse (sans RLS) : l'insertion ne demande aucun contexte.
    /// </summary>
    [DbContext(typeof(DirectoryDbContext))]
    [Migration("20261208170000_SeedReferentials")]
    public partial class SeedReferentials : Migration
    {
        private const string ResourceName = "Healthy.Directory.Seed.referentials.json";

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
                values[i, 5] = seed[i].RequiresOrderRegistration;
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
            using var stream = typeof(SeedReferentials).GetTypeInfo().Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' not found.");
            return JsonSerializer.Deserialize<List<SeedEntry>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidOperationException("The referentials seed is empty.");
        }

        private sealed record SeedEntry(string Kind, string Code, string Label, string ParentCode, bool? RequiresOrderRegistration);
    }
}
