using System.Text.Json.Serialization;

namespace Healthy.Appointment.Application.DTOs;

/// <summary>Rendez-vous (schéma <c>Appointment</c> du contrat). Aucune donnée de santé : libellés d'acte, de site et de praticien seulement ; le motif d'annulation (texte libre) n'est rendu que par <c>getAppointment</c>.</summary>
public sealed record AppointmentResponse(
    Guid Id,
    string Code,
    Guid EstablishmentId,
    Guid ProfessionalId,
    Guid SiteId,
    Guid PatientId,
    Guid BookedByPatientId,
    DateTime Start,
    DateTime End,
    Guid ActId,
    string ActLabel,
    string ProfessionalDisplayName,
    string SiteName,
    string? CancelledBy,
    DateTime CancellableFreeUntil,
    string Status,
    string PaymentMode,
    int AmountXof,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? HoldExpiresAt,
    string? CancellationReason = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? OnlineAmountXof = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OnlineAmountKind = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? HoldRemainingSeconds = null);

/// <summary>Page de rendez-vous (schéma <c>PagedAppointments</c>).</summary>
public sealed record PagedAppointmentsResponse(IReadOnlyList<AppointmentResponse> Items, int Page, int PageSize, int TotalCount);

/// <summary>Conditions de réservation d'un acte (schéma <c>BookingConditions</c>).</summary>
public sealed record BookingConditionsResponse(
    Guid ProfessionalId,
    Guid SiteId,
    Guid ActId,
    string ActLabel,
    int DurationMinutes,
    int FeeXof,
    int DepositXof,
    IReadOnlyList<string> PaymentModes,
    int FreeCancellationHours,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? OnlineAmountXof = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OnlineAmountKind = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? LateCancellationRefund = null);

/// <summary>Créneau choisi (schéma <c>SlotSelection</c>).</summary>
public sealed record SlotSelectionResponse(Guid ProfessionalId, Guid SiteId, Guid ActId, DateTime Start, Guid SlotId);

/// <summary>Inscription à la liste d'attente (schéma <c>WaitlistEntry</c>).</summary>
public sealed record WaitlistEntryResponse(Guid Id, Guid ProfessionalId, Guid PatientId, DateTime? WantedFrom, DateTime? WantedTo, string ProfessionalDisplayName);

/// <summary>Offre de créneau libéré (schéma <c>WaitlistOffer</c>).</summary>
public sealed record WaitlistOfferResponse(
    Guid Id, Guid EntryId, Guid PatientId, SlotSelectionResponse Slot, DateTime End, string ProfessionalDisplayName, string SiteName, string ActLabel, DateTime ExpiresAt);
