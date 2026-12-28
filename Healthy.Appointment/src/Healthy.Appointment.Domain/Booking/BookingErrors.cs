using Healthy.Appointment.Domain.Agenda;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Booking;

/// <summary>Erreurs de la réservation (codes stables <c>appointment.*</c> du contrat <c>openapi.yaml</c>, itération 16).</summary>
public static class BookingErrors
{
    /// <summary>Identifiant de contrôle différent de l'UUID v5 recalculé, créneau étranger aux plages, déplacement hors des règles (V3) : 400.</summary>
    public static Error InvalidSlot(string message) => Error.Validation("appointment.invalid_slot", message);

    /// <summary>Paramètre de lecture invalide : 400 <c>appointment.invalid_query</c>.</summary>
    public static Error InvalidQuery(string message) => Error.Validation("appointment.invalid_query", message);

    /// <summary>Fenêtre de la liste d'attente invalide : 400 <c>appointment.invalid_waitlist_window</c>.</summary>
    public static Error InvalidWaitlistWindow(string message) => Error.Validation("appointment.invalid_waitlist_window", message);

    /// <summary>Motif d'annulation invalide (500 caractères au plus) : 400 <c>appointment.invalid_cancellation</c>.</summary>
    public static Error InvalidCancellation(string message) => Error.Validation("appointment.invalid_cancellation", message);

    /// <summary>Patient inconnu ou dont l'appelant n'est pas responsable (existence non révélée) : 404 <c>appointment.patient_not_found</c>.</summary>
    public static Error PatientNotFound() => Error.NotFound("appointment.patient_not_found", "Patient", "requested");

    /// <summary>Rendez-vous inconnu ou hors portée : 404 <c>appointment.not_found</c>.</summary>
    public static Error AppointmentNotFound(Guid id) => Error.NotFound("appointment.not_found", "Appointment", id);

    /// <summary>Offre inconnue ou destinée à un autre patient : 404 <c>appointment.offer_not_found</c>.</summary>
    public static Error OfferNotFound(Guid id) => Error.NotFound("appointment.offer_not_found", "Waitlist offer", id);

    /// <summary>Inscription inconnue, retirée ou hors portée : 404 <c>appointment.waitlist_entry_not_found</c>.</summary>
    public static Error WaitlistEntryNotFound(Guid id) => Error.NotFound("appointment.waitlist_entry_not_found", "Waitlist entry", id);

    /// <summary>Créneau pris (RG-032) : 409 <c>appointment.slot_unavailable</c> avec l'extension <c>alternatives</c> (trois créneaux suivants du même acte).</summary>
    public static Error SlotUnavailable(IReadOnlyList<FreeSlot> alternatives) =>
        Error.Conflict("appointment.slot_unavailable", "The slot has just been taken.")
            .WithExtension("alternatives", alternatives.Take(3).Select(s => new
            {
                id = s.Id,
                professionalId = s.ProfessionalId,
                siteId = s.SiteId,
                actId = s.ActId,
                start = DateTime.SpecifyKind(s.Start, DateTimeKind.Utc),
                end = DateTime.SpecifyKind(s.End, DateTimeKind.Utc),
                state = "free"
            }).ToList());

    /// <summary>Consentement au traitement des données de l'appelant absent ou retiré (US-005 c1, RG-009) : 409.</summary>
    public static Error ConsentRequired() => Error.Conflict("appointment.consent_required", "The data processing consent is required to book.");

    /// <summary>Profil du patient concerné incomplet ou pas encore connu (US-003 c1, RG-005) : 409 avec l'extension <c>missingFields</c> (noms de champs seulement, vide si inconnu).</summary>
    public static Error ProfileIncomplete(IReadOnlyList<string> missingFields) =>
        Error.Conflict("appointment.profile_incomplete", "The patient profile must be completed before booking.").WithExtension("missingFields", missingFields.ToList());

    /// <summary>Plus de trois rendez-vous futurs actifs avec le même praticien (RG-035) : 409.</summary>
    public static Error TooManyUpcoming() => Error.Conflict("appointment.too_many_upcoming", "The patient already has three upcoming appointments with this practitioner.");

    /// <summary>Rendez-vous actif qui se chevauche, tous établissements confondus (RG-035) : 409.</summary>
    public static Error PatientOverlap() => Error.Conflict("appointment.patient_overlap", "The patient already has an appointment at this time.");

    /// <summary>Fiche non publiée, plage hors ligne, suspension, délai ou horizon dépassé, établissement sans paiement sur place : 409.</summary>
    public static Error NotBookable(string message) => Error.Conflict("appointment.not_bookable", message);

    /// <summary>Paiement en ligne indisponible avant l'itération 17 : 409.</summary>
    public static Error PaymentModeUnavailable() => Error.Conflict("appointment.payment_mode_unavailable", "Online payment is not available yet.");

    /// <summary>Transition refusée par le cycle de vie (RG-041) : 409.</summary>
    public static Error InvalidTransition(string message) => Error.Conflict("appointment.invalid_transition", message);

    /// <summary>Offre échue (30 minutes) : 409.</summary>
    public static Error OfferExpired() => Error.Conflict("appointment.offer_expired", "The waitlist offer has expired.");

    /// <summary>Créneau déjà obtenu par un autre patient (US-037 c2) : 409.</summary>
    public static Error OfferTaken() => Error.Conflict("appointment.offer_taken", "The slot has already been taken by another patient.");

    /// <summary>Inscription active du même patient pour le même praticien : 409.</summary>
    public static Error AlreadyOnWaitlist() => Error.Conflict("appointment.already_on_waitlist", "The patient is already on the waitlist of this practitioner.");

    /// <summary>Un rôle sans droit de réserver à cette itération (réservation du secrétariat : itération 18) : 403.</summary>
    public static Error BookingNotAllowed() => Error.Forbidden("appointment.booking_not_allowed", "Only a patient can book at this stage.");
}
