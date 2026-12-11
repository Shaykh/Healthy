using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetMyEstablishments;

/// <summary>Établissements de l'utilisateur (<c>getMyEstablishments</c>) : ceux de son claim <c>establishments</c>, passés par le contrôleur.</summary>
public sealed record GetMyEstablishmentsQuery(IReadOnlyList<Guid> EstablishmentIds) : IQuery<Result<IReadOnlyList<EstablishmentSummaryResponse>>>;
