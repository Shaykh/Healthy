namespace Healthy.Notification.Application.Appointments;

/// <summary>Envoi des SMS planifiés : immédiat à la consommation d'un événement, puis par la tâche périodique (rappels, reprises).</summary>
public interface INotificationDelivery
{
    /// <summary>Envoie l'envoi <paramref name="scheduledNotificationId"/> s'il est échu et libre ; un échec est enregistré et repris plus tard, jamais propagé.</summary>
    Task DispatchAsync(Guid scheduledNotificationId, CancellationToken cancellationToken = default);

    /// <summary>Envoie les envois échus ; rend le nombre traité.</summary>
    Task<int> RunDueAsync(CancellationToken cancellationToken = default);
}
