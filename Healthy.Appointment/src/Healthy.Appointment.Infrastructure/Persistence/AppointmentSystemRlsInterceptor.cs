using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>
/// Pose <c>app.appointment_system</c> à chaque ouverture de connexion (D12, V13) : <c>on</c> dans une portée système ouverte par <see cref="AppointmentSystemAccess"/>, vide sinon.
/// Le nom est celui lu par la politique <c>appointment_system_access</c> de la migration <c>AddBooking</c>.
/// </summary>
public sealed class AppointmentSystemRlsInterceptor(AppointmentSystemAccess systemAccess) : DbConnectionInterceptor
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
        command.CommandText = "SELECT set_config('app.appointment_system', @appointment_system, false)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@appointment_system";
        parameter.Value = systemAccess.IsActive ? "on" : string.Empty;
        command.Parameters.Add(parameter);
        return command;
    }
}
