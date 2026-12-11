using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Pagination;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Directory.Infrastructure.Persistence;

/// <summary>Lit la file des établissements en attente par la vue <c>pending_establishment_verifications</c> (contexte système, D3).</summary>
internal sealed class PendingVerificationReader(DirectorySystemDbContext context) : IPendingVerificationReader
{
    public async Task<PagedResult<VerificationResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var total = await context.PendingEstablishmentVerifications.CountAsync(cancellationToken);
        var rows = await context.PendingEstablishmentVerifications
            .OrderBy(r => r.SubmittedAt)
            .ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new VerificationResponse(r.Id, "establishment", r.Name, r.SubmittedAt, r.DocumentIds))
            .ToList();
        return PagedResult<VerificationResponse>.Create(items, page, pageSize, total);
    }
}
