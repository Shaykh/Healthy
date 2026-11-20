using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Noms de table et de colonnes de <see cref="ProcessedIntegrationMessage"/> lus dans le modèle EF (REV-02-006), déjà cités pour PostgreSQL.
/// Évite d'écrire en dur le nom de la table dans le SQL brut du magasin et de la purge, comme l'outbox (itération 01) : un DbContext qui
/// changerait le nom, le schéma ou une colonne reste cohérent avec le SQL.
/// </summary>
internal sealed record ProcessedMessageTable(string Table, string MessageId, string ProcessedAtUtc, string ExpiresAtUtc)
{
    /// <summary>Résout les noms depuis le modèle du <paramref name="dbContext"/>.</summary>
    /// <exception cref="InvalidOperationException"><see cref="ProcessedIntegrationMessage"/> n'est pas mappée sur une table.</exception>
    public static ProcessedMessageTable From(DbContext dbContext)
    {
        var entity = dbContext.Model.FindEntityType(typeof(ProcessedIntegrationMessage))
            ?? throw new InvalidOperationException($"{nameof(ProcessedIntegrationMessage)} is not part of the DbContext model.");
        var tableName = entity.GetTableName()
            ?? throw new InvalidOperationException($"{nameof(ProcessedIntegrationMessage)} is not mapped to a table.");
        var schema = entity.GetSchema();
        var storeObject = StoreObjectIdentifier.Table(tableName, schema);

        string Column(string property) =>
            Quote(entity.FindProperty(property)?.GetColumnName(storeObject)
                ?? throw new InvalidOperationException($"Property {property} of {nameof(ProcessedIntegrationMessage)} is not mapped to a column."));

        return new ProcessedMessageTable(
            schema is null ? Quote(tableName) : $"{Quote(schema)}.{Quote(tableName)}",
            Column(nameof(ProcessedIntegrationMessage.MessageId)),
            Column(nameof(ProcessedIntegrationMessage.ProcessedAtUtc)),
            Column(nameof(ProcessedIntegrationMessage.ExpiresAtUtc)));
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
}
