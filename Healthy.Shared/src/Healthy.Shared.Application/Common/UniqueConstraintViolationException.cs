namespace Healthy.Shared.Application.Common;

/// <summary>
/// Violation d'une contrainte d'unicité (PostgreSQL <c>23505</c>) levée par <see cref="IUnitOfWork.SaveChangesAsync"/>.
/// La couche Application ne référence pas Npgsql : l'implémentation de l'unité de travail traduit l'exception d'infrastructure
/// et porte le nom de la contrainte, que le handler de commande utilise pour distinguer un index d'idempotence d'une autre contrainte.
/// </summary>
public sealed class UniqueConstraintViolationException : Exception
{
    /// <summary>Crée l'exception avec le nom de la contrainte violée (nul s'il est inconnu) et l'exception d'origine.</summary>
    public UniqueConstraintViolationException(string? constraintName, Exception innerException)
        : base($"Unique constraint violation on '{constraintName ?? "unknown"}'.", innerException)
    {
        ConstraintName = constraintName;
    }

    /// <summary>Nom de la contrainte ou de l'index unique violé, s'il est connu.</summary>
    public string? ConstraintName { get; }
}
