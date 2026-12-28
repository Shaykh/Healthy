using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Booking;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Mappings;

/// <summary>Conversions du rendez-vous et de la liste d'attente vers leurs réponses.</summary>
public static class AppointmentMappingExtensions
{
    /// <summary>
    /// Convertit un rendez-vous en réponse (sans le motif d'annulation). En <c>pending_payment</c> seulement : échéance de la retenue et secondes restantes à <paramref name="now"/> (D17).
    /// </summary>
    public static AppointmentResponse ToResponse(this AppointmentAggregate a, DateTime now) => new(
        a.Id, a.Code, a.EstablishmentId, a.ProfessionalId, a.SiteId, a.PatientId, a.BookedByPatientId,
        DateTime.SpecifyKind(a.Start, DateTimeKind.Utc), DateTime.SpecifyKind(a.End, DateTimeKind.Utc), a.ActId, a.ActLabel, a.ProfessionalDisplayName, a.SiteName,
        a.CancelledBy, DateTime.SpecifyKind(a.CancellableFreeUntil, DateTimeKind.Utc), AppointmentStatusRules.ToWire(a.Status), a.PaymentMode, a.AmountXof,
        a.Status == AppointmentStatus.PendingPayment && a.HoldExpiresAt is { } hold ? DateTime.SpecifyKind(hold, DateTimeKind.Utc) : null,
        OnlineAmountXof: a.OnlineAmountXof,
        OnlineAmountKind: a.OnlineAmountKind,
        HoldRemainingSeconds: a.Status == AppointmentStatus.PendingPayment && a.HoldExpiresAt is { } until ? (int)Math.Max(0, (until - now).TotalSeconds) : null);

    /// <summary>Convertit une inscription en réponse.</summary>
    public static WaitlistEntryResponse ToResponse(this WaitlistEntry e) => new(e.Id, e.ProfessionalId, e.PatientId, e.WantedFrom, e.WantedTo, e.ProfessionalDisplayName);

    /// <summary>Convertit une offre en réponse.</summary>
    public static WaitlistOfferResponse ToResponse(this WaitlistOffer o) => new(
        o.Id, o.EntryId, o.PatientId, new SlotSelectionResponse(o.ProfessionalId, o.SiteId, o.ActId, o.Start, o.SlotId), o.End, o.ProfessionalDisplayName, o.SiteName, o.ActLabel, o.ExpiresAt);
}
