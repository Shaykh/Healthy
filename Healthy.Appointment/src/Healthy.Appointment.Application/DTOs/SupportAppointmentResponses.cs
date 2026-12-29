namespace Healthy.Appointment.Application.DTOs;

/// <summary>Rendez-vous vu par l'assistance (schéma <c>SupportAppointment</c>).</summary>
public sealed record SupportAppointmentResponse(string Code, DateTime Start, string ProfessionalDisplayName, string SiteName, string Status);

/// <summary>Page (schéma <c>PagedSupportAppointments</c>).</summary>
public sealed record PagedSupportAppointmentsResponse(IReadOnlyList<SupportAppointmentResponse> Items, int Page, int PageSize, int TotalCount);
