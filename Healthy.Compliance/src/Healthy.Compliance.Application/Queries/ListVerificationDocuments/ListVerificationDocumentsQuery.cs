using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.ListVerificationDocuments;

/// <summary>Requête de liste des justificatifs d'un dossier (<c>listVerificationDocuments</c>).</summary>
/// <param name="SubjectId">Professionnel ou établissement.</param>
public sealed record ListVerificationDocumentsQuery(Guid SubjectId) : IQuery<Result<IReadOnlyList<DocumentResponse>>>;
