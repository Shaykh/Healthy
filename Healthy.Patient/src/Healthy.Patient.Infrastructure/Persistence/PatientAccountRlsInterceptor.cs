using System.Data.Common;
using Healthy.Patient.Application.Abstractions;
using Healthy.Shared.Application.Identity;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Healthy.Patient.Infrastructure.Persistence;

/// <summary>
/// Positionne, à <b>chaque ouverture</b> de connexion, les deux variables de session qui complètent <c>app.patient_id</c> (posée par l'intercepteur de Shared) pour la RLS de <c>Patients</c> :
/// <c>app.keycloak_user_id</c> (le <c>sub</c> du jeton validé : le patient n'est connu que par lui avant la résolution de son identifiant, premier appel compris) et
/// <c>app.patient_system</c> (<c>on</c> seulement dans une portée <see cref="IPatientSystemAccess.Begin"/>, vide sinon). La chaîne vide représente l'absence.
/// </summary>
public sealed class PatientAccountRlsInterceptor(ICurrentUser user, IPatientSystemAccess systemAccess) : DbConnectionInterceptor
{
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
        // Littéral direct (règle Semgrep csharp-sqli) ; les noms doivent rester ceux lus par les politiques de la migration PatientsRowLevelSecurity.
        command.CommandText = "SELECT set_config('app.keycloak_user_id', @keycloak_user_id, false), set_config('app.patient_system', @patient_system, false)";
        AddParameter(command, "@keycloak_user_id", user.IsAuthenticated ? user.Subject ?? string.Empty : string.Empty);
        AddParameter(command, "@patient_system", systemAccess.IsActive ? "on" : string.Empty);
        return command;
    }

    private static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
