namespace Healthy.Appointment.Domain.Agenda;

/// <summary>
/// Plage d'un praticien dans un établissement quelconque, telle que lue par la vue système <c>professional_availability_windows</c> (D5) : uniquement ce qui sert à
/// refuser un chevauchement entre établissements (RG-033).
/// </summary>
public sealed record AvailabilityWindow(Guid ProfessionalId, Guid EstablishmentId, int Weekday, TimeOnly StartTime, TimeOnly EndTime, DateOnly? ValidFrom, DateOnly? ValidTo)
{
    /// <summary>Indique si cette plage recoupe la plage candidate (même jour, heures qui se recoupent, validités qui se recoupent).</summary>
    public bool Overlaps(int weekday, TimeOnly startTime, TimeOnly endTime, DateOnly? validFrom, DateOnly? validTo) =>
        Weekday == weekday
        && StartTime < endTime && startTime < EndTime
        && (ValidFrom is null || validTo is null || ValidFrom <= validTo)
        && (validFrom is null || ValidTo is null || validFrom <= ValidTo);
}
