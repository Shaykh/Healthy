using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Healthy.Staff.Application.Commands.RepublishDirectory;

/// <summary>
/// Republie l'état courant des professionnels et des actes (<c>republish-directory</c>, REV-14-003) : un <c>staff.professional-profile-changed</c> par professionnel (tous
/// établissements, table transverse) puis, pour chaque établissement ayant des appartenances, un <c>staff.act-changed</c> par acte (contexte d'établissement ouvert à
/// chaque fois : les actes sont sous RLS). Les événements portent la date courante ; les consommateurs recalculent par clé et ignorent un événement plus ancien que
/// leur état, donc la commande se rejoue sans effet de bord. Une validation par lot (professionnels, puis un établissement à la fois).
/// </summary>
public sealed class RepublishDirectoryCommandHandler(
    IProfessionalRepository professionals,
    IMembershipRepository memberships,
    IActRepository acts,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    ILogger<RepublishDirectoryCommandHandler>? logger = null) : ICommandHandler<RepublishDirectoryCommand, Result<RepublishDirectoryResult>>
{
    public async Task<Result<RepublishDirectoryResult>> HandleAsync(RepublishDirectoryCommand command, CancellationToken cancellationToken)
    {
        var professionalCount = 0;
        foreach (var professional in await professionals.ListAllAsync(cancellationToken))
        {
            await outboxWriter.EnqueueAsync("staff.professional-profile-changed", ProfessionalEvents.ProfileChanged(professional, DateTime.UtcNow), cancellationToken);
            professionalCount++;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var actCount = 0;
        foreach (var establishmentId in await memberships.GetLinkedEstablishmentIdsAsync(cancellationToken))
        {
            using (contextAccessor.Use(establishmentId))
            {
                foreach (var act in await acts.ListAsync(cancellationToken))
                {
                    await outboxWriter.EnqueueAsync("staff.act-changed", ActEvents.Changed(act, deleted: false), cancellationToken);
                    actCount++;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        logger?.LogInformation("Directory republication queued: Professionals={Professionals}, Acts={Acts}", professionalCount, actCount);
        return Result.Success(new RepublishDirectoryResult(professionalCount, actCount));
    }
}
