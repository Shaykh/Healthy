namespace Healthy.Appointment.Domain.Repositories;

/// <summary>
/// Porte transactionnelle des traitements du paiement (D4, D9) : une transaction de la stratégie de reprise et un verrou de ligne sur le rendez-vous sérialisent l'expiration, le résultat du paiement
/// et l'annulation (l'annulation échoue sur le jeton de concurrence). Le contexte d'établissement est positionné par l'appelant <b>avant</b> l'appel.
/// </summary>
public interface IPaymentHoldGate
{
    /// <summary>Exécute le travail dans une transaction, avec un état suivi neuf ; une reprise de la stratégie le rejoue entièrement.</summary>
    Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default);

    /// <summary>Verrouille la ligne du rendez-vous jusqu'à la fin de la transaction (attend le détenteur).</summary>
    Task LockAsync(Guid appointmentId, CancellationToken cancellationToken = default);

    /// <summary>Verrouille le rendez-vous s'il attend encore son paiement et que sa retenue est échue (<c>SKIP LOCKED</c>) ; faux s'il est déjà pris ou traité.</summary>
    Task<bool> TryLockExpiredHoldAsync(Guid appointmentId, DateTime now, CancellationToken cancellationToken = default);
}
