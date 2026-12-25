using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Persistence.Repositories;

/// <summary>Implémentation EF Core de <see cref="IPatientAccountRepository"/> (D6).</summary>
public sealed class PatientAccountRepository(PatientDbContext context, IPatientRepository patients) : IPatientAccountRepository
{
    /// <inheritdoc />
    public Task<PatientAggregate?> FindAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        context.Patients.FirstOrDefaultAsync(p => p.Id == patientId, cancellationToken);

    /// <inheritdoc />
    public Task<PatientAggregate?> FindByKeycloakUserIdAsync(string keycloakUserId, CancellationToken cancellationToken = default) =>
        context.Patients.FirstOrDefaultAsync(p => p.KeycloakUserId == keycloakUserId, cancellationToken);

    /// <inheritdoc />
    public async Task<Guid?> FindActiveAccountIdByPhoneAsync(string phone, CancellationToken cancellationToken = default)
    {
        // Fonction SECURITY DEFINER : l'appelant ne lit pas la fiche d'un autre compte (RLS de Patients), il n'obtient que l'identifiant d'un compte actif.
        var found = await context.Database
            .SqlQuery<Guid?>($"SELECT patient_find_active_account_by_phone({phone}) AS \"Value\"")
            .ToListAsync(cancellationToken);
        return found.SingleOrDefault();
    }

    /// <inheritdoc />
    public async Task<bool> IsPhoneUsedByAnotherActiveAccountAsync(string phone, Guid exceptPatientId, CancellationToken cancellationToken = default) =>
        await FindActiveAccountIdByPhoneAsync(phone, cancellationToken) is { } id && id != exceptPatientId;

    public async Task<IReadOnlyList<Guid>> ListNotDeletedIdsAsync(CancellationToken cancellationToken = default) =>
        await context.Patients.Where(p => p.Status != PatientStatus.Deleted).OrderBy(p => p.Id).Select(p => p.Id).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<string> NextPatientNumberAsync(int year, CancellationToken cancellationToken = default)
    {
        var next = await patients.GetNextPatientNumberInYearAsync(year, cancellationToken);
        if (next.IsFailure)
            throw new InvalidOperationException($"The next patient number could not be allocated: {next.Error.Message}");

        return $"PAT-{year}-{next.Value:D5}";
    }

    /// <inheritdoc />
    public async Task AddAsync(PatientAggregate patient, CancellationToken cancellationToken = default) =>
        await context.Patients.AddAsync(patient, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Coverage>> GetCoveragesAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        await context.Coverages.Where(c => c.PatientId == patientId).OrderBy(c => c.Kind).ThenBy(c => c.Number).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task ReplaceCoveragesAsync(Guid patientId, IReadOnlyList<Coverage> coverages, CancellationToken cancellationToken = default)
    {
        var existing = await context.Coverages.Where(c => c.PatientId == patientId).ToListAsync(cancellationToken);
        context.Coverages.RemoveRange(existing);
        await context.Coverages.AddRangeAsync(coverages, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Dependency>> GetDependenciesOfGuardianAsync(Guid guardianPatientId, CancellationToken cancellationToken = default) =>
        await context.Dependencies.Where(d => d.GuardianPatientId == guardianPatientId).OrderBy(d => d.CreatedAt).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Dependency>> GetGuardiansOfAsync(Guid dependentPatientId, CancellationToken cancellationToken = default) =>
        await context.Dependencies.Where(d => d.DependentPatientId == dependentPatientId).OrderBy(d => d.CreatedAt).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<DependentGuardianView>> GetDependentGuardiansAsync(Guid dependentPatientId, CancellationToken cancellationToken = default)
    {
        // Fonction SECURITY DEFINER (EVO-13-001) : la RLS de Patients cache les fiches des autres responsables ; la fonction ne répond qu'à un responsable de cette personne.
        var rows = await context.Database
            .SqlQuery<GuardianRow>($"SELECT first_name AS \"FirstName\", last_name AS \"LastName\", legal_representative AS \"LegalRepresentative\", is_self AS \"IsSelf\" FROM patient_dependent_guardians({dependentPatientId})")
            .ToListAsync(cancellationToken);
        return rows.Select(r => new DependentGuardianView(r.FirstName, r.LastName, r.LegalRepresentative, r.IsSelf)).ToList();
    }

    private sealed class GuardianRow
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public bool LegalRepresentative { get; set; }
        public bool IsSelf { get; set; }
    }

    /// <inheritdoc />
    public Task<Dependency?> FindDependencyAsync(Guid guardianPatientId, Guid dependentPatientId, CancellationToken cancellationToken = default) =>
        context.Dependencies.FirstOrDefaultAsync(d => d.GuardianPatientId == guardianPatientId && d.DependentPatientId == dependentPatientId, cancellationToken);

    /// <inheritdoc />
    public async Task AddDependencyAsync(Dependency dependency, CancellationToken cancellationToken = default) =>
        await context.Dependencies.AddAsync(dependency, cancellationToken);

    /// <inheritdoc />
    public void RemoveDependency(Dependency dependency) => context.Dependencies.Remove(dependency);

    /// <inheritdoc />
    public async Task<bool> IsSoleLegalRepresentativeOfAnyDependentAsync(Guid guardianPatientId, CancellationToken cancellationToken = default)
    {
        var dependentIds = await context.Dependencies
            .Where(d => d.GuardianPatientId == guardianPatientId && d.LegalRepresentative)
            .Select(d => d.DependentPatientId)
            .ToListAsync(cancellationToken);

        foreach (var dependentId in dependentIds)
        {
            var others = await context.Dependencies
                .Where(o => o.DependentPatientId == dependentId && o.GuardianPatientId != guardianPatientId && o.LegalRepresentative)
                .Select(o => o.GuardianPatientId)
                .ToListAsync(cancellationToken);

            // Un autre représentant légal en attente de suppression ne compte pas (REV-13-007).
            var usable = false;
            foreach (var otherId in others)
            {
                if (!await IsCoGuardianPendingDeletionAsync(otherId, cancellationToken))
                {
                    usable = true;
                    break;
                }
            }

            if (!usable)
                return true;
        }

        return false;
    }

    /// <inheritdoc />
    public async Task<Guid?> FindGuardianCandidateIdByPhoneAsync(string phone, CancellationToken cancellationToken = default)
    {
        var found = await context.Database
            .SqlQuery<Guid?>($"SELECT patient_find_guardian_candidate_by_phone({phone}) AS \"Value\"")
            .ToListAsync(cancellationToken);
        return found.SingleOrDefault();
    }

    /// <inheritdoc />
    public async Task<bool> IsCoGuardianPendingDeletionAsync(Guid guardianPatientId, CancellationToken cancellationToken = default)
    {
        var found = await context.Database
            .SqlQuery<bool>($"SELECT patient_is_co_guardian_pending_deletion({guardianPatientId}) AS \"Value\"")
            .ToListAsync(cancellationToken);
        return found.SingleOrDefault();
    }

    /// <inheritdoc />
    public Task<DeletionRequest?> FindOpenDeletionRequestAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        context.DeletionRequests.FirstOrDefaultAsync(r => r.PatientId == patientId && r.CancelledAt == null && r.ExecutedAt == null, cancellationToken);

    /// <inheritdoc />
    public Task<DeletionRequest?> FindExecutedDeletionRequestAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        context.DeletionRequests.Where(r => r.PatientId == patientId && r.ExecutedAt != null).OrderByDescending(r => r.ExecutedAt).FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task AddDeletionRequestAsync(DeletionRequest request, CancellationToken cancellationToken = default) =>
        await context.DeletionRequests.AddAsync(request, cancellationToken);
}
