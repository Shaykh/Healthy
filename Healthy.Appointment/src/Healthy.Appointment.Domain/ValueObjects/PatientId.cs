using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.ValueObjects;

/// <summary>
/// Objet-valeur représentant l'identifiant d'un patient.
/// </summary>
public sealed record PatientId
{
    public Guid Value { get; }

    private PatientId(Guid value)
    {
        Value = value;
    }

    public static Result<PatientId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<PatientId>(Error.Validation("Patient ID cannot be empty."));

        return Result.Success(new PatientId(value));
    }

    public static PatientId CreateNew() => new(Guid.NewGuid());

    public static implicit operator Guid(PatientId patientId) => patientId.Value;
}
