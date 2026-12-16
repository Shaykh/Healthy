using Healthy.Shared.Domain.Events;

namespace Healthy.Compliance.Domain.Events;

/// <summary>Événement de domaine levé lorsqu'un consentement est accordé ; identifiants, nature et version seulement.</summary>
public sealed record ConsentGrantedEvent(Guid ConsentId, Guid PatientId, string Kind, string Version, Guid GrantedByPatientId) : IDomainEvent
{
    /// <inheritdoc />
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
