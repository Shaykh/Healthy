using Healthy.Shared.Application.Identity;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Guardianships;

/// <summary>Lit les délégations dans la projection <c>guardianships</c> du service (D5) ; un lien retiré n'est plus une délégation.</summary>
/// <typeparam name="TContext">Contexte EF Core du service.</typeparam>
public sealed class EfGuardianshipReader<TContext>(TContext context) : IGuardianshipReader where TContext : DbContext, IGuardianshipsDbContext
{
    /// <inheritdoc />
    public Task<bool> IsGuardianAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default) =>
        context.Guardianships.AsNoTracking().AnyAsync(
            g => g.GuardianPatientId == guardianPatientId && g.DependentPatientId == patientId && g.RemovedAt == null, cancellationToken);

    /// <inheritdoc />
    public Task<bool> IsLegalRepresentativeAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default) =>
        context.Guardianships.AsNoTracking().AnyAsync(
            g => g.GuardianPatientId == guardianPatientId && g.DependentPatientId == patientId && g.RemovedAt == null
                 && g.GuardianKind == GuardianshipEntry.LegalRepresentative, cancellationToken);
}
