using System.Collections.Concurrent;
using Healthy.Notification.Application.Sms;

namespace Healthy.Notification.Infrastructure.Sms;

/// <summary>Simulateur d'envoi en mémoire (<c>Sms:Provider</c> = <c>Simulator</c>), pour les tests ; refusé en Production.</summary>
public sealed class SimulatorSmsSender : ISmsSender
{
    private readonly ConcurrentQueue<SmsMessage> _sent = new();

    /// <summary>SMS « envoyés », dans l'ordre.</summary>
    public IReadOnlyList<SmsMessage> Sent => _sent.ToArray();

    /// <inheritdoc />
    public Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }
}
