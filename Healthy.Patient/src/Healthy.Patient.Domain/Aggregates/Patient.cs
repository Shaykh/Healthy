using Healthy.Patient.Domain.Events;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Domain.Aggregates;

/// <summary>
/// Aggregate root representing a patient.
/// </summary>
public sealed class Patient : AggregateRoot
{
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public DateOnly DateOfBirth { get; private set; }
    public string? Email { get; private set; }
    public string? PhoneNumber { get; private set; }
    public string PatientNumber { get; private set; } = string.Empty;
    public DateTimeOffset LastActivityDate { get; private set; }

    // EF Core requires a parameterless constructor
    private Patient()
    {
    }

    private Patient(
        Guid id,
        string firstName,
        string lastName,
        DateOnly dateOfBirth,
        string patientNumber,
        string? email = null,
        string? phoneNumber = null)
    {
        Id = id;
        FirstName = firstName;
        LastName = lastName;
        DateOfBirth = dateOfBirth;
        PatientNumber = patientNumber;
        Email = email;
        PhoneNumber = phoneNumber;
    }

    /// <summary>
    /// Creates a new patient.
    /// </summary>
    /// <param name="firstName">First name.</param>
    /// <param name="lastName">Last name.</param>
    /// <param name="dateOfBirth">Date of birth.</param>
    /// <param name="patientNumber">Patient number (e.g. PAT-YYYY-NNNNN).</param>
    /// <param name="email">Optional email.</param>
    /// <param name="phoneNumber">Optional phone number.</param>
    public static Result<Patient> Create(
        string firstName,
        string lastName,
        DateOnly dateOfBirth,
        string patientNumber,
        string? email = null,
        string? phoneNumber = null)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            return Result.Failure<Patient>(Error.Validation("First name is required."));

        if (string.IsNullOrWhiteSpace(lastName))
            return Result.Failure<Patient>(Error.Validation("Last name is required."));

        if (string.IsNullOrWhiteSpace(patientNumber))
            return Result.Failure<Patient>(Error.Validation("Patient number is required."));

        var patient = new Patient(
            Guid.NewGuid(),
            firstName.Trim(),
            lastName.Trim(),
            dateOfBirth,
            patientNumber.Trim(),
            email?.Trim(),
            phoneNumber?.Trim());

        patient.RaiseDomainEvent(new PatientCreatedEvent(
            patient.Id,
            patient.FirstName,
            patient.LastName,
            patient.DateOfBirth,
            patient.Email,
            patient.PhoneNumber));
        patient.UpdateLastActivityDate();

        return Result.Success(patient);
    }

    /// <summary>
    /// Updates patient information.
    /// </summary>
    public Result Update(
        string firstName,
        string lastName,
        DateOnly dateOfBirth,
        string? email = null,
        string? phoneNumber = null)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            return Result.Failure(Error.Validation("First name is required."));

        if (string.IsNullOrWhiteSpace(lastName))
            return Result.Failure(Error.Validation("Last name is required."));

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        DateOfBirth = dateOfBirth;
        Email = email?.Trim();
        PhoneNumber = phoneNumber?.Trim();

        RaiseDomainEvent(new PatientUpdatedEvent(
            Id,
            FirstName,
            LastName,
            DateOfBirth,
            Email,
            PhoneNumber));
        UpdateLastActivityDate();
        return Result.Success();
    }

    public void UpdateLastActivityDate()
    {
        LastActivityDate = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Gets the patient's full name.
    /// </summary>
    public string FullName => $"{FirstName} {LastName}".Trim();
}
