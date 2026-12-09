using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Compliance.Infrastructure.Persistence.Repositories;

/// <summary>Implémentation EF Core du repository des justificatifs ; l'écriture est validée par l'unité de travail.</summary>
public sealed class VerificationDocumentRepository(ComplianceDbContext context) : IVerificationDocumentRepository
{
    public async Task<Result<VerificationDocument>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var document = await context.VerificationDocuments.FirstOrDefaultAsync(d => d.Id == id && d.DeletedAt == null, cancellationToken);
        return document is null ? Result.Failure<VerificationDocument>(Error.NotFound("Document", id)) : Result.Success(document);
    }

    public async Task<Result<IReadOnlyList<VerificationDocument>>> ListBySubjectAsync(Guid subjectId, CancellationToken cancellationToken = default)
    {
        var documents = await context.VerificationDocuments
            .Where(d => d.SubjectId == subjectId && d.DeletedAt == null)
            .OrderByDescending(d => d.UploadedAt)
            .ToListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<VerificationDocument>>(documents);
    }

    public async Task<Result> AddAsync(VerificationDocument document, CancellationToken cancellationToken = default)
    {
        await context.VerificationDocuments.AddAsync(document, cancellationToken);
        return Result.Success();
    }
}
