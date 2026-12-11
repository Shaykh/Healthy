using Asp.Versioning;
using Healthy.Compliance.Application.Commands.UploadVerificationDocument;
using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Queries.GetVerificationDocumentLink;
using Healthy.Compliance.Application.Queries.ListVerificationDocuments;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Compliance.Api.Controllers;

/// <summary>Justificatifs de vérification des professionnels et des établissements (dépôt, liste par dossier, lien de lecture temporaire).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
public sealed class DocumentsController : ControllerBase
{
    // Garde-fou du corps de requête (le fichier est tamponné) : bien au-delà des 10 Mo pour que le refus « trop volumineux » soit un 400 au code stable ;
    // un corps plus gros est refusé par le serveur (413).
    private const long RequestLimitBytes = 12L * 1024 * 1024;

    /// <summary>Liste les justificatifs d'un dossier (<c>listVerificationDocuments</c>).</summary>
    [HttpGet]
    [Authorize(Policy = Policies.ReadVerificationDocument)]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListVerificationDocumentsQuery, Result<IReadOnlyList<DocumentResponse>>> handler,
        [FromQuery] Guid subjectId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListVerificationDocumentsQuery(subjectId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Dépose un justificatif (<c>uploadVerificationDocument</c>) ; <c>Idempotency-Key</c> obligatoire.</summary>
    [HttpPost]
    [Idempotent]
    [Authorize(Policy = Policies.ProfessionalSelf)]
    [RequestSizeLimit(RequestLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimitBytes)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(DocumentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Upload(
        [FromServices] ICommandHandler<UploadVerificationDocumentCommand, Result<DocumentResponse>> handler,
        [FromForm] DocumentUploadForm form,
        CancellationToken cancellationToken)
    {
        if (form.File is null)
            return Error.Validation("compliance.file_required", "The file is required.").ToObjectResult();

        await using var content = form.File.OpenReadStream();
        var command = new UploadVerificationDocumentCommand(form.Kind ?? string.Empty, form.SubjectId, form.File.FileName, form.File.Length, content);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Obtient un lien de lecture de 5 minutes vers un justificatif (<c>getVerificationDocument</c>).</summary>
    [HttpGet("{documentId:guid}")]
    [Authorize(Policy = Policies.ReadVerificationDocument)]
    [ProducesResponseType(typeof(DocumentLinkResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLink(
        [FromServices] IQueryHandler<GetVerificationDocumentLinkQuery, Result<DocumentLinkResponse>> handler,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetVerificationDocumentLinkQuery(documentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}

/// <summary>Formulaire multipart du dépôt (contrat : <c>DocumentUpload</c>).</summary>
public sealed class DocumentUploadForm
{
    /// <summary>Fichier (PDF, JPEG ou PNG, 10 Mo au plus).</summary>
    public IFormFile? File { get; set; }

    /// <summary>Type de justificatif.</summary>
    public string? Kind { get; set; }

    /// <summary>Professionnel connecté ou établissement actif administré.</summary>
    public Guid SubjectId { get; set; }
}
