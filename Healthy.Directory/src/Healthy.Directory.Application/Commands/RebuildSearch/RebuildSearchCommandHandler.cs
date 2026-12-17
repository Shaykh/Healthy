using Healthy.Directory.Application.Abstractions;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.RebuildSearch;

/// <summary>
/// Reconstruit <c>search_entries</c> depuis l'état des projections (idempotent : une seconde exécution ne change rien). Le recalcul est le même que celui des événements,
/// établissement par établissement ; les lignes des établissements disparus sont retirées.
/// </summary>
public sealed class RebuildSearchCommandHandler(ISearchProjector projector) : ICommandHandler<RebuildSearchCommand, Result<int>>
{
    public async Task<Result<int>> HandleAsync(RebuildSearchCommand command, CancellationToken cancellationToken) =>
        Result.Success(await projector.RebuildAllAsync(cancellationToken));
}
