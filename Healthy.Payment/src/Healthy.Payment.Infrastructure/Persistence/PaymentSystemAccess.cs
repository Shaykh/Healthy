using System.Data.Common;
using Healthy.Payment.Application.Ports;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Healthy.Payment.Infrastructure.Persistence;

/// <summary>Portée système à état asynchrone (singleton) ; rien ne l'ouvre par défaut.</summary>
public sealed class PaymentSystemAccess : IPaymentSystemAccess
{
    private readonly AsyncLocal<PaymentSystemReason?> _current = new();

    public bool IsActive => _current.Value is not null;

    public PaymentSystemReason? Reason => _current.Value;

    public IDisposable Begin(PaymentSystemReason reason)
    {
        var previous = _current.Value;
        _current.Value = reason;
        return new Restorer(this, previous);
    }

    private sealed class Restorer(PaymentSystemAccess owner, PaymentSystemReason? previous) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                owner._current.Value = previous;
        }
    }
}

/// <summary>Pose <c>app.payment_system</c> à chaque ouverture de connexion : <c>on</c> dans une portée système (lecture seule, politiques <c>payment_system_read</c>), vide sinon.</summary>
public sealed class PaymentSystemRlsInterceptor(PaymentSystemAccess systemAccess) : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = CreateCommand(connection);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var command = CreateCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand CreateCommand(DbConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.payment_system', @payment_system, false)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@payment_system";
        parameter.Value = systemAccess.IsActive ? "on" : string.Empty;
        command.Parameters.Add(parameter);
        return command;
    }
}
