using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.GetVerificationDocumentLink;

/// <summary>
/// Émet un lien de lecture de 5 minutes (POL-191, D4, D5). Portée : le professionnel propriétaire, l'administrateur de l'établissement actif
/// propriétaire, <c>verifier</c> et <c>platform_admin</c> ; sinon <c>404</c> (la ressource n'est pas révélée). La lecture par un rôle de plateforme
/// est écrite dans le journal d'audit <b>avant</b> l'émission du lien.
/// </summary>
public sealed class GetVerificationDocumentLinkQueryHandler(
    IAccessGuard guard,
    ICurrentUser user,
    IVerificationDocumentRepository repository,
    IDocumentStore store,
    IAdminAuditRepository audit,
    TimeProvider clock)
    : IQueryHandler<GetVerificationDocumentLinkQuery, Result<DocumentLinkResponse>>
{
    public async Task<Result<DocumentLinkResponse>> HandleAsync(GetVerificationDocumentLinkQuery query, CancellationToken cancellationToken)
    {
        var found = await repository.GetByIdAsync(query.DocumentId, cancellationToken);
        if (found.IsFailure)
            return Result.Failure<DocumentLinkResponse>(found.Error.Category == ErrorCategory.NotFound ? ComplianceErrors.DocumentNotFound(query.DocumentId) : found.Error);

        var document = found.Value;
        var platformRoles = DocumentAccess.PlatformReaderRolesOf(user);
        var owner = document.SubjectKind == SubjectKinds.Establishment
            ? guard.IsActiveEstablishment(document.SubjectId).IsSuccess && user.ActiveEstablishmentRoles.Contains(DocumentAccess.EstablishmentAdminRole)
            : guard.IsSelfProfessional(document.SubjectId).IsSuccess;
        if (platformRoles.Count == 0 && !owner)
            return Result.Failure<DocumentLinkResponse>(ComplianceErrors.DocumentNotFound(query.DocumentId));

        if (platformRoles.Count > 0 && !owner)
        {
            var written = await audit.AppendAsync(
                AdminAuditEntry.ForDocumentRead(user.Subject ?? string.Empty, platformRoles, "read-document", "document", document.Id.ToString(), clock.GetUtcNow().UtcDateTime),
                cancellationToken);
            if (written.IsFailure)
                return Result.Failure<DocumentLinkResponse>(written.Error);
        }

        var link = await store.GetReadUrlAsync(document.ObjectKey, IDocumentStore.ReadLinkLifetime, cancellationToken);
        return Result.Success(new DocumentLinkResponse { Url = link.Url, ExpiresAt = link.ExpiresAt });
    }
}
