namespace Healthy.Appointment.Domain.Repositories;

/// <summary>Levée par l'unité de travail quand la contrainte d'exclusion des périodes occupées refuse une période qui en recoupe une autre du même praticien (RG-032, RG-033).</summary>
public sealed class OccupiedPeriodConflictException(Exception? innerException = null)
    : Exception("The period overlaps another occupied period of the practitioner.", innerException);
