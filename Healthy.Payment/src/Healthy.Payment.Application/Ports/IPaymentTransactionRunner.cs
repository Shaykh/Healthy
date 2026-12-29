namespace Healthy.Payment.Application.Ports;

/// <summary>
/// Exécute une action dans une transaction de base sérialisée par rendez-vous (verrou consultatif) : les changements suivis et l'outbox sont enregistrés puis validés.
/// L'action peut être rejouée (erreur transitoire) : elle relit ses données et n'appelle jamais l'agrégateur.
/// </summary>
public interface IPaymentTransactionRunner
{
    Task<T> RunAsync<T>(Guid appointmentId, Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default);
}
