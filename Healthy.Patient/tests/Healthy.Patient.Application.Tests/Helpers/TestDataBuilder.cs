using Healthy.Patient.Domain.Aggregates;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Tests.Helpers;

/// <summary>
/// Helper for building patient test data.
/// </summary>
public static class TestDataBuilder
{
    public static PatientAggregate CreatePatient(
        string firstName = "John",
        string lastName = "Doe",
        DateOnly? dateOfBirth = null,
        string? patientNumber = null,
        string? email = null,
        string? phoneNumber = null)
    {
        dateOfBirth ??= new DateOnly(1990, 5, 15);
        patientNumber ??= "PAT-2025-00001";

        var result = PatientAggregate.Create(firstName, lastName, dateOfBirth.Value, patientNumber, email, phoneNumber);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }
}
