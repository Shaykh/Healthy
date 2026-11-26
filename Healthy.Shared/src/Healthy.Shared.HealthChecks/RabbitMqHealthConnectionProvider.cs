using RabbitMQ.Client;

namespace Healthy.Shared.HealthChecks;

/// <summary>
/// Fournit à la sonde RabbitMQ une connexion partagée, ouverte paresseusement et de façon asynchrone à la première sonde
/// (et rouverte si elle est fermée). Aucune connexion n'est créée au démarrage de l'application.
/// </summary>
internal sealed class RabbitMqHealthConnectionProvider : IAsyncDisposable
{
    private readonly ConnectionFactory _factory;
    private readonly TimeSpan _timeout;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;

    /// <param name="uri">URI <c>amqp://</c> du courtier.</param>
    /// <param name="timeout">Délai maximal d'ouverture de la connexion.</param>
    public RabbitMqHealthConnectionProvider(Uri uri, TimeSpan timeout)
    {
        _timeout = timeout;
        _factory = new ConnectionFactory
        {
            Uri = uri,
            RequestedConnectionTimeout = timeout
        };
    }

    /// <summary>Renvoie la connexion ouverte, en la créant (de façon asynchrone, bornée par le délai) si nécessaire.</summary>
    public async Task<IConnection> GetConnectionAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_connection is { IsOpen: true })
                return _connection;

            if (_connection is not null)
            {
                _connection.Dispose();
                _connection = null;
            }

            using var cts = new CancellationTokenSource(_timeout);
            _connection = await _factory.CreateConnectionAsync(cts.Token);
            return _connection;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_connection is not null)
            {
                _connection.Dispose();
                _connection = null;
            }
        }
        finally
        {
            _gate.Release();
        }
        _gate.Dispose();
    }
}
