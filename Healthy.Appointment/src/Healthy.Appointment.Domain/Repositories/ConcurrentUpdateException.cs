namespace Healthy.Appointment.Domain.Repositories;

/// <summary>Un rendez-vous ou sa période a été modifié par une autre demande entre la lecture et l'enregistrement (REV-16-007).</summary>
public sealed class ConcurrentUpdateException(Exception? innerException = null) : Exception("The appointment was modified by another request.", innerException);
