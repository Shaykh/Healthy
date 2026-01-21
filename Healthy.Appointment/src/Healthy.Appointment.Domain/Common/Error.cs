namespace Healthy.Appointment.Domain.Common;

/// <summary>
/// Represents a domain error.
/// </summary>
public sealed record Error(string Code, string Message)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    public static Error NotFound(string entity, object id) =>
        new("NotFound", $"{entity} with ID {id} was not found.");

    public static Error Conflict(string message) =>
        new("Conflict", message);

    public static Error Validation(string message) =>
        new("Validation", message);

    public static Error InvalidOperation(string message) =>
        new("InvalidOperation", message);

    public static implicit operator Error(string message) =>
        new("Error", message);
}
