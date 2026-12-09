using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Compliance.Application.Commands.UploadVerificationDocument;

/// <summary>
/// Dépose un justificatif (D4, D5). Droits (POL-140) : justificatif de professionnel si <c>subjectId</c> est le professionnel connecté ;
/// justificatif d'établissement si <c>subjectId</c> est l'établissement actif et que l'utilisateur y est <c>establishment_admin</c> ; sinon <c>404</c>.
/// Le type est reconnu par la signature du contenu, la clé d'objet est aléatoire.
/// </summary>
public sealed class UploadVerificationDocumentCommandHandler(
    IAccessGuard guard,
    ICurrentUser user,
    IDocumentStore store,
    IVerificationDocumentRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork,
    ILogger<UploadVerificationDocumentCommandHandler> logger)
    : ICommandHandler<UploadVerificationDocumentCommand, Result<DocumentResponse>>
{
    public async Task<Result<DocumentResponse>> HandleAsync(UploadVerificationDocumentCommand command, CancellationToken cancellationToken)
    {
        var inScope = DocumentKinds.SubjectKindOf(command.Kind) == SubjectKinds.Establishment
            ? guard.IsActiveEstablishment(command.SubjectId).IsSuccess && user.ActiveEstablishmentRoles.Contains(DocumentAccess.EstablishmentAdminRole)
            : guard.IsSelfProfessional(command.SubjectId).IsSuccess;
        if (!inScope)
            return Result.Failure<DocumentResponse>(AccessGuardErrors.OutOfScope);

        if (command.Length > DocumentFileRules.MaxSizeBytes)
            return Result.Failure<DocumentResponse>(ComplianceErrors.FileTooLarge);

        var header = new byte[DocumentFileRules.SignatureLength];
        var read = 0;
        while (read < header.Length)
        {
            var count = await command.Content.ReadAsync(header.AsMemory(read), cancellationToken);
            if (count == 0)
                break;
            read += count;
        }

        if (command.Content.CanSeek)
            command.Content.Position = 0;
        else
            return Result.Failure<DocumentResponse>(Error.Internal("The document content must be seekable."));

        var contentType = DocumentFileRules.DetectContentType(header.AsSpan(0, read));
        if (contentType is null)
            return Result.Failure<DocumentResponse>(ComplianceErrors.UnsupportedFileType);

        var objectKey = $"documents/{Guid.NewGuid():N}";
        var created = VerificationDocument.Create(
            command.Kind, command.SubjectId, DocumentFileRules.SanitizeFileName(command.FileName), contentType, command.Length,
            objectKey, user.Subject ?? string.Empty);
        if (created.IsFailure)
            return Result.Failure<DocumentResponse>(created.Error);

        var document = created.Value;
        await store.PutAsync(objectKey, command.Content, contentType, cancellationToken);
        try
        {
            var added = await repository.AddAsync(document, cancellationToken);
            if (added.IsFailure)
                throw new InvalidOperationException($"Could not add the document: [{added.Error.Code}] {added.Error.Message}");

            await eventDispatcher.DispatchAsync(document.DomainEvents, cancellationToken);
            document.ClearDomainEvents();
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Aucune ligne ne référence l'objet : on le retire pour ne pas laisser de justificatif orphelin.
            await store.DeleteAsync(objectKey, CancellationToken.None);
            throw;
        }

        logger.LogInformation("Verification document added: DocumentId={DocumentId}, SubjectKind={SubjectKind}, Kind={Kind}", document.Id, document.SubjectKind, document.Kind);
        return Result.Success(DocumentResponse.From(document));
    }
}
