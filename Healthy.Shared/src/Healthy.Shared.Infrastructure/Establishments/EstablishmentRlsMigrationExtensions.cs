using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Migrations.Operations.Builders;

namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>Politique RLS PostgreSQL de l'isolation par établissement (DAT § 3), à appeler dans la migration qui crée la table.</summary>
public static partial class EstablishmentRlsMigrationExtensions
{
    /// <summary>Nom de la politique créée sur chaque table.</summary>
    public const string PolicyName = "establishment_isolation";

    /// <summary>
    /// Active la RLS sur <paramref name="table"/> (<c>ENABLE</c> et <c>FORCE ROW LEVEL SECURITY</c>, ce dernier pour que le propriétaire y soit aussi soumis)
    /// et crée la politique <see cref="PolicyName"/> : <c>establishment_id = NULLIF(current_setting('app.establishment_id', true), '')::uuid</c>,
    /// plus <c>OR patient_id = NULLIF(current_setting('app.patient_id', true), '')::uuid</c> si <paramref name="patientColumn"/> est donné.
    /// <c>USING</c> et <c>WITH CHECK</c> sont identiques (D13 : au niveau base, une écriture au titre d'un patient est acceptée dans tout établissement ;
    /// son contrôle relève de <c>IAccessGuard</c>). <c>NULLIF</c> évite l'erreur de conversion de la chaîne vide : sans contexte, aucune ligne.
    /// </summary>
    /// <remarks>
    /// <b>Migrations de données (REV-09-009)</b> : <c>FORCE</c> soumet aussi <c>healthy_migrator</c> (propriétaire sans <c>BYPASSRLS</c>) à la politique. Une migration
    /// s'exécute sans <c>app.establishment_id</c> : un <c>UPDATE</c> ou un <c>DELETE</c> de reprise touche 0 ligne sans erreur et un <c>INSERT</c> est refusé (<c>42501</c>).
    /// Procédé : <c>SELECT set_config('app.establishment_id', '&lt;uuid&gt;', true)</c> par établissement dans la transaction de la migration, ou un rôle de maintenance
    /// <c>BYPASSRLS</c> distinct, jamais utilisé par les services (voir <c>docs/RUNBOOKS.md</c>).
    /// </remarks>
    /// <param name="migrationBuilder">Constructeur de la migration.</param>
    /// <param name="table">Nom de la table (sans guillemets).</param>
    /// <param name="patientColumn">Colonne du patient pour la portée patient, ou <see langword="null"/>.</param>
    /// <param name="establishmentColumn">Colonne de l'établissement.</param>
    /// <param name="schema">Schéma de la table, ou <see langword="null"/> pour le schéma par défaut.</param>
    public static OperationBuilder<SqlOperation> EnableEstablishmentRls(
        this MigrationBuilder migrationBuilder,
        string table,
        string? patientColumn = null,
        string establishmentColumn = "establishment_id",
        string? schema = null)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        return migrationBuilder.Sql(BuildSql(table, patientColumn, establishmentColumn, schema));
    }

    /// <summary>Génère le SQL de <see cref="EnableEstablishmentRls"/> (exposé aux tests).</summary>
    internal static string BuildSql(string table, string? patientColumn = null, string establishmentColumn = "establishment_id", string? schema = null)
    {
        var qualifiedTable = (schema is null ? string.Empty : Quote(schema) + ".") + Quote(table);

        var predicate = $"{Quote(establishmentColumn)} = NULLIF(current_setting('app.establishment_id', true), '')::uuid";
        if (patientColumn is not null)
            predicate += $"\n    OR {Quote(patientColumn)} = NULLIF(current_setting('app.patient_id', true), '')::uuid";

        return $"""
            ALTER TABLE {qualifiedTable} ENABLE ROW LEVEL SECURITY;
            ALTER TABLE {qualifiedTable} FORCE ROW LEVEL SECURITY;
            CREATE POLICY {PolicyName} ON {qualifiedTable}
              USING (
                {predicate}
              )
              WITH CHECK (
                {predicate}
              );
            """;
    }

    /// <summary>Met un identifiant entre guillemets ; refuse tout caractère autre qu'une lettre, un chiffre ou un tiret bas (le SQL est construit par concaténation).</summary>
    private static string Quote(string identifier)
    {
        if (!IdentifierPattern().IsMatch(identifier))
            throw new ArgumentException($"'{identifier}' is not a valid SQL identifier.", nameof(identifier));
        return $"\"{identifier}\"";
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex IdentifierPattern();
}
