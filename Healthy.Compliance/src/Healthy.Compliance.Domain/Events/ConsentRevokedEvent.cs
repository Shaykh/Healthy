using Healthy.Shared.Domain.Events;

namespace Healthy.Compliance.Domain.Events;

/// <summary>Événement de domaine levé lorsqu'un consentement est retiré ; <c>GrantedByPatientId</c> reste le patient qui l'avait accordé.</summary>
public sealed record ConsentRevokedEvent(Guid ConsentId, Guid PatientId, string Kind, string Version, Guid GrantedByPatientId) : IDomainEvent
{
    /// <inheritdoc />
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
