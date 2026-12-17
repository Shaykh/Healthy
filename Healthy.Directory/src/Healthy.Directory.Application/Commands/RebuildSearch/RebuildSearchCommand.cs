using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.RebuildSearch;

/// <summary>
/// Reconstruction complète de la projection de recherche (<c>rebuild-search</c>, D3), lancée par l'exploitant en ligne de commande (<c>dotnet Healthy.Directory.Api.dll rebuild-search</c>,
/// voir <c>docs/RUNBOOKS.md</c>) : aucune route HTTP. Le résultat est le nombre d'établissements recalculés.
/// </summary>
public sealed record RebuildSearchCommand : ICommand<Result<int>>;
