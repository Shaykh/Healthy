namespace Healthy.Shared.Domain.Common;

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

    /// <summary>
    /// Doublon d'un effet métier déjà présent (clé d'idempotence). Réservé au pré-contrôle par clé métier positif et à la violation
    /// d'unicité sur un index d'idempotence ; un <see cref="Conflict"/> n'est pas toujours un doublon. Mappé en HTTP 409 comme <see cref="Conflict"/>.
    /// </summary>
    public static Error Duplicate(string message) =>
        new("Duplicate", message);

    public static Error Validation(string message) =>
        new("Validation", message);

    public static Error InvalidOperation(string message) =>
        new("InvalidOperation", message);

    public static implicit operator Error(string message) =>
        new("Error", message);
}
