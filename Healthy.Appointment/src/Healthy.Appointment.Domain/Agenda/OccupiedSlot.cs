using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>
/// Période occupée d'un praticien (table <c>slots</c>, D3) : retenue (<c>held</c>), réservée (<c>booked</c>) ou bloquée (<c>blocked</c>). Les créneaux libres ne sont
/// jamais stockés. La contrainte d'exclusion <c>btree_gist</c> interdit deux périodes qui se recoupent pour un même praticien, tous établissements confondus
/// (RG-032, RG-033). Les périodes sont en UTC, demi-ouvertes <c>[Start, End)</c>.
/// </summary>
public sealed class OccupiedSlot : Entity, IEstablishmentScoped
{
    /// <summary>État retenu, en cours de réservation.</summary>
    public const string HeldState = "held";

    /// <summary>État réservé par un rendez-vous.</summary>
    public const string BookedState = "booked";

    /// <summary>État bloqué par le praticien ou le secrétariat (US-040).</summary>
    public const string BlockedState = "blocked";

    /// <summary>Longueur maximale du motif d'un blocage (colonne <c>Reason</c>).</summary>
    public const int MaxReasonLength = 500;

    private OccupiedSlot()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Praticien.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Site ; absent pour un blocage de toute la période.</summary>
    public Guid? SiteId { get; private set; }

    /// <summary>Début (UTC, inclus).</summary>
    public DateTime Start { get; private set; }

    /// <summary>Fin (UTC, exclue).</summary>
    public DateTime End { get; private set; }

    /// <summary><see cref="HeldState"/>, <see cref="BookedState"/> ou <see cref="BlockedState"/>.</summary>
    public string State { get; private set; } = string.Empty;

    /// <summary>Motif d'un blocage, jamais affiché au patient.</summary>
    public string? Reason { get; private set; }

    /// <summary>Crée un blocage (<c>to</c> postérieur à <c>from</c>).</summary>
    public static Result<OccupiedSlot> CreateBlock(Guid establishmentId, Guid professionalId, DateTime from, DateTime to, string? reason)
    {
        if (to <= from)
            return Result.Failure<OccupiedSlot>(AgendaErrors.InvalidBlock("The end of the block must be after its start."));

        var trimmed = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmed is { Length: > MaxReasonLength })
            return Result.Failure<OccupiedSlot>(AgendaErrors.InvalidBlock($"The reason cannot exceed {MaxReasonLength} characters."));

        return Result.Success(Create(establishmentId, professionalId, null, from, to, BlockedState, trimmed));
    }

    /// <summary>Crée une période occupée d'un état donné (rendez-vous, retenue) ; réservée aux tests (le rendez-vous passe par <see cref="CreateForAppointment"/>).</summary>
    public static OccupiedSlot CreateAppointmentPeriod(Guid establishmentId, Guid professionalId, Guid siteId, DateTime start, DateTime end, string state) =>
        Create(establishmentId, professionalId, siteId, start, end, state, null);

    /// <summary>Crée la période <c>booked</c> d'un rendez-vous (itération 16, D3), ou <c>held</c> pendant l'attente du paiement (itération 17, D4) : elle <b>porte l'identifiant du rendez-vous</b>, ce qui relie les deux sans colonne de plus et donne à RG-045 les identifiants des rendez-vous.</summary>
    public static OccupiedSlot CreateForAppointment(Guid appointmentId, Guid establishmentId, Guid professionalId, Guid siteId, DateTime start, DateTime end, bool held = false)
    {
        var slot = Create(establishmentId, professionalId, siteId, start, end, held ? HeldState : BookedState, null);
        slot.Id = appointmentId;
        return slot;
    }

    /// <summary>La période retenue devient réservée : le paiement est confirmé (D4).</summary>
    public void Confirm() => State = BookedState;

    /// <summary>Déplace la période d'un rendez-vous (déplacement, RG-037) ; la contrainte d'exclusion est évaluée à l'enregistrement.</summary>
    public void MoveTo(Guid siteId, DateTime start, DateTime end)
    {
        SiteId = siteId;
        Start = DateTime.SpecifyKind(start, DateTimeKind.Utc);
        End = DateTime.SpecifyKind(end, DateTimeKind.Utc);
    }

    private static OccupiedSlot Create(Guid establishmentId, Guid professionalId, Guid? siteId, DateTime start, DateTime end, string state, string? reason) => new()
    {
        EstablishmentId = establishmentId,
        ProfessionalId = professionalId,
        SiteId = siteId,
        Start = DateTime.SpecifyKind(start, DateTimeKind.Utc),
        End = DateTime.SpecifyKind(end, DateTimeKind.Utc),
        State = state,
        Reason = reason
    };

    /// <summary>Indique si la période recoupe l'intervalle demi-ouvert donné.</summary>
    public bool Overlaps(DateTime from, DateTime to) => Start < to && from < End;
}
