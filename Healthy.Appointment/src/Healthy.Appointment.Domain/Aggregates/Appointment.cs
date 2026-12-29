using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Aggregates;

/// <summary>
/// Rendez-vous de la plateforme (itération 16, table <c>Appointments</c>, spécifications § 3). Posé sur une période occupée <c>booked</c> de même identifiant (D3) :
/// le créneau n'est jamais stocké libre. Double portée RLS (D6) : établissement (<see cref="IEstablishmentScoped"/>) ou patient (<see cref="IPatientScoped"/>, la personne
/// à charge incluse). Les libellés (acte, praticien, site) sont figés à la réservation : un patient lit ses rendez-vous de tous les établissements sans lire leurs projections.
/// </summary>
public sealed class Appointment : AggregateRoot, IEstablishmentScoped, IPatientScoped
{
    /// <summary>Longueur maximale du motif d'annulation (texte libre, V11).</summary>
    public const int MaxReasonLength = 500;

    private Appointment()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Code court affiché au patient et à l'agenda.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>Praticien.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Site.</summary>
    public Guid SiteId { get; private set; }

    /// <summary>Acte.</summary>
    public Guid ActId { get; private set; }

    /// <inheritdoc />
    public Guid PatientId { get; private set; }

    /// <summary>Patient qui a réservé (le responsable pour une personne à charge, RG-043).</summary>
    public Guid BookedByPatientId { get; private set; }

    /// <summary>Début (UTC).</summary>
    public DateTime Start { get; private set; }

    /// <summary>Fin (UTC, exclue).</summary>
    public DateTime End { get; private set; }

    /// <summary>Statut.</summary>
    public AppointmentStatus Status { get; private set; }

    /// <summary>Mode de paiement (<see cref="AppointmentPaymentMode"/>).</summary>
    public string PaymentMode { get; private set; } = string.Empty;

    /// <summary>Type (<see cref="AppointmentKind"/>).</summary>
    public string Kind { get; private set; } = AppointmentKind.First;

    /// <summary>Tarif de l'acte en francs CFA.</summary>
    public int AmountXof { get; private set; }

    /// <summary>Libellé de l'acte, figé à la réservation.</summary>
    public string ActLabel { get; private set; } = string.Empty;

    /// <summary>Nom affiché du praticien, figé à la réservation.</summary>
    public string ProfessionalDisplayName { get; private set; } = string.Empty;

    /// <summary>Nom du site, figé à la réservation (ou au déplacement).</summary>
    public string SiteName { get; private set; } = string.Empty;

    /// <summary>Fin du délai d'annulation gratuite (RG-036) ; au-delà, l'annulation reste possible.</summary>
    public DateTime CancellableFreeUntil { get; private set; }

    /// <summary>Auteur de l'annulation (<see cref="AppointmentCancelledBy"/>), pour un rendez-vous annulé.</summary>
    public string? CancelledBy { get; private set; }

    /// <summary>Motif libre facultatif d'annulation (500 caractères, V11) : lu par le patient et l'établissement seulement, jamais publié, journalisé ni envoyé par SMS.</summary>
    public string? CancellationReason { get; private set; }

    /// <summary>Montant à payer en ligne, figé à la réservation (D5) ; absent pour un paiement sur place.</summary>
    public int? OnlineAmountXof { get; private set; }

    /// <summary>Nature du montant en ligne (<see cref="Booking.OnlineAmountKind"/>).</summary>
    public string? OnlineAmountKind { get; private set; }

    /// <summary>Échéance (UTC) de la retenue du créneau (D4), utile en <c>pending_payment</c>.</summary>
    public DateTime? HoldExpiresAt { get; private set; }

    /// <summary>Paiement appliqué au rendez-vous ; son rejeu est sans effet, même après annulation.</summary>
    public Guid? PaymentId { get; private set; }

    /// <summary>Paiements réussis annoncés non appliqués (D9) : leur rejeu ne confirme jamais le rendez-vous.</summary>
    public List<Guid> UnappliedPaymentIds { get; private set; } = [];

    /// <summary>Le paiement a déjà été appliqué ou déclaré non appliqué.</summary>
    public bool HasProcessedPayment(Guid paymentId) => PaymentId == paymentId || UnappliedPaymentIds.Contains(paymentId);

    /// <summary>Le rendez-vous occupe encore le créneau.</summary>
    public bool IsActive => AppointmentStatusRules.IsActive(Status);

    /// <summary>
    /// Réserve un rendez-vous (RG-034) : <c>confirmed</c> pour un paiement sur place, qui lève <see cref="AppointmentBookedEvent"/> ; <c>pending_payment</c> pour un paiement en ligne, avec le montant figé
    /// (<paramref name="online"/>) et l'échéance de la retenue (<paramref name="holdExpiresAt"/>), qui lève <see cref="AppointmentPaymentRequestedEvent"/> (D3).
    /// </summary>
    public static Result<Appointment> Book(
        Guid id,
        Guid establishmentId,
        Guid professionalId,
        Guid siteId,
        Guid actId,
        Guid patientId,
        Guid bookedByPatientId,
        DateTime start,
        DateTime end,
        string paymentMode,
        string kind,
        int amountXof,
        string actLabel,
        string professionalDisplayName,
        string siteName,
        int freeCancellationHours,
        string code,
        DateTime now,
        OnlineCharge? online = null,
        DateTime? holdExpiresAt = null)
    {
        var isOnline = paymentMode == AppointmentPaymentMode.Online;
        if (isOnline && (online is null || holdExpiresAt is null))
            throw new ArgumentException("An online booking needs an amount and a hold expiry.", nameof(online));
        if (end <= start)
            return Result.Failure<Appointment>(BookingErrors.InvalidSlot("The end of the appointment must be after its start."));

        var utcStart = DateTime.SpecifyKind(start, DateTimeKind.Utc);
        var appointment = new Appointment
        {
            Id = id,
            EstablishmentId = establishmentId,
            Code = code,
            ProfessionalId = professionalId,
            SiteId = siteId,
            ActId = actId,
            PatientId = patientId,
            BookedByPatientId = bookedByPatientId,
            Start = utcStart,
            End = DateTime.SpecifyKind(end, DateTimeKind.Utc),
            Status = isOnline ? AppointmentStatus.PendingPayment : AppointmentStatus.Confirmed,
            PaymentMode = paymentMode,
            Kind = kind,
            AmountXof = amountXof,
            ActLabel = actLabel,
            ProfessionalDisplayName = professionalDisplayName,
            SiteName = siteName,
            CancellableFreeUntil = utcStart.AddHours(-freeCancellationHours),
            OnlineAmountXof = isOnline ? online!.AmountXof : null,
            OnlineAmountKind = isOnline ? online!.Kind : null,
            HoldExpiresAt = isOnline ? DateTime.SpecifyKind(holdExpiresAt!.Value, DateTimeKind.Utc) : null
        };
        if (isOnline)
            appointment.RaiseDomainEvent(new AppointmentPaymentRequestedEvent(id, code, establishmentId, patientId, bookedByPatientId, online!.AmountXof, appointment.HoldExpiresAt!.Value, now));
        else
            appointment.RaiseBooked(now);
        return Result.Success(appointment);
    }

    /// <summary>
    /// Confirme le rendez-vous après un paiement vérifié (RG-061) : depuis <c>pending_payment</c>, ou depuis <c>expired</c> quand le créneau est repris (RG-063, l'appelant a vérifié qu'il est libre).
    /// Lève <see cref="AppointmentBookedEvent"/> : la confirmation part maintenant (D3).
    /// </summary>
    public Result ConfirmPayment(Guid paymentId, DateTime now)
    {
        if (!AppointmentStatusRules.CanTransition(Status, AppointmentStatus.Confirmed))
            return Result.Failure(BookingErrors.InvalidTransition($"An appointment in status '{Status.ToWire()}' cannot be confirmed by a payment."));

        Status = AppointmentStatus.Confirmed;
        PaymentId = paymentId;
        UpdatedAt = now;
        RaiseBooked(now);
        return Result.Success();
    }

    /// <summary>Fait expirer un rendez-vous en attente dont la retenue est échue (D4). Lève <see cref="AppointmentExpiredEvent"/>.</summary>
    public Result Expire(DateTime now)
    {
        if (Status != AppointmentStatus.PendingPayment || HoldExpiresAt > now)
            return Result.Failure(BookingErrors.InvalidTransition("The payment hold of the appointment is not over."));

        Status = AppointmentStatus.Expired;
        UpdatedAt = now;
        RaiseDomainEvent(new AppointmentExpiredEvent(Id, Code, EstablishmentId, PatientId, BookedByPatientId, now));
        return Result.Success();
    }

    /// <summary>Déclare qu'un paiement réussi ne peut pas être appliqué (D9). Lève <see cref="AppointmentPaymentUnappliedEvent"/>.</summary>
    public void MarkPaymentUnapplied(Guid paymentId, string reasonCode, DateTime now)
    {
        UnappliedPaymentIds = [.. UnappliedPaymentIds, paymentId];
        UpdatedAt = now;
        RaiseDomainEvent(new AppointmentPaymentUnappliedEvent(Id, EstablishmentId, paymentId, reasonCode, now));
    }

    private void RaiseBooked(DateTime now) => RaiseDomainEvent(new AppointmentBookedEvent(
        Id, Code, EstablishmentId, PatientId, BookedByPatientId, ProfessionalId, SiteId, ActId, Start, PaymentMode, AmountXof, now));

    /// <summary>
    /// Annule le rendez-vous (RG-041 : seul un rendez-vous <c>pending_payment</c> ou <c>confirmed</c>, pas encore commencé). Le motif est tronqué à rien s'il est vide ;
    /// au-delà de <see cref="MaxReasonLength"/> caractères, l'annulation est refusée. Lève <see cref="AppointmentCancelledEvent"/> sans le motif.
    /// </summary>
    public Result Cancel(string cancelledBy, string? reason, DateTime now)
    {
        var trimmed = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmed is { Length: > MaxReasonLength })
            return Result.Failure(BookingErrors.InvalidCancellation($"The reason cannot exceed {MaxReasonLength} characters."));
        if (!AppointmentStatusRules.CanTransition(Status, AppointmentStatus.Cancelled))
            return Result.Failure(BookingErrors.InvalidTransition($"An appointment in status '{Status.ToWire()}' cannot be cancelled."));
        if (Start <= now)
            return Result.Failure(BookingErrors.InvalidTransition("A past appointment cannot be cancelled."));

        // D10, RG-064 : l'acompte n'est retenu que si le patient annule hors délai un rendez-vous confirmé, payé en ligne par acompte. Un rendez-vous jamais confirmé est remboursable.
        var retained = cancelledBy == AppointmentCancelledBy.Patient && now > CancellableFreeUntil && Status != AppointmentStatus.PendingPayment
            && PaymentMode == AppointmentPaymentMode.Online && OnlineAmountKind == Booking.OnlineAmountKind.Deposit;
        var wasConfirmed = Status != AppointmentStatus.PendingPayment;
        Status = AppointmentStatus.Cancelled;
        CancelledBy = cancelledBy;
        CancellationReason = trimmed;
        UpdatedAt = now;
        RaiseDomainEvent(new AppointmentCancelledEvent(Id, Code, EstablishmentId, PatientId, BookedByPatientId, ProfessionalId, SiteId, ActId, Start, End, cancelledBy, now, !retained, wasConfirmed));
        return Result.Success();
    }

    /// <summary>Efface le motif d'annulation (suppression du compte du patient, RG-007).</summary>
    public void EraseCancellationReason() => CancellationReason = null;

    /// <summary>
    /// Déplace le rendez-vous vers un autre créneau du même praticien et du même acte (V3) : identifiant et code inchangés (RG-037). Seul un rendez-vous <c>confirmed</c> et à venir se déplace.
    /// Lève <see cref="AppointmentRescheduledEvent"/>.
    /// </summary>
    public Result Reschedule(Guid siteId, string siteName, DateTime start, DateTime end, int freeCancellationHours, DateTime now)
    {
        if (Status != AppointmentStatus.Confirmed)
            return Result.Failure(BookingErrors.InvalidTransition($"An appointment in status '{Status.ToWire()}' cannot be rescheduled."));
        if (Start <= now)
            return Result.Failure(BookingErrors.InvalidTransition("A past appointment cannot be rescheduled."));
        if (end <= start)
            return Result.Failure(BookingErrors.InvalidSlot("The end of the appointment must be after its start."));

        if (siteId == SiteId && DateTime.SpecifyKind(start, DateTimeKind.Utc) == Start)
            return Result.Failure(BookingErrors.InvalidSlot("The new slot is the current slot of the appointment."));

        var oldStart = Start;
        var oldEnd = End;
        var oldSite = SiteId;
        Start = DateTime.SpecifyKind(start, DateTimeKind.Utc);
        End = DateTime.SpecifyKind(end, DateTimeKind.Utc);
        SiteId = siteId;
        SiteName = siteName;
        // D10, RG-037 : déplacer après la fin du délai gratuit ne rouvre pas ce délai.
        if (now <= CancellableFreeUntil)
            CancellableFreeUntil = Start.AddHours(-freeCancellationHours);
        UpdatedAt = now;
        RaiseDomainEvent(new AppointmentRescheduledEvent(Id, Code, EstablishmentId, PatientId, BookedByPatientId, ProfessionalId, siteId, ActId, oldStart, oldEnd, oldSite, Start, now));
        return Result.Success();
    }
}
