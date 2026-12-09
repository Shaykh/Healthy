using Healthy.Shared.Domain.Events;

namespace Healthy.Compliance.Domain.Events;

/// <summary>Événement de domaine levé au dépôt d'un justificatif ; l'identifiant et le type seulement (ni nom, ni emplacement du fichier).</summary>
public sealed record VerificationDocumentAddedEvent(Guid DocumentId, string SubjectKind, Guid SubjectId, string Kind) : IDomainEvent
{
    /// <inheritdoc />
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
