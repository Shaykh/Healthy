using Healthy.Shared.Application.Common;
using Healthy.Staff.Application.Abstractions;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Healthy.Staff.Application.Identity;

/// <summary>
/// Synchronise l'identité Keycloak d'un professionnel (D7) : recalcule l'attribut <c>establishments</c> <b>en entier</b> depuis ses appartenances actives (liens transverses),
/// pose <c>professional_id</c> et ajuste le rôle <c>mfa_required</c> (présent si et seulement si le professionnel est <c>establishment_admin</c> actif quelque part).
/// Le recalcul complet rend la synchronisation insensible à l'ordre des messages et rejouable depuis la file morte.
/// </summary>
public sealed class ProfessionalIdentitySynchronizer(
    IProfessionalRepository professionals,
    IMembershipRepository memberships,
    IProfessionalIdentityAdmin identity,
    TimeProvider timeProvider,
    ILogger<ProfessionalIdentitySynchronizer> logger)
{
    /// <summary>Synchronise le professionnel donné ; <see cref="PermanentIntegrationEventException"/> s'il est inconnu de Staff.</summary>
    public async Task SynchroniseAsync(Guid professionalId, CancellationToken cancellationToken)
    {
        var professional = await professionals.GetAsync(professionalId, cancellationToken)
            ?? throw new PermanentIntegrationEventException($"Professional {professionalId} is unknown; its identity cannot be synchronised.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var links = await memberships.GetLinksAsync(professionalId, cancellationToken);
        var active = links
            .Where(link => link.EffectiveStatus(now) == MembershipStatus.Active)
            .GroupBy(link => link.LinkedEstablishmentId)
            .Select(group => new IdentityEstablishment(
                group.Key,
                group.SelectMany(link => link.Roles).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList()))
            .OrderBy(establishment => establishment.Id)
            .ToList();
        var mfaRequired = active.Any(establishment => establishment.Roles.Contains(EstablishmentRoles.EstablishmentAdmin, StringComparer.Ordinal));

        await identity.SetProfessionalIdAsync(professional.KeycloakUserId, professional.Id, cancellationToken);
        await identity.SetEstablishmentsAsync(professional.KeycloakUserId, active, cancellationToken);
        await identity.SetMfaRequiredAsync(professional.KeycloakUserId, mfaRequired, cancellationToken);

        // Aucune donnée personnelle dans le journal : identifiants et effectifs seulement.
        logger.LogInformation(
            "Identity of professional {ProfessionalId} synchronised: {EstablishmentCount} active establishment(s), mfa_required={MfaRequired}.",
            professionalId, active.Count, mfaRequired);
    }
}
