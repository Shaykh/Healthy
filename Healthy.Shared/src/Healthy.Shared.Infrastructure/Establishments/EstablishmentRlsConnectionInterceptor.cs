using System.Data.Common;
using Healthy.Shared.Application.Establishments;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>
/// Positionne les variables de session PostgreSQL de la RLS (<c>app.establishment_id</c> et <c>app.patient_id</c>) à <b>chaque ouverture</b> de connexion (D3),
/// avec <c>set_config(nom, valeur, false)</c> ; la chaîne vide représente un contexte absent. Les connexions étant poolées, la réinitialisation à
/// chaque ouverture évite qu'un contexte précédent fuie d'une requête à l'autre ; la politique lit les variables par <c>NULLIF(…, '')::uuid</c>.
/// </summary>
/// <remarks>Le contexte est lu à l'ouverture : un changement de contexte n'est pas propagé à une connexion déjà ouverte (voir <see cref="IEstablishmentContextAccessor"/>).</remarks>
public sealed class EstablishmentRlsConnectionInterceptor(IEstablishmentContext context) : DbConnectionInterceptor
{
    /// <summary>Nom de la variable de session de l'établissement actif.</summary>
    public const string EstablishmentSetting = "app.establishment_id";

    /// <summary>Nom de la variable de session du patient actif.</summary>
    public const string PatientSetting = "app.patient_id";

    /// <inheritdoc />
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = CreateCommand(connection);
        command.ExecuteNonQuery();
    }

    /// <inheritdoc />
    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var command = CreateCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand CreateCommand(DbConnection connection)
    {
        var command = connection.CreateCommand();
        // Littéral affecté directement, sans constante ni concaténation : la règle Semgrep csharp-sqli signale toute autre forme, même construite
        // à partir de constantes. Les noms de variables doivent rester ceux de EstablishmentSetting et PatientSetting (vérifié par les tests).
        command.CommandText = "SELECT set_config('app.establishment_id', @establishment_id, false), set_config('app.patient_id', @patient_id, false)";
        AddParameter(command, "@establishment_id", context.EstablishmentId);
        AddParameter(command, "@patient_id", context.PatientId);
        return command;
    }

    private static void AddParameter(DbCommand command, string name, Guid? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value?.ToString() ?? string.Empty;
        command.Parameters.Add(parameter);
    }
}
