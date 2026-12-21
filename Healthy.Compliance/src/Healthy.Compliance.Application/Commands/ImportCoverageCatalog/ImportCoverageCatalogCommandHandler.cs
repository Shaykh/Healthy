using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Compliance.Application.Commands.ImportCoverageCatalog;

/// <summary>
/// Importe une version du catalogue CMU (D9). La version, la ligne du journal d'audit (<c>import-coverage-catalog</c>) et l'événement
/// <c>compliance.coverage-catalog-imported</c> (outbox) sont écrits par <b>une seule</b> validation : tout ou rien. L'ancienne version est conservée ;
/// la nouvelle devient la version en vigueur. Le droit (<c>platform_admin</c>, POL-192) est contrôlé par la politique de la route.
/// </summary>
public sealed class ImportCoverageCatalogCommandHandler(
    ICurrentUser user,
    ICoverageCatalogRepository repository,
    IAdminAuditRepository audit,
    TimeProvider clock,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork,
    ILogger<ImportCoverageCatalogCommandHandler> logger)
    : ICommandHandler<ImportCoverageCatalogCommand, Result<CoverageCatalogResponse>>
{
    public async Task<Result<CoverageCatalogResponse>> HandleAsync(ImportCoverageCatalogCommand command, CancellationToken cancellationToken)
    {
        if (command.CoveredServices.Any(s => s.PatientShareRate is null))
            return Result.Failure<CoverageCatalogResponse>(ComplianceErrors.InvalidCoverageCatalog("each service needs a patient share"));

        var now = clock.GetUtcNow().UtcDateTime;
        var actor = user.Subject ?? string.Empty;
        var created = CoverageCatalogVersion.Import(
            command.Source,
            command.ReferenceDate,
            command.CoveredServices.Select(s => new CoveredService(s.Code, s.Label, s.PatientShareRate!.Value)),
            command.ConventionedEstablishmentIds,
            actor,
            now);
        if (created.IsFailure)
            return Result.Failure<CoverageCatalogResponse>(created.Error);

        var version = created.Value;
        await repository.AddAsync(version, cancellationToken);
        audit.Stage(AdminAuditEntry.ForCoverageCatalogImport(actor, user.PlatformRoles, version.Id, now));
        await eventDispatcher.DispatchAsync(version.DomainEvents, cancellationToken);
        version.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Coverage catalog imported: VersionId={VersionId}, Services={Services}, Establishments={Establishments}",
            version.Id, version.CoveredServices.Count, version.ConventionedEstablishmentIds.Length);
        return Result.Success(CoverageCatalogResponse.From(version));
    }
}
