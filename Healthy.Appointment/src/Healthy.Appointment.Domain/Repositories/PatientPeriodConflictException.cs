namespace Healthy.Appointment.Domain.Repositories;

/// <summary>Levée par l'unité de travail quand la contrainte <c>appointments_patient_no_overlap</c> refuse un rendez-vous qui en recoupe un autre du même patient (RG-035, tous établissements).</summary>
public sealed class PatientPeriodConflictException(Exception? innerException = null)
    : Exception("The appointment overlaps another active appointment of the patient.", innerException);
