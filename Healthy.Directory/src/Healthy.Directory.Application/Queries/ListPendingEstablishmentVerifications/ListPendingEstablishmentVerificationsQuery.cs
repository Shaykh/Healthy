using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.ListPendingEstablishmentVerifications;

/// <summary>File des établissements en attente de vérification (<c>listPendingEstablishmentVerifications</c>, POL-190).</summary>
public sealed record ListPendingEstablishmentVerificationsQuery(int Page, int PageSize) : IQuery<Result<PagedResult<VerificationResponse>>>;
