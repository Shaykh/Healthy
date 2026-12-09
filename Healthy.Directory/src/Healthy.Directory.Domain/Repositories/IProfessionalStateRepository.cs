namespace Healthy.Directory.Domain.Repositories;

/// <summary>Accès à l'état de vérification des professionnels (table transverse).</summary>
public interface IProfessionalStateRepository
{
    /// <summary>État du professionnel, ou <see langword="null"/>.</summary>
    Task<ProfessionalState?> GetAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute l'état d'un professionnel.</summary>
    Task AddAsync(ProfessionalState state, CancellationToken cancellationToken = default);
}
