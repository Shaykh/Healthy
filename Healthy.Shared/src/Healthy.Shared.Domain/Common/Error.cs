namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Erreur de domaine, identifiée par un code et un message.
/// </summary>
public sealed record Error(string Code, string Message)
{
    /// <summary>Absence d'erreur, portée par les résultats en succès.</summary>
    public static readonly Error None = new(string.Empty, string.Empty);

    /// <summary>Crée une erreur <c>NotFound</c> : l'entité <paramref name="entity"/> d'identifiant <paramref name="id"/> est introuvable.</summary>
    public static Error NotFound(string entity, object id) =>
        new("NotFound", $"{entity} with ID {id} was not found.");

    /// <summary>Crée une erreur <c>Conflict</c> (conflit avec l'état courant), mappée en HTTP 409.</summary>
    public static Error Conflict(string message) =>
        new("Conflict", message);

    /// <summary>
    /// Doublon d'un effet métier déjà présent (clé d'idempotence). Réservé au pré-contrôle par clé métier positif et à la violation
    /// d'unicité sur un index d'idempotence ; un <see cref="Conflict"/> n'est pas toujours un doublon. Mappé en HTTP 409 comme <see cref="Conflict"/>.
    /// </summary>
    public static Error Duplicate(string message) =>
        new("Duplicate", message);

    /// <summary>Crée une erreur <c>Validation</c> (données invalides), mappée en HTTP 400.</summary>
    public static Error Validation(string message) =>
        new("Validation", message);

    /// <summary>Crée une erreur <c>InvalidOperation</c> (opération impossible dans l'état courant), mappée en HTTP 400.</summary>
    public static Error InvalidOperation(string message) =>
        new("InvalidOperation", message);

    /// <summary>Convertit un message en erreur de code <c>Error</c>.</summary>
    public static implicit operator Error(string message) =>
        new("Error", message);
}
