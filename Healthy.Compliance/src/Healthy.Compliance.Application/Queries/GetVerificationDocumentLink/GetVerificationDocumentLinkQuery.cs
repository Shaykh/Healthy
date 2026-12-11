using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.GetVerificationDocumentLink;

/// <summary>Requête d'un lien de lecture temporaire vers un justificatif (<c>getVerificationDocument</c>).</summary>
/// <param name="DocumentId">Identifiant du justificatif.</param>
public sealed record GetVerificationDocumentLinkQuery(Guid DocumentId) : IQuery<Result<DocumentLinkResponse>>;
