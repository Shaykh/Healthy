using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.ListPendingProfessionalVerifications;

/// <summary>Liste, du plus ancien au plus récent, les professionnels <c>pending</c> avec les identifiants de leurs justificatifs (US-012).</summary>
public sealed class ListPendingProfessionalVerificationsQueryHandler(IProfessionalRepository professionals)
    : IQueryHandler<ListPendingProfessionalVerificationsQuery, Result<PagedResult<VerificationSummaryResponse>>>
{
    public async Task<Result<PagedResult<VerificationSummaryResponse>>> HandleAsync(ListPendingProfessionalVerificationsQuery query, CancellationToken cancellationToken)
    {
        var (items, total) = await professionals.ListPendingAsync(query.Page, query.PageSize, cancellationToken);
        var documents = items.Count == 0
            ? []
            : await professionals.GetDocumentsAsync(items.Select(p => p.Id).ToList(), cancellationToken);

        var summaries = items
            .Select(p => new VerificationSummaryResponse(
                p.Id, "professional", p.DisplayName(), p.SubmittedAt, documents.Where(d => d.ProfessionalId == p.Id).Select(d => d.Id).ToList()))
            .ToList();

        return Result.Success(new PagedResult<VerificationSummaryResponse> { Items = summaries, Page = query.Page, PageSize = query.PageSize, TotalCount = total });
    }
}
