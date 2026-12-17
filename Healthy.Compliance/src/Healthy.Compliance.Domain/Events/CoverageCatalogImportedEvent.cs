using Healthy.Shared.Domain.Events;

namespace Healthy.Compliance.Domain.Events;

/// <summary>Événement de domaine levé à l'import d'une version du catalogue CMU ; identifiants et dates seulement.</summary>
public sealed record CoverageCatalogImportedEvent(Guid VersionId, DateOnly ReferenceDate, DateTime ImportedAt, IReadOnlyList<Guid> ConventionedEstablishmentIds) : IDomainEvent
{
    /// <inheritdoc />
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
