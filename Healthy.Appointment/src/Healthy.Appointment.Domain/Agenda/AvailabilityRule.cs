using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>
/// Plage de disponibilité récurrente d'un praticien sur un site, pour un ou plusieurs actes (US-039, table <c>availability_rules</c>). Heures locales
/// <c>Africa/Abidjan</c> (RG-048), jour ISO (1 lundi à 7 dimanche), validité facultative. Les créneaux ne sont pas stockés : ils sont calculés (D3).
/// </summary>
public sealed class AvailabilityRule : Entity, IEstablishmentScoped
{
    private AvailabilityRule()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Praticien.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Site.</summary>
    public Guid SiteId { get; private set; }

    /// <summary>Jour ISO, 1 (lundi) à 7 (dimanche).</summary>
    public int Weekday { get; private set; }

    /// <summary>Début (heure locale).</summary>
    public TimeOnly StartTime { get; private set; }

    /// <summary>Fin (heure locale).</summary>
    public TimeOnly EndTime { get; private set; }

    /// <summary>Actes proposés sur la plage.</summary>
    public IReadOnlyList<Guid> ActIds { get; private set; } = [];

    /// <summary>Réservable en ligne ; sinon aucun créneau public (D3).</summary>
    public bool OnlineBooking { get; private set; } = true;

    /// <summary>Premier jour de validité (inclus), ou <see langword="null"/>.</summary>
    public DateOnly? ValidFrom { get; private set; }

    /// <summary>Dernier jour de validité (inclus), ou <see langword="null"/>.</summary>
    public DateOnly? ValidTo { get; private set; }

    /// <summary>Crée une plage après validation de sa forme (jour, heures, actes, validité).</summary>
    public static Result<AvailabilityRule> Create(
        Guid establishmentId, Guid professionalId, Guid siteId, int weekday, TimeOnly startTime, TimeOnly endTime,
        IReadOnlyCollection<Guid> actIds, bool onlineBooking, DateOnly? validFrom, DateOnly? validTo)
    {
        var rule = new AvailabilityRule { EstablishmentId = establishmentId, ProfessionalId = professionalId };
        var applied = rule.Apply(siteId, weekday, startTime, endTime, actIds, onlineBooking, validFrom, validTo);
        return applied.IsFailure ? Result.Failure<AvailabilityRule>(applied.Error) : Result.Success(rule);
    }

    /// <summary>Remplace le contenu de la plage (le praticien et l'établissement ne changent pas) après validation de sa forme.</summary>
    public Result Update(Guid siteId, int weekday, TimeOnly startTime, TimeOnly endTime, IReadOnlyCollection<Guid> actIds, bool onlineBooking, DateOnly? validFrom, DateOnly? validTo) =>
        Apply(siteId, weekday, startTime, endTime, actIds, onlineBooking, validFrom, validTo);

    private Result Apply(Guid siteId, int weekday, TimeOnly startTime, TimeOnly endTime, IReadOnlyCollection<Guid> actIds, bool onlineBooking, DateOnly? validFrom, DateOnly? validTo)
    {
        if (weekday is < 1 or > 7)
            return Result.Failure(AgendaErrors.InvalidAvailabilityRule("The weekday must be between 1 (Monday) and 7 (Sunday)."));
        if (endTime <= startTime)
            return Result.Failure(AgendaErrors.InvalidAvailabilityRule("The end time must be after the start time."));
        if (actIds is null || actIds.Count == 0)
            return Result.Failure(AgendaErrors.InvalidAvailabilityRule("At least one act is required."));
        if (validFrom.HasValue && validTo.HasValue && validTo < validFrom)
            return Result.Failure(AgendaErrors.InvalidAvailabilityRule("The end of validity must not be before its start."));

        SiteId = siteId;
        Weekday = weekday;
        StartTime = startTime;
        EndTime = endTime;
        ActIds = actIds.Distinct().ToList();
        OnlineBooking = onlineBooking;
        ValidFrom = validFrom;
        ValidTo = validTo;
        return Result.Success();
    }

    /// <summary>Indique si la plage est valide le jour local donné.</summary>
    public bool IsValidOn(DateOnly localDate) => (ValidFrom is null || ValidFrom <= localDate) && (ValidTo is null || localDate <= ValidTo);
}
