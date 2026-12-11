using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.ListPendingProfessionalVerifications;

/// <summary>File des professionnels en attente de vérification (<c>listPendingProfessionalVerifications</c>, POL-190).</summary>
public sealed record ListPendingProfessionalVerificationsQuery(int Page = 1, int PageSize = 20) : IQuery<Result<PagedResult<VerificationSummaryResponse>>>;
