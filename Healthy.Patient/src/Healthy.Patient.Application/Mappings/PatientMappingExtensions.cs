using Healthy.Patient.Application.DTOs;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Mappings;

/// <summary>
/// Extension methods for mapping Patient aggregates to DTOs.
/// </summary>
public static class PatientMappingExtensions
{
    /// <summary>
    /// Maps a Patient aggregate to a PatientResponse.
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
    /// Maps a collection of Patient aggregates to PatientResponse collection.
    /// </summary>
    public static IEnumerable<PatientResponse> ToResponse(this IEnumerable<PatientAggregate> patients)
    {
        return patients.Select(ToResponse);
    }
}
