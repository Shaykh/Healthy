using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Migrations.Operations.Builders;

namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>
/// Politique RLS PostgreSQL des tables <b>transverses au patient</b> (sans <c>establishment_id</c>, DAT § 3, itération 13) : la ligne est visible et écrivable quand
/// son patient est le patient actif (<c>app.patient_id</c>), ou, si la table <c>guardianships</c> du service existe, quand le patient actif est responsable
/// (lien non retiré) du patient de la ligne. Le contrôle fin (représentant légal ou aidant) relève de <c>IAccessGuard</c>.
/// </summary>
public static partial class PatientRlsMigrationExtensions
{
    /// <summary>Nom de la politique créée sur chaque table.</summary>
    public const string PolicyName = "patient_isolation";

    /// <summary>
    /// Active la RLS (<c>ENABLE</c> et <c>FORCE</c>) sur <paramref name="table"/> et crée la politique <see cref="PolicyName"/> ; sans contexte patient, aucune ligne.
    /// </summary>
    /// <param name="migrationBuilder">Constructeur de la migration.</param>
    /// <param name="table">Nom de la table.</param>
    /// <param name="patientColumn">Colonne du patient.</param>
    /// <param name="includeGuardians">Ajoute les lignes des personnes à charge du patient actif (projection <c>guardianships</c> du service).</param>
    public static OperationBuilder<SqlOperation> EnablePatientRls(
        this MigrationBuilder migrationBuilder, string table, string patientColumn = "patient_id", bool includeGuardians = false)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        return migrationBuilder.Sql(BuildSql(table, patientColumn, includeGuardians));
    }

    /// <summary>Génère le SQL de <see cref="EnablePatientRls"/> (exposé aux tests).</summary>
    internal static string BuildSql(string table, string patientColumn = "patient_id", bool includeGuardians = false)
    {
        var t = Quote(table);
        var c = Quote(patientColumn);
        var predicate = $"{c} = NULLIF(current_setting('app.patient_id', true), '')::uuid";
        if (includeGuardians)
            predicate += $"\n    OR EXISTS (SELECT 1 FROM guardianships g WHERE g.dependent_patient_id = {t}.{c} AND g.removed_at IS NULL\n               AND g.guardian_patient_id = NULLIF(current_setting('app.patient_id', true), '')::uuid)";

        return $"""
            ALTER TABLE {t} ENABLE ROW LEVEL SECURITY;
            ALTER TABLE {t} FORCE ROW LEVEL SECURITY;
            CREATE POLICY {PolicyName} ON {t}
              USING (
                {predicate}
              )
              WITH CHECK (
                {predicate}
              );
            """;
    }

    private static string Quote(string identifier)
    {
        if (!IdentifierPattern().IsMatch(identifier))
            throw new ArgumentException($"'{identifier}' is not a valid SQL identifier.", nameof(identifier));
        return $"\"{identifier}\"";
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex IdentifierPattern();
}
