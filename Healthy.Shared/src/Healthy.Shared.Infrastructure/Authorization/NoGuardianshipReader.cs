using Healthy.Shared.Application.Identity;

namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Implémentation par défaut de <see cref="IGuardianshipReader"/> : ne connaît aucune délégation (D9). Le service Patient la remplace à l'itération 13.
/// </summary>
public sealed class NoGuardianshipReader : IGuardianshipReader
{
    /// <inheritdoc />
    public Task<bool> IsGuardianAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    /// <inheritdoc />
    public Task<bool> IsLegalRepresentativeAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);
}
