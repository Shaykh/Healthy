using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Pagination;

namespace Healthy.Directory.Application.Abstractions;

/// <summary>
/// Lecture de la file des établissements en attente de vérification (D3). Implémentée sous le rôle de lecture « système » de Directory, réservé à la vue
/// <c>pending_establishment_verifications</c> : la file traverse les établissements, ce que la RLS interdit au rôle applicatif.
/// </summary>
public interface IPendingVerificationReader
{
    /// <summary>Page des établissements <c>pending_verification</c>, du plus ancien au plus récent.</summary>
    Task<PagedResult<VerificationResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}
