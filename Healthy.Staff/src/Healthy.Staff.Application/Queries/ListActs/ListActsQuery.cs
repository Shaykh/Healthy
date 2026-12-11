using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.ListActs;

/// <summary>Actes de l'établissement actif (<c>listActs</c>, POL-141).</summary>
public sealed record ListActsQuery : IQuery<Result<IReadOnlyList<ActResponse>>>;
