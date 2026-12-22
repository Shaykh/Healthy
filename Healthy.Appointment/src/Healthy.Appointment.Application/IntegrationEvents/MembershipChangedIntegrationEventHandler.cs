using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.membership-changed</c> dans <c>establishment_practitioners</c> (D4) : rôles et statut de l'appartenance. Idempotent : l'identifiant de l'appartenance est la clé,
/// un événement plus ancien que l'état courant est ignoré.
/// Quand le professionnel n'a plus d'appartenance active de praticien dans l'établissement (révocation, expiration, rôle retiré), ses plages et ses blocages y sont supprimés
/// puis la prochaine disponibilité est recalculée (REV-15-001) ; le rejeu est sans effet.
/// </summary>
public sealed class MembershipChangedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IAgendaRepository repository,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    ILogger<MembershipChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<MembershipChangedIntegrationEvent>
{
    public async Task HandleAsync(MembershipChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("staff.membership-changed carries no establishment.");

        using (contextAccessor.Use(establishmentId))
        {
            var existing = await repository.GetMembershipAsync(integrationEvent.MembershipId, cancellationToken);
            if (existing is null)
            {
                await repository.AddMembershipAsync(
                    AgendaPractitioner.Create(
                        integrationEvent.MembershipId, establishmentId, integrationEvent.ProfessionalId, integrationEvent.Roles, integrationEvent.Status, integrationEvent.OccurredOn),
                    cancellationToken);
            }
            else if (!existing.Apply(integrationEvent.ProfessionalId, integrationEvent.Roles, integrationEvent.Status, integrationEvent.OccurredOn))
            {
                logger.LogInformation("Membership {MembershipId} event is older than the current state; ignored.", integrationEvent.MembershipId);
                return;
            }

            if (integrationEvent.ProfessionalId is { } leaving
                && !(await repository.ListMembershipsAsync(leaving, cancellationToken)).Any(m => m.IsActivePractitioner))
            {
                // Appartenance révoquée ou expirée, ou rôle de praticien retiré (REV-15-001) : les plages et les blocages de cet établissement disparaissent,
                // sinon ils bloqueraient en 409 les plages du praticien ailleurs (RG-033) sans que personne puisse les supprimer. Une suspension ne supprime rien.
                foreach (var rule in await repository.ListRulesAsync([leaving], null, cancellationToken))
                    repository.RemoveRule(rule);
                foreach (var block in await repository.ListAllBlocksAsync(leaving, cancellationToken))
                    repository.RemoveOccupied(block);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            if (integrationEvent.ProfessionalId is { } professionalId)
                await recalculator.RecomputeAsync(professionalId, cancellationToken);
        }
    }
}
