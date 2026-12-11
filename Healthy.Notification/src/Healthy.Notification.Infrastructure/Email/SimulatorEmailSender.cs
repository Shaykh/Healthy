using System.Collections.Concurrent;
using Healthy.Notification.Application.Email;

namespace Healthy.Notification.Infrastructure.Email;

/// <summary>Simulateur d'envoi en mémoire (<c>Email:Provider</c> = <c>Simulator</c>), pour les tests et le développement sans SMTP ; refusé en Production.</summary>
public sealed class SimulatorEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    /// <summary>Messages « envoyés », dans l'ordre.</summary>
    public IReadOnlyList<EmailMessage> Sent => _sent.ToArray();

    /// <inheritdoc />
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }
}
