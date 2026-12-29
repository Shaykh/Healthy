namespace Healthy.Payment.Domain.Repositories;

/// <summary>Filtre des listes de paiements ; les bornes <see cref="From"/> (incluse) et <see cref="To"/> (exclue) portent sur la création.</summary>
public sealed record PaymentFilter(
    IReadOnlyCollection<Guid>? PatientIds = null, Guid? EstablishmentId = null, Guid? AppointmentId = null, string? AppointmentCode = null,
    PaymentStatus? Status = null, DateTime? From = null, DateTime? To = null);

/// <summary>Transaction à traiter par une tâche, avec de quoi ouvrir son contexte d'établissement.</summary>
public sealed record PaymentKey(Guid PaymentId, Guid EstablishmentId, Guid AppointmentId);

/// <summary>Remboursement à suivre.</summary>
public sealed record RefundKey(Guid RefundId, Guid PaymentId, Guid EstablishmentId, Guid AppointmentId);

/// <summary>
/// Accès aux transactions. Les lectures ignorent le filtre global d'établissement (les personnes à charge et les tâches ne s'expriment pas par lui) et portent donc des
/// critères explicites ; la RLS les borne dans tous les cas.
/// </summary>
public interface IPaymentRepository
{
    Task<PaymentTransaction?> GetAsync(Guid paymentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentTransaction>> ListByAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken = default);

    /// <summary>Retrouve une transaction par la référence de l'agrégateur ou par la référence marchande (lecture sous portée système).</summary>
    Task<PaymentKey?> FindKeyAsync(string providerReference, Guid? merchantReference, CancellationToken cancellationToken = default);

    /// <summary>Transactions ouvertes dont la vérification est due (lecture sous portée système).</summary>
    Task<IReadOnlyList<PaymentKey>> ListDueChecksAsync(DateTime now, int take, CancellationToken cancellationToken = default);

    /// <summary>Transactions qui portent une donnée directe d'un patient supprimé (lecture sous portée système).</summary>
    Task<IReadOnlyList<PaymentKey>> ListByPayerAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Paiements encaissés non appliqués et pas entièrement remboursés : annoncés non appliqués, ou réussis avant <paramref name="succeededBefore"/> sans confirmation du rendez-vous.</summary>
    Task<int> CountSuccessNotAppliedAsync(DateTime succeededBefore, CancellationToken cancellationToken = default);

    Task<int> CountOpenOlderThanAsync(DateTime limit, CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<PaymentTransaction> Items, int Total)> ListAsync(PaymentFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);

    void Add(PaymentTransaction payment);
}

public interface IRefundRepository
{
    Task<Refund?> GetAsync(Guid refundId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Refund>> ListByPaymentsAsync(IReadOnlyCollection<Guid> paymentIds, CancellationToken cancellationToken = default);

    /// <summary>Remboursements ouverts dont le suivi est dû (lecture sous portée système).</summary>
    Task<IReadOnlyList<RefundKey>> ListDueAsync(DateTime now, int take, CancellationToken cancellationToken = default);

    void Add(Refund refund);
}

public interface IPayableAppointmentRepository
{
    Task<PayableAppointment?> GetAsync(Guid appointmentId, CancellationToken cancellationToken = default);

    /// <summary>Lignes d'un patient (lecture sous portée système), avec leur établissement.</summary>
    Task<IReadOnlyList<(Guid AppointmentId, Guid EstablishmentId)>> ListByPatientAsync(Guid patientId, CancellationToken cancellationToken = default);

    void Add(PayableAppointment appointment);

    void Remove(PayableAppointment appointment);
}

/// <summary>Projection <c>guardianships</c> (hors RLS) : personnes à charge d'un patient et effacement à la suppression d'un compte.</summary>
public interface IGuardianshipDirectory
{
    Task<IReadOnlyList<Guid>> ListDependentIdsAsync(Guid guardianPatientId, CancellationToken cancellationToken = default);

    Task RemoveForPatientAsync(Guid patientId, DateTime at, CancellationToken cancellationToken = default);
}
