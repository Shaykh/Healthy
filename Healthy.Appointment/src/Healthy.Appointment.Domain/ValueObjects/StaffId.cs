using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.ValueObjects;

/// <summary>
/// Objet-valeur représentant l'identifiant d'un membre du personnel.
/// </summary>
public sealed record StaffId
{
    public Guid Value { get; }

    private StaffId(Guid value)
    {
        Value = value;
    }

    public static Result<StaffId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<StaffId>(Error.Validation("Staff ID cannot be empty."));

        return Result.Success(new StaffId(value));
    }

    public static StaffId CreateNew() => new(Guid.NewGuid());

    public static implicit operator Guid(StaffId staffId) => staffId.Value;
}
