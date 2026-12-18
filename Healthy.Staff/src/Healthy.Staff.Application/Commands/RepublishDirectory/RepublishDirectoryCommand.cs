using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Application.Commands.RepublishDirectory;

/// <summary>Bilan de la republication : nombre de professionnels et d'actes republiés.</summary>
public sealed record RepublishDirectoryResult(int Professionals, int Acts);

/// <summary>
/// Commande d'exploitation <c>republish-directory</c> (itération 14, REV-14-003), lancée en ligne de commande (<c>dotnet Healthy.Staff.Api.dll republish-directory</c>, voir
/// <c>docs/RUNBOOKS.md</c>) : aucune route HTTP. Elle republie par l'outbox l'état courant de chaque professionnel (<c>staff.professional-profile-changed</c>) et de chaque
/// acte (<c>staff.act-changed</c>), pour alimenter l'annuaire à partir des données antérieures à l'itération 14. Idempotente.
/// </summary>
public sealed record RepublishDirectoryCommand : ICommand<Result<RepublishDirectoryResult>>;
