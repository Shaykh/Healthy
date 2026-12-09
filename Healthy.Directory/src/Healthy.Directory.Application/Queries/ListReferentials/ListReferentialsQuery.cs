using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.ListReferentials;

/// <summary>Entrées d'un référentiel (<c>listReferentials</c>, POL-100) ; les entrées désactivées sont réservées au back-office.</summary>
public sealed record ListReferentialsQuery(string Kind, bool IncludeInactive) : IQuery<Result<IReadOnlyList<ReferentialItemResponse>>>;
