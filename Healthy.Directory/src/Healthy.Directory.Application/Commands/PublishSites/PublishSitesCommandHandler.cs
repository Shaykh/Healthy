using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Directory;

namespace Healthy.Directory.Application.Commands.PublishSites;

/// <summary>
/// Republie <c>directory.site-changed</c> pour chaque site de chaque établissement non supprimé. Les établissements sont listés par la vue système (comme
/// <c>rebuild-search</c>) ; les sites de chacun sont lus puis écrits dans l'outbox sous le contexte de cet établissement, et validés établissement par établissement.
/// Idempotent : le consommateur d'Appointment est un upsert daté, rejouer la commande est sans effet de bord.
/// </summary>
public sealed class PublishSitesCommandHandler(
    IAdminEstablishmentSearchReader establishments,
    IEstablishmentContextAccessor contextAccessor,
    IEstablishmentRepository repository,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork) : ICommandHandler<PublishSitesCommand, Result<int>>
{
    private const string RoutingKey = "directory.site-changed";

    public async Task<Result<int>> HandleAsync(PublishSitesCommand command, CancellationToken cancellationToken)
    {
        var count = 0;
        foreach (var establishment in (await establishments.SearchAsync(string.Empty, int.MaxValue, cancellationToken)).OrderBy(e => e.Id))
        {
            using (contextAccessor.Use(establishment.Id))
            {
                var sites = await repository.GetSitesAsync(establishment.Id, cancellationToken);
                foreach (var site in sites)
                {
                    await outbox.EnqueueAsync(
                        RoutingKey,
                        new SiteChangedIntegrationEvent { EstablishmentId = establishment.Id, SiteId = site.Id, Name = site.Name, Active = true },
                        cancellationToken);
                    count++;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        return Result.Success(count);
    }
}
