using Healthy.Compliance.Domain.Entities;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Domain.Repositories;

/// <summary>Accès aux justificatifs de vérification.</summary>
public interface IVerificationDocumentRepository
{
    /// <summary>Obtient un justificatif par son identifiant (<c>NotFound</c> s'il n'existe pas).</summary>
    Task<Result<VerificationDocument>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Liste les justificatifs d'un dossier, du plus récent au plus ancien.</summary>
    Task<Result<IReadOnlyList<VerificationDocument>>> ListBySubjectAsync(Guid subjectId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un justificatif ; la validation de la transaction est faite par l'unité de travail.</summary>
    Task<Result> AddAsync(VerificationDocument document, CancellationToken cancellationToken = default);
}
