namespace Healthy.Payment.Domain;

/// <summary>
/// Entrée du journal des transitions (RG-069), en <b>ajout seul</b> : le rôle applicatif n'a ni <c>UPDATE</c> ni <c>DELETE</c> sur la table. Ne porte ni numéro, ni référence, ni nom.
/// </summary>
public sealed class PaymentEvent : Healthy.Shared.Domain.Common.IEstablishmentScoped, Healthy.Shared.Domain.Common.IPatientScoped
{
    private PaymentEvent()
    {
    }

    public Guid Id { get; private set; }

    public Guid PaymentId { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public Guid PatientId { get; private set; }

    public PaymentEventKind Kind { get; private set; }

    /// <summary>Statut précédent ; absent pour la création.</summary>
    public PaymentStatus? FromStatus { get; private set; }

    public PaymentStatus ToStatus { get; private set; }

    public TransitionSource Source { get; private set; }

    public DateTime OccurredAt { get; private set; }

    /// <summary>Empreinte SHA-256 de la notification à l'origine de la transition (D13) : le corps n'est pas conservé.</summary>
    public string? NotificationHash { get; private set; }

    internal static PaymentEvent Create(
        PaymentTransaction payment, PaymentEventKind kind, PaymentStatus? from, PaymentStatus to, TransitionSource source, DateTime at, string? notificationHash) => new()
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            EstablishmentId = payment.EstablishmentId,
            PatientId = payment.PatientId,
            Kind = kind,
            FromStatus = from,
            ToStatus = to,
            Source = source,
            OccurredAt = at,
            NotificationHash = notificationHash
        };
}
