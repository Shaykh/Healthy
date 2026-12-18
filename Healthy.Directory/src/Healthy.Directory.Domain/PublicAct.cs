namespace Healthy.Directory.Domain;

/// <summary>
/// Acte publié d'un praticien dans un établissement, projection de <c>staff.act-changed</c> (itération 14, D4). Données publiques (libellé, durée, tarif, acompte,
/// prise en charge CMU) ; table hors RLS, exception figée par un test d'architecture. Un acte supprimé est conservé comme pierre tombale (<see cref="Deleted"/>) :
/// un événement plus ancien reçu en retard ne le recrée pas.
/// </summary>
public sealed class PublicAct
{
    private PublicAct()
    {
    }

    /// <summary>Identifiant de l'acte (clé).</summary>
    public Guid ActId { get; private set; }

    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Établissement de l'acte (champ de l'enveloppe de l'événement) ; pas de marqueur de portée : la table est publique.</summary>
    public Guid EstablishmentId { get; private set; }

    /// <summary>Libellé.</summary>
    public string Label { get; private set; } = string.Empty;

    /// <summary>Durée en minutes.</summary>
    public int DurationMinutes { get; private set; }

    /// <summary>Tarif en francs CFA.</summary>
    public int FeeXof { get; private set; }

    /// <summary>Acompte en francs CFA.</summary>
    public int DepositXof { get; private set; }

    /// <summary>Acte pris en charge par la CMU (informatif).</summary>
    public bool CmuCovered { get; private set; }

    /// <summary>Réservation en ligne autorisée.</summary>
    public bool OnlineBooking { get; private set; }

    /// <summary>Acte supprimé (pierre tombale).</summary>
    public bool Deleted { get; private set; }

    /// <summary>Instant (UTC) de l'événement qui a produit l'état courant.</summary>
    public DateTime UpdatedAt { get; private set; }

    /// <summary>Crée un acte projeté.</summary>
    public static PublicAct Create(Guid actId, Guid professionalId, Guid establishmentId, string label, int durationMinutes, int feeXof, int depositXof, bool cmuCovered, bool onlineBooking, bool deleted, DateTime occurredAt) =>
        new()
        {
            ActId = actId,
            ProfessionalId = professionalId,
            EstablishmentId = establishmentId,
            Label = label,
            DurationMinutes = durationMinutes,
            FeeXof = feeXof,
            DepositXof = depositXof,
            CmuCovered = cmuCovered,
            OnlineBooking = onlineBooking,
            Deleted = deleted,
            UpdatedAt = occurredAt
        };

    /// <summary>Applique un nouvel état, y compris le praticien (un acte peut être réattribué dans Staff) ; un événement plus ancien est ignoré. L'établissement d'un acte ne change jamais dans Staff.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(Guid professionalId, string label, int durationMinutes, int feeXof, int depositXof, bool cmuCovered, bool onlineBooking, bool deleted, DateTime occurredAt)
    {
        if (occurredAt < UpdatedAt)
            return false;

        ProfessionalId = professionalId;
        Label = label;
        DurationMinutes = durationMinutes;
        FeeXof = feeXof;
        DepositXof = depositXof;
        CmuCovered = cmuCovered;
        OnlineBooking = onlineBooking;
        Deleted = deleted;
        UpdatedAt = occurredAt;
        return true;
    }
}
