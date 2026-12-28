namespace Healthy.Mobile.Core.Appointments;

/// <summary>Statuts d'un rendez-vous utilisés par les applications (valeurs du contrat).</summary>
public static class AppointmentStatuses
{
    /// <summary>Confirmé.</summary>
    public const string Confirmed = "confirmed";

    /// <summary>Annulé.</summary>
    public const string Cancelled = "cancelled";

    /// <summary>En attente de paiement en ligne (créneau retenu).</summary>
    public const string PendingPayment = "pending_payment";

    /// <summary>Retenue échue sans paiement.</summary>
    public const string Expired = "expired";
}

/// <summary>Modes de paiement du contrat (<c>paymentMode</c>).</summary>
public static class PaymentModes
{
    /// <summary>Paiement sur place.</summary>
    public const string OnSite = "on_site";

    /// <summary>Paiement en ligne.</summary>
    public const string Online = "online";
}

/// <summary>Nature du montant demandé en ligne (<c>OnlineAmountKind</c>) et sort de ce montant en cas d'annulation tardive.</summary>
public static class OnlineAmountKinds
{
    /// <summary>Acompte : retenu si le patient annule hors délai.</summary>
    public const string Deposit = "deposit";

    /// <summary>Tarif entier : remboursé même hors délai.</summary>
    public const string FullFee = "full_fee";
}

/// <summary>Rendez-vous (<c>Appointment</c>) tel que l'affiche l'application ; aucun champ n'est journalisé ni mémorisé hors de ce que garde la copie hors connexion.</summary>
public sealed record AppointmentModel
{
    /// <summary>Identifiant.</summary>
    public Guid Id { get; init; }

    /// <summary>Code lisible du rendez-vous.</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Établissement du rendez-vous (absent d'une copie mémorisée).</summary>
    public Guid? EstablishmentId { get; init; }

    /// <summary>Praticien (absent d'une copie mémorisée).</summary>
    public Guid? ProfessionalId { get; init; }

    /// <summary>Site (absent d'une copie mémorisée).</summary>
    public Guid? SiteId { get; init; }

    /// <summary>Acte (jamais mémorisé).</summary>
    public Guid? ActId { get; init; }

    /// <summary>Patient concerné (la personne à charge pour un proche).</summary>
    public Guid? PatientId { get; init; }

    /// <summary>Début.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>Fin.</summary>
    public DateTimeOffset End { get; init; }

    /// <summary>Statut du contrat.</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>Libellé de l'acte (jamais mémorisé).</summary>
    public string? ActLabel { get; init; }

    /// <summary>Nom affiché du praticien.</summary>
    public string ProfessionalName { get; init; } = string.Empty;

    /// <summary>Nom du site.</summary>
    public string SiteName { get; init; } = string.Empty;

    /// <summary>Fin du délai d'annulation gratuite (RG-036).</summary>
    public DateTimeOffset? CancellableFreeUntil { get; init; }

    /// <summary>Montant en francs CFA.</summary>
    public int? AmountXof { get; init; }

    /// <summary>Mode de paiement (<c>on_site</c> ou <c>online</c>).</summary>
    public string? PaymentMode { get; init; }

    /// <summary>Montant à payer en ligne, figé à la réservation.</summary>
    public int? OnlineAmountXof { get; init; }

    /// <summary>Nature de ce montant (<c>deposit</c> ou <c>full_fee</c>).</summary>
    public string? OnlineAmountKind { get; init; }

    /// <summary>Secondes restantes de la retenue, calculées par le serveur à la lecture (présentes en attente de paiement seulement).</summary>
    public int? HoldRemainingSeconds { get; init; }

    /// <summary>Motif libre d'annulation, rendu par la lecture du détail seulement ; jamais mémorisé ni journalisé.</summary>
    public string? CancellationReason { get; init; }
}

/// <summary>Page de rendez-vous.</summary>
public sealed record AppointmentListing(IReadOnlyList<AppointmentModel> Items, int TotalCount);

/// <summary>
/// Conditions de réservation d'un acte, affichées avant la confirmation (RG-036). Les champs du paiement en ligne sont absents quand
/// <paramref name="OnlineAllowed"/> est faux : l'écran est alors celui du paiement sur place seul.
/// </summary>
public sealed record BookingConditionsModel(
    string ActLabel,
    int DurationMinutes,
    int FeeXof,
    int FreeCancellationHours,
    bool OnSiteAllowed,
    bool OnlineAllowed = false,
    int? OnlineAmountXof = null,
    string? OnlineAmountKind = null,
    bool DepositRetainedWhenLate = false);

/// <summary>Désignation d'un créneau à réserver (<c>SlotSelection</c>) : l'identifiant est le contrôle recalculé par le serveur.</summary>
public sealed record SlotSelectionModel(Guid ProfessionalId, Guid SiteId, Guid ActId, DateTimeOffset Start, Guid SlotId);

/// <summary>Demande de réservation ; <paramref name="PatientId"/> absent : le patient connecté.</summary>
public sealed record BookingDraft(SlotSelectionModel Slot, Guid? PatientId, Guid? WaitlistOfferId, string PaymentMode = PaymentModes.OnSite);

/// <summary>Issue d'une réservation ou d'un déplacement : le rendez-vous, ou le problème et les créneaux suivants proposés (RG-032).</summary>
public sealed record BookingOutcome(Patients.ApiResult<AppointmentModel> Result, IReadOnlyList<SlotModel> Alternatives);

/// <summary>Inscription à la liste d'attente.</summary>
public sealed record WaitlistEntryModel(Guid Id, Guid ProfessionalId, Guid? PatientId, string ProfessionalName, DateTimeOffset? WantedTo);

/// <summary>Offre de la liste d'attente (créneau offert pendant 30 minutes, non exclusif).</summary>
public sealed record WaitlistOfferModel(
    Guid Id,
    Guid? PatientId,
    SlotSelectionModel Slot,
    DateTimeOffset End,
    string ProfessionalName,
    string SiteName,
    string ActLabel,
    DateTimeOffset ExpiresAt);
