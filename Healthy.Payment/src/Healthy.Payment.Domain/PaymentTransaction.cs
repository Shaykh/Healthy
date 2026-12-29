using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Domain;

/// <summary>
/// Transaction de paiement en ligne d'un rendez-vous (D1, D8). Au plus une transaction ouverte et une réussie par rendez-vous (index uniques partiels).
/// Chaque changement de statut inscrit une entrée au journal ; une transition refusée lève <see cref="InvalidOperationException"/> (les gestionnaires contrôlent le statut avant).
/// </summary>
public sealed class PaymentTransaction : IEstablishmentScoped, IPatientScoped
{
    private readonly List<PaymentEvent> _events = [];

    private PaymentTransaction()
    {
    }

    public Guid Id { get; private set; }

    public Guid AppointmentId { get; private set; }

    public string AppointmentCode { get; private set; } = string.Empty;

    public Guid EstablishmentId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid BookedByPatientId { get; private set; }

    public int AmountXof { get; private set; }

    public PaymentChannel Channel { get; private set; }

    public PaymentStatus Status { get; private set; }

    public PaymentFailureReason? FailureReason { get; private set; }

    /// <summary>Numéro payeur masqué (D13) ; jamais le numéro complet.</summary>
    public string? PayerPhoneMasked { get; private set; }

    public string Provider { get; private set; } = string.Empty;

    public string? ProviderReference { get; private set; }

    public string? RedirectUrl { get; private set; }

    public int ProviderFeeXof { get; private set; }

    public int PlatformCommissionXof { get; private set; }

    /// <summary>Cumul des remboursements aboutis.</summary>
    public int RefundedAmountXof { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? CompletedAt { get; private set; }

    /// <summary>Prochaine vérification du rattrapage (D7) ; nulle quand il n'y en a plus.</summary>
    public DateTime? NextCheckAt { get; private set; }

    /// <summary>Succès que le rendez-vous n'a pas pu appliquer (paiement tardif, rendez-vous annulé) : signalé tant que son remboursement n'a pas abouti.</summary>
    public DateTime? UnappliedAt { get; private set; }

    /// <summary>Instant où le rendez-vous a été confirmé par ce paiement (<c>appointment.booked</c>) ; un succès resté sans lui est signalé en supervision.</summary>
    public DateTime? AppliedAt { get; private set; }

    public IReadOnlyCollection<PaymentEvent> Events => _events;

    public bool IsOpen => Status is PaymentStatus.Initiated or PaymentStatus.Pending;

    /// <summary>L'argent a été encaissé : paiement réussi (remboursé ou non), ou transaction échouée dont le succès est arrivé ensuite (A1).</summary>
    public bool WasCollected => Status is PaymentStatus.Succeeded or PaymentStatus.Refunded || Status == PaymentStatus.Failed && UnappliedAt is not null;

    public static PaymentTransaction Initiate(
        Guid appointmentId, string appointmentCode, Guid establishmentId, Guid patientId, Guid bookedByPatientId, int amountXof,
        PaymentChannel channel, string? payerPhoneMasked, string provider, DateTime now)
    {
        var payment = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            AppointmentId = appointmentId,
            AppointmentCode = appointmentCode,
            EstablishmentId = establishmentId,
            PatientId = patientId,
            BookedByPatientId = bookedByPatientId,
            AmountXof = amountXof,
            Channel = channel,
            Status = PaymentStatus.Initiated,
            PayerPhoneMasked = payerPhoneMasked,
            Provider = provider,
            CreatedAt = now,
            NextCheckAt = RetrySchedule.NextCheck(now, now)
        };
        payment.Record(PaymentEventKind.Transition, null, PaymentStatus.Initiated, TransitionSource.Request, now, null);
        return payment;
    }

    /// <summary>L'agrégateur a accepté la demande : <c>initiated</c> vers <c>pending</c>.</summary>
    public void Accept(string providerReference, string? redirectUrl, TransitionSource source, DateTime now, string? notificationHash = null)
    {
        Require(PaymentStatus.Initiated);
        ProviderReference = providerReference;
        RedirectUrl = redirectUrl;
        Move(PaymentStatus.Pending, source, now, notificationHash);
    }

    /// <summary>Complète la référence d'agrégateur quand une vérification a devancé la réponse de l'initiation.</summary>
    public void AttachProviderReference(string providerReference) => ProviderReference ??= providerReference;

    /// <summary>Paiement vérifié : <c>pending</c> vers <c>succeeded</c> ; une transaction encore <c>initiated</c> passe d'abord par <c>pending</c>.</summary>
    public void Succeed(string providerReference, TransitionSource source, DateTime now, string? notificationHash = null)
    {
        if (Status == PaymentStatus.Initiated)
            Accept(providerReference, null, source, now, notificationHash);
        Require(PaymentStatus.Pending);
        AttachProviderReference(providerReference);
        CompletedAt = now;
        NextCheckAt = null;
        RedirectUrl = null;
        Move(PaymentStatus.Succeeded, source, now, notificationHash);
    }

    /// <summary>Échec d'une transaction ouverte.</summary>
    public void Fail(PaymentFailureReason reason, TransitionSource source, DateTime now, string? notificationHash = null)
    {
        if (!IsOpen)
            throw Refused(PaymentStatus.Failed);
        FailureReason = reason;
        CompletedAt = now;
        NextCheckAt = null;
        RedirectUrl = null;
        Move(PaymentStatus.Failed, source, now, notificationHash);
    }

    /// <summary>Succès reçu pour une transaction déjà échouée (A1) : le statut reste <c>failed</c>, l'entrée <c>late_success</c> est journalisée.</summary>
    public void RecordLateSuccess(string providerReference, TransitionSource source, DateTime now, string? notificationHash = null)
    {
        Require(PaymentStatus.Failed);
        if (UnappliedAt is not null)
            throw new InvalidOperationException("The late success of this payment is already recorded.");
        AttachProviderReference(providerReference);
        UnappliedAt = now;
        Record(PaymentEventKind.LateSuccess, PaymentStatus.Failed, PaymentStatus.Failed, source, now, notificationHash);
    }

    /// <summary>Marque un succès que le rendez-vous n'a pas pu appliquer.</summary>
    public void MarkUnapplied(DateTime now)
    {
        if (Status is not (PaymentStatus.Succeeded or PaymentStatus.Refunded or PaymentStatus.Failed))
            throw new InvalidOperationException($"A payment in status {Status} cannot be marked as unapplied.");
        UnappliedAt ??= now;
    }

    /// <summary>Le rendez-vous a été confirmé par ce paiement ; un rejeu garde le premier instant.</summary>
    public void MarkApplied(DateTime now)
    {
        if (!WasCollected)
            throw new InvalidOperationException($"A payment in status {Status} cannot be applied to its appointment.");
        AppliedAt ??= now;
    }

    /// <summary>
    /// Remboursement abouti : cumulé ; <c>refunded</c> seulement quand le total est atteint (A2). Une transaction échouée au succès tardif reste <c>failed</c>.
    /// </summary>
    public void ApplyRefund(int amountXof, TransitionSource source, DateTime now)
    {
        var allowed = Status == PaymentStatus.Succeeded || Status == PaymentStatus.Failed && UnappliedAt is not null;
        if (!allowed)
            throw new InvalidOperationException($"A payment in status {Status} cannot be refunded.");
        if (amountXof <= 0 || RefundedAmountXof + amountXof > AmountXof)
            throw new InvalidOperationException("The refunded amount cannot exceed the paid amount.");

        RefundedAmountXof += amountXof;
        if (Status == PaymentStatus.Failed)
        {
            // Succès tardif remboursé (RG-069) : journalisé, le statut reste failed.
            Record(PaymentEventKind.Transition, PaymentStatus.Failed, PaymentStatus.Failed, source, now, null);
            return;
        }

        if (RefundedAmountXof == AmountXof)
            Move(PaymentStatus.Refunded, source, now, null);
        else
            Record(PaymentEventKind.Transition, PaymentStatus.Succeeded, PaymentStatus.Succeeded, source, now, null);
    }

    public void ScheduleNextCheck(DateTime now)
    {
        if (IsOpen)
            NextCheckAt = RetrySchedule.NextCheck(CreatedAt, now);
    }

    /// <summary>Suppression du compte (D13) : la transaction est conservée sans donnée directe.</summary>
    public void Anonymise()
    {
        PayerPhoneMasked = null;
        RedirectUrl = null;
    }

    private void Require(PaymentStatus expected)
    {
        if (Status != expected)
            throw Refused(expected);
    }

    private InvalidOperationException Refused(PaymentStatus target) => new($"The transition from {Status} is not allowed (expected {target}).");

    private void Move(PaymentStatus to, TransitionSource source, DateTime now, string? notificationHash)
    {
        var from = Status;
        Status = to;
        Record(PaymentEventKind.Transition, from, to, source, now, notificationHash);
    }

    private void Record(PaymentEventKind kind, PaymentStatus? from, PaymentStatus to, TransitionSource source, DateTime now, string? notificationHash) =>
        _events.Add(PaymentEvent.Create(this, kind, from, to, source, now, notificationHash));
}
