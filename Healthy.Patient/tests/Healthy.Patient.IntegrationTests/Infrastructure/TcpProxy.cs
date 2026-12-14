using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace Healthy.Patient.IntegrationTests.Infrastructure;

/// <summary>
/// Relais TCP de test devant le Keycloak du conteneur : <see cref="Stop"/> coupe l'écoute <b>et les connexions ouvertes</b> (Keycloak « indisponible » : connexion refusée), <see cref="Start"/> la rétablit
/// sur le même port. Les lignes de requête HTTP vues passer sont consignées (<see cref="RequestLines"/>) pour compter les appels d'administration réellement reçus par Keycloak.
/// </summary>
public sealed partial class TcpProxy : IAsyncDisposable
{
    private readonly string _targetHost;
    private readonly int _targetPort;
    private readonly object _gate = new();
    private readonly List<TcpClient> _connections = [];
    private readonly List<string> _requestLines = [];
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;

    private TcpProxy(string targetHost, int targetPort, int port)
    {
        _targetHost = targetHost;
        _targetPort = targetPort;
        Port = port;
    }

    /// <summary>Port d'écoute local (stable entre <see cref="Stop"/> et <see cref="Start"/>).</summary>
    public int Port { get; }

    /// <summary>Adresse du relais, sans barre finale.</summary>
    public string BaseUrl => $"http://127.0.0.1:{Port}";

    /// <summary>Lignes de requête HTTP (<c>GET /chemin HTTP/1.1</c>) reçues depuis le démarrage.</summary>
    public IReadOnlyList<string> RequestLines
    {
        get
        {
            lock (_gate)
                return [.. _requestLines];
        }
    }

    /// <summary>Crée et démarre un relais vers <paramref name="targetBaseUrl"/>.</summary>
    public static TcpProxy StartNew(string targetBaseUrl)
    {
        var target = new Uri(targetBaseUrl);
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        var proxy = new TcpProxy(target.Host, target.Port, port);
        proxy.Start();
        return proxy;
    }

    /// <summary>Rétablit l'écoute.</summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_listener is not null)
                return;

            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Loopback, Port);
            _listener.Start();
            _ = Task.Run(() => AcceptLoopAsync(_listener, _cts.Token));
        }
    }

    /// <summary>Coupe l'écoute et toutes les connexions ouvertes.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _cts?.Cancel();
            _listener?.Stop();
            _listener = null;
            foreach (var connection in _connections)
                connection.Dispose();
            _connections.Clear();
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Stop();
        return ValueTask.CompletedTask;
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(token);
            }
            catch (Exception)
            {
                return;
            }

            _ = Task.Run(() => RelayAsync(client, token), token);
        }
    }

    private async Task RelayAsync(TcpClient client, CancellationToken token)
    {
        var upstream = new TcpClient();
        try
        {
            await upstream.ConnectAsync(_targetHost, _targetPort, token);
            lock (_gate)
            {
                _connections.Add(client);
                _connections.Add(upstream);
            }

            var toServer = PumpAsync(client.GetStream(), upstream.GetStream(), record: true, token);
            var toClient = PumpAsync(upstream.GetStream(), client.GetStream(), record: false, token);
            await Task.WhenAny(toServer, toClient);
        }
        catch (Exception)
        {
            // Connexion coupée par Stop() ou par l'un des pairs : fin normale d'un relais.
        }
        finally
        {
            client.Dispose();
            upstream.Dispose();
        }
    }

    private async Task PumpAsync(Stream from, Stream to, bool record, CancellationToken token)
    {
        var buffer = new byte[16 * 1024];
        while (true)
        {
            var read = await from.ReadAsync(buffer, token);
            if (read == 0)
                return;

            if (record)
            {
                var text = Encoding.ASCII.GetString(buffer, 0, read);
                lock (_gate)
                    foreach (Match match in RequestLinePattern().Matches(text))
                        _requestLines.Add(match.Value);
            }

            await to.WriteAsync(buffer.AsMemory(0, read), token);
        }
    }

    [GeneratedRegex(@"(?m)^(GET|PUT|POST|DELETE) \S+ HTTP/1\.[01]")]
    private static partial Regex RequestLinePattern();
}
