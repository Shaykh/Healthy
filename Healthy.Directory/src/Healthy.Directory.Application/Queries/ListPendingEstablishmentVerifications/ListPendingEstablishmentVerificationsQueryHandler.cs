using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.ListPendingEstablishmentVerifications;

/// <summary>Lit la file par le lecteur « système » (vue <c>pending_establishment_verifications</c>, D3).</summary>
public sealed class ListPendingEstablishmentVerificationsQueryHandler(IPendingVerificationReader reader)
    : IQueryHandler<ListPendingEstablishmentVerificationsQuery, Result<PagedResult<VerificationResponse>>>
{
    public async Task<Result<PagedResult<VerificationResponse>>> HandleAsync(ListPendingEstablishmentVerificationsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await reader.ListAsync(query.Page, query.PageSize, cancellationToken));
}
