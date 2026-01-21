using Healthy.Appointment.Domain.Common;

namespace Healthy.Appointment.Domain.ValueObjects;

/// <summary>
/// Value object representing the status of an appointment.
/// </summary>
public sealed record AppointmentStatus
{
    public static readonly AppointmentStatus Scheduled = new("Scheduled");
    public static readonly AppointmentStatus Confirmed = new("Confirmed");
    public static readonly AppointmentStatus Completed = new("Completed");
    public static readonly AppointmentStatus Cancelled = new("Cancelled");
    public static readonly AppointmentStatus NoShow = new("NoShow");

    public string Value { get; }

    private AppointmentStatus(string value)
    {
        Value = value;
    }

    public static Result<AppointmentStatus> FromString(string value)
    {
        return value switch
        {
            "Scheduled" => Result.Success(Scheduled),
            "Confirmed" => Result.Success(Confirmed),
            "Completed" => Result.Success(Completed),
            "Cancelled" => Result.Success(Cancelled),
            "NoShow" => Result.Success(NoShow),
            _ => Result.Failure<AppointmentStatus>(Error.Validation($"Invalid appointment status: {value}"))
        };
    }

    public bool CanTransitionTo(AppointmentStatus newStatus)
    {
        return Value switch
        {
            "Scheduled" => newStatus == Confirmed || newStatus == Cancelled,
            "Confirmed" => newStatus == Completed || newStatus == Cancelled || newStatus == NoShow,
            "Completed" => false,
            "Cancelled" => false,
            "NoShow" => false,
            _ => false
        };
    }

}
