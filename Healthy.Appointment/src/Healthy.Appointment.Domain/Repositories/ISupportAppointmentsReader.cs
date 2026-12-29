namespace Healthy.Appointment.Domain.Repositories;

/// <summary>Rendez-vous vu par l'assistance (D16, RG-019) : ni acte, ni type, ni motif, ni montant, ni établissement.</summary>
public sealed record SupportAppointment(string Code, DateTime Start, string ProfessionalDisplayName, string SiteName, string Status);

/// <summary>Lecture, tous établissements confondus, des rendez-vous d'un patient pour l'assistance (vue <c>support_patient_appointments</c>).</summary>
public interface ISupportAppointmentsReader
{
    /// <summary>Page des rendez-vous du patient, du plus récent au plus ancien, et leur nombre total.</summary>
    Task<(IReadOnlyList<SupportAppointment> Items, int Total)> ListAsync(Guid patientId, int page, int pageSize, CancellationToken cancellationToken = default);
}
