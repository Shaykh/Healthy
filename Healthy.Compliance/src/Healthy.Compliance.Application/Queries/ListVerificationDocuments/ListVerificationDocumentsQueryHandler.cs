using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.ListVerificationDocuments;

/// <summary>
/// Liste les justificatifs d'un dossier (POL-191). Portée : le professionnel concerné, l'administrateur de l'établissement actif, <c>verifier</c> et
/// <c>platform_admin</c> ; sinon <c>404</c>. Une lecture par un rôle de plateforme est écrite dans le journal d'audit avant la réponse (échec = pas de réponse).
/// </summary>
public sealed class ListVerificationDocumentsQueryHandler(
    IAccessGuard guard,
    ICurrentUser user,
    IVerificationDocumentRepository repository,
    IAdminAuditRepository audit,
    TimeProvider clock)
    : IQueryHandler<ListVerificationDocumentsQuery, Result<IReadOnlyList<DocumentResponse>>>
{
    public async Task<Result<IReadOnlyList<DocumentResponse>>> HandleAsync(ListVerificationDocumentsQuery query, CancellationToken cancellationToken)
    {
        var platformRoles = DocumentAccess.PlatformReaderRolesOf(user);
        var owner = guard.IsSelfProfessional(query.SubjectId).IsSuccess
            || (guard.IsActiveEstablishment(query.SubjectId).IsSuccess && user.ActiveEstablishmentRoles.Contains(DocumentAccess.EstablishmentAdminRole));
        if (platformRoles.Count == 0 && !owner)
            return Result.Failure<IReadOnlyList<DocumentResponse>>(AccessGuardErrors.OutOfScope);

        var documents = await repository.ListBySubjectAsync(query.SubjectId, cancellationToken);
        if (documents.IsFailure)
            return Result.Failure<IReadOnlyList<DocumentResponse>>(documents.Error);

        if (platformRoles.Count > 0 && !owner)
        {
            var kind = documents.Value.Count > 0 ? documents.Value[0].SubjectKind : "unknown";
            var written = await audit.AppendAsync(
                AdminAuditEntry.ForDocumentRead(user.Subject ?? string.Empty, platformRoles, "read-documents", kind, query.SubjectId.ToString(), clock.GetUtcNow().UtcDateTime),
                cancellationToken);
            if (written.IsFailure)
                return Result.Failure<IReadOnlyList<DocumentResponse>>(written.Error);
        }

        return Result.Success<IReadOnlyList<DocumentResponse>>(documents.Value.Select(DocumentResponse.From).ToList());
    }
}
