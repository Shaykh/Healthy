using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>Projection de <c>staff.act-changed</c> (table <c>acts</c>, D4) : durée et réservation en ligne d'un acte d'un praticien dans un établissement. L'identifiant est celui de l'acte.</summary>
public sealed class AgendaAct : Entity, IEstablishmentScoped
{
    private AgendaAct()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Praticien porteur de l'acte.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Libellé de l'acte.</summary>
    public string Label { get; private set; } = string.Empty;

    /// <summary>Durée en minutes.</summary>
    public int DurationMinutes { get; private set; }

    /// <summary>Réservation en ligne autorisée.</summary>
    public bool OnlineBooking { get; private set; }

    /// <summary>Tarif en francs CFA (conditions de réservation et montant du rendez-vous, itération 16).</summary>
    public int FeeXof { get; private set; }

    /// <summary>Acompte en francs CFA (affiché dans les conditions ; exigé à partir de l'itération 17).</summary>
    public int DepositXof { get; private set; }

    /// <summary>Acte supprimé (pierre tombale conservée).</summary>
    public bool Deleted { get; private set; }

    /// <summary>Date (UTC) de l'événement qui a produit l'état courant : un événement plus ancien reçu en retard est ignoré.</summary>
    public DateTime LastEventAt { get; private set; }

    /// <summary>Crée la projection d'un acte.</summary>
    public static AgendaAct Create(Guid actId, Guid establishmentId, Guid professionalId, string label, int durationMinutes, bool onlineBooking, bool deleted, DateTime occurredAt, int feeXof = 0, int depositXof = 0)
    {
        var act = new AgendaAct { EstablishmentId = establishmentId };
        act.Id = actId;
        act.Apply(professionalId, label, durationMinutes, onlineBooking, deleted, occurredAt, feeXof, depositXof);
        act.LastEventAt = occurredAt;
        return act;
    }

    /// <summary>Applique un nouvel état ; un événement plus ancien que l'état courant est ignoré.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(Guid professionalId, string label, int durationMinutes, bool onlineBooking, bool deleted, DateTime occurredAt, int feeXof = 0, int depositXof = 0)
    {
        if (LastEventAt != default && occurredAt < LastEventAt)
            return false;

        ProfessionalId = professionalId;
        Label = label;
        DurationMinutes = durationMinutes;
        OnlineBooking = onlineBooking;
        FeeXof = feeXof;
        DepositXof = depositXof;
        Deleted = deleted;
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
