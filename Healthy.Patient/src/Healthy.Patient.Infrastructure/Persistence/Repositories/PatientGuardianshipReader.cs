using Healthy.Shared.Application.Identity;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Patient.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implémentation de <see cref="IGuardianshipReader"/> par Patient, sur sa table <c>Dependencies</c> (D5). Remplace <c>NoGuardianshipReader</c>. Lue sous le contexte du responsable
/// (RLS : il voit ses propres liens).
/// </summary>
public sealed class PatientGuardianshipReader(PatientDbContext context) : IGuardianshipReader
{
    /// <inheritdoc />
    public Task<bool> IsGuardianAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default) =>
        context.Dependencies.AnyAsync(d => d.GuardianPatientId == guardianPatientId && d.DependentPatientId == patientId, cancellationToken);

    /// <inheritdoc />
    public Task<bool> IsLegalRepresentativeAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default) =>
        context.Dependencies.AnyAsync(
            d => d.GuardianPatientId == guardianPatientId && d.DependentPatientId == patientId && d.LegalRepresentative, cancellationToken);
}
