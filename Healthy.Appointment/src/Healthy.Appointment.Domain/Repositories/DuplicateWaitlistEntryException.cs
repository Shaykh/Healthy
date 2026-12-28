namespace Healthy.Appointment.Domain.Repositories;

/// <summary>Deux inscriptions simultanées du même patient pour le même praticien : l'index unique a refusé la seconde (REV-16-003).</summary>
public sealed class DuplicateWaitlistEntryException(Exception? innerException = null) : Exception("The patient is already on the waitlist.", innerException);
