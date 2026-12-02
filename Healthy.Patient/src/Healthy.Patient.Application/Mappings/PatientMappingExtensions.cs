using Healthy.Patient.Application.DTOs;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Mappings;

/// <summary>
/// Méthodes d'extension de conversion des agrégats <c>Patient</c> en DTO.
/// </summary>
public static class PatientMappingExtensions
{
    /// <summary>
    /// Convertit un agrégat <c>Patient</c> en <c>PatientResponse</c>.
    /// </summary>
    public static PatientResponse ToResponse(this PatientAggregate patient)
    {
        return new PatientResponse
        {
            Id = patient.Id,
            PatientNumber = patient.PatientNumber,
            FirstName = patient.FirstName,
            LastName = patient.LastName,
            FullName = patient.FullName,
            DateOfBirth = patient.DateOfBirth,
            Email = patient.Email,
            PhoneNumber = patient.PhoneNumber,
            LastActivityDate = patient.LastActivityDate
        };
    }

    /// <summary>
    /// Convertit une collection d'agrégats <c>Patient</c> en collection de <c>PatientResponse</c>.
    /// </summary>
    public static IEnumerable<PatientResponse> ToResponse(this IEnumerable<PatientAggregate> patients)
    {
        return patients.Select(ToResponse);
    }
}
