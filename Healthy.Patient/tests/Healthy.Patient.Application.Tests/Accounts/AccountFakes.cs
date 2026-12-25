using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents;
using Moq;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Tests.Accounts;

/// <summary>Dépôt mémoire du compte patient : mêmes règles de recherche que l'implémentation EF, sans RLS (couverte par les tests d'intégration).</summary>
public sealed class InMemoryAccountRepository : IPatientAccountRepository
{
    private int _numbers;

    public List<PatientAggregate> Patients { get; } = [];
    public List<Coverage> Coverages { get; } = [];
    public List<Dependency> Dependencies { get; } = [];
    public List<DeletionRequest> Requests { get; } = [];

    public Task<PatientAggregate?> FindAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Patients.FirstOrDefault(p => p.Id == patientId));

    public Task<PatientAggregate?> FindByKeycloakUserIdAsync(string keycloakUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Patients.FirstOrDefault(p => p.KeycloakUserId == keycloakUserId));

    public Task<Guid?> FindActiveAccountIdByPhoneAsync(string phone, CancellationToken cancellationToken = default) =>
        Task.FromResult<Guid?>(Patients.FirstOrDefault(p => p.PhoneNumber == phone && p.KeycloakUserId != null && p.Status != PatientStatus.Deleted)?.Id);

    public Task<Guid?> FindGuardianCandidateIdByPhoneAsync(string phone, CancellationToken cancellationToken = default) =>
        Task.FromResult<Guid?>(Patients.FirstOrDefault(p => p.PhoneNumber == phone && p.KeycloakUserId != null && p.Status == PatientStatus.Active)?.Id);

    public Task<bool> IsCoGuardianPendingDeletionAsync(Guid guardianPatientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Patients.Any(p => p.Id == guardianPatientId && p.Status == PatientStatus.DeletionPending));

    public Task<bool> IsPhoneUsedByAnotherActiveAccountAsync(string phone, Guid exceptPatientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Patients.Any(p => p.PhoneNumber == phone && p.Id != exceptPatientId && p.KeycloakUserId != null && p.Status != PatientStatus.Deleted));

    public Task<string> NextPatientNumberAsync(int year, CancellationToken cancellationToken = default) =>
        Task.FromResult($"PAT-{year}-{++_numbers:D5}");

    public Task<IReadOnlyList<Guid>> ListNotDeletedIdsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(Patients.Where(p => p.Status != PatientStatus.Deleted).Select(p => p.Id).ToList());

    public Task AddAsync(PatientAggregate patient, CancellationToken cancellationToken = default)
    {
        Patients.Add(patient);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Coverage>> GetCoveragesAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Coverage>>(Coverages.Where(c => c.PatientId == patientId).ToList());

    public Task ReplaceCoveragesAsync(Guid patientId, IReadOnlyList<Coverage> coverages, CancellationToken cancellationToken = default)
    {
        Coverages.RemoveAll(c => c.PatientId == patientId);
        Coverages.AddRange(coverages);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Dependency>> GetDependenciesOfGuardianAsync(Guid guardianPatientId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Dependency>>(Dependencies.Where(d => d.GuardianPatientId == guardianPatientId).ToList());

    public Task<IReadOnlyList<Dependency>> GetGuardiansOfAsync(Guid dependentPatientId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Dependency>>(Dependencies.Where(d => d.DependentPatientId == dependentPatientId).ToList());

    /// <summary>Patient appelant simulé (équivalent de <c>app.patient_id</c>), posé par <see cref="AccountWorld.SignIn"/>.</summary>
    public Guid? CallerId { get; set; }

    public Task<IReadOnlyList<DependentGuardianView>> GetDependentGuardiansAsync(Guid dependentPatientId, CancellationToken cancellationToken = default)
    {
        // Même règle que la fonction SQL : rien si l'appelant n'est pas responsable ; les comptes supprimés sont écartés.
        var links = Dependencies.Where(d => d.DependentPatientId == dependentPatientId).ToList();
        if (CallerId is not { } caller || links.All(l => l.GuardianPatientId != caller))
            return Task.FromResult<IReadOnlyList<DependentGuardianView>>([]);

        var views = links
            .Select(l => (Link: l, Patient: Patients.FirstOrDefault(p => p.Id == l.GuardianPatientId)))
            .Where(x => x.Patient is not null && x.Patient.Status != PatientStatus.Deleted)
            .Select(x => new DependentGuardianView(x.Patient!.FirstName, x.Patient.LastName, x.Link.LegalRepresentative, x.Link.GuardianPatientId == caller))
            .ToList();
        return Task.FromResult<IReadOnlyList<DependentGuardianView>>(views);
    }

    public Task<Dependency?> FindDependencyAsync(Guid guardianPatientId, Guid dependentPatientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Dependencies.FirstOrDefault(d => d.GuardianPatientId == guardianPatientId && d.DependentPatientId == dependentPatientId));

    public Task AddDependencyAsync(Dependency dependency, CancellationToken cancellationToken = default)
    {
        Dependencies.Add(dependency);
        return Task.CompletedTask;
    }

    public void RemoveDependency(Dependency dependency) => Dependencies.Remove(dependency);

    public Task<bool> IsSoleLegalRepresentativeOfAnyDependentAsync(Guid guardianPatientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Dependencies
            .Where(d => d.GuardianPatientId == guardianPatientId && d.LegalRepresentative)
            .Any(d => !Dependencies.Any(o => o.DependentPatientId == d.DependentPatientId && o.GuardianPatientId != guardianPatientId && o.LegalRepresentative
                && Patients.Any(p => p.Id == o.GuardianPatientId && p.Status != PatientStatus.DeletionPending))));

    public Task<DeletionRequest?> FindOpenDeletionRequestAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Requests.FirstOrDefault(r => r.PatientId == patientId && r.CancelledAt == null && r.ExecutedAt == null));

    public Task<DeletionRequest?> FindExecutedDeletionRequestAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Requests.FirstOrDefault(r => r.PatientId == patientId && r.ExecutedAt != null));

    public Task AddDeletionRequestAsync(DeletionRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        return Task.CompletedTask;
    }
}

/// <summary>Outbox qui enregistre les événements écrits (routing key, événement).</summary>
public sealed class RecordingOutbox : IOutboxWriter
{
    public List<(string RoutingKey, IntegrationEvent Event)> Events { get; } = [];

    public Task EnqueueAsync<TEvent>(string routingKey, TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IntegrationEvent
    {
        Events.Add((routingKey, integrationEvent));
        return Task.CompletedTask;
    }

    public T Single<T>(string routingKey) where T : IntegrationEvent =>
        (T)Events.Single(e => e.RoutingKey == routingKey).Event;

    public IEnumerable<string> Keys => Events.Select(e => e.RoutingKey);
}

/// <summary>Unité de travail factice.</summary>
public sealed class NoopUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Saves++;
        return Task.CompletedTask;
    }
}

/// <summary>Horloge réglable.</summary>
public sealed class FixedTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Accesseur de contexte qui note les patients sous lesquels le traitement s'est exécuté.</summary>
public sealed class RecordingContextAccessor : IEstablishmentContextAccessor
{
    public List<Guid?> PatientContexts { get; } = [];

    public IDisposable Use(Guid? establishmentId, Guid? patientId = null)
    {
        PatientContexts.Add(patientId);
        return new Noop();
    }

    private sealed class Noop : IDisposable
    {
        public void Dispose()
        {
        }
    }
}

/// <summary>Utilisateur de test et garde ABAC fondée sur le dépôt mémoire (même règle que <c>AccessGuard</c> avec le lecteur de délégations de Patient).</summary>
public sealed class AccountWorld
{
    public static readonly DateTimeOffset Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
    public const string Phone = "+2250700000001";

    public InMemoryAccountRepository Repository { get; } = new();
    public RecordingOutbox Outbox { get; } = new();
    public NoopUnitOfWork UnitOfWork { get; } = new();
    public FixedTime Time { get; } = new(Now);
    public RecordingContextAccessor Context { get; } = new();
    public RecordingSystemAccess SystemAccess { get; } = new();
    public Mock<ICurrentUser> User { get; } = new();
    public Mock<IAccessGuard> Guard { get; } = new();

    public AccountWorld()
    {
        Guard.Setup(g => g.IsSelfOrGuardianAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid patientId, CancellationToken _) =>
            {
                var own = User.Object.PatientId;
                var allowed = own is { } id && (id == patientId || Repository.Dependencies.Any(d => d.GuardianPatientId == id && d.DependentPatientId == patientId));
                return Task.FromResult(allowed ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope));
            });
    }

    /// <summary>Connecte un patient (sujet et, si le profil existe, claim <c>patient_id</c>).</summary>
    public void SignIn(string subject, Guid? patientId = null, params string[] platformRoles)
    {
        User.SetupGet(u => u.IsAuthenticated).Returns(true);
        User.SetupGet(u => u.Subject).Returns(subject);
        User.SetupGet(u => u.PatientId).Returns(patientId);
        Repository.CallerId = patientId;
        User.SetupGet(u => u.PlatformRoles).Returns(platformRoles.ToHashSet());
    }

    /// <summary>Crée directement un patient titulaire de compte.</summary>
    public PatientAggregate AddAccount(string subject, string phone, DateOnly? birth = null, string? gender = "female")
    {
        var created = PatientAggregate.Register(
            subject, phone, new Domain.Aggregates.PatientDetails("Awa", "Kone", birth ?? new DateOnly(1990, 5, 12), gender),
            $"PAT-2026-{Repository.Patients.Count + 100:D5}", DateOnly.FromDateTime(Now.UtcDateTime), Now.UtcDateTime).Value;
        Repository.Patients.Add(created);
        return created;
    }
}

/// <summary>Portée système de test : note les motifs ouverts et indique s'ils étaient encore ouverts à l'appel du dépôt (<see cref="IsActive"/>).</summary>
public sealed class RecordingSystemAccess : Healthy.Patient.Application.Abstractions.IPatientSystemAccess
{
    private int _depth;

    public List<Healthy.Patient.Application.Abstractions.PatientSystemReason> Opened { get; } = [];

    public bool IsActive => _depth > 0;

    public IDisposable Begin(Healthy.Patient.Application.Abstractions.PatientSystemReason reason)
    {
        Opened.Add(reason);
        _depth++;
        return new Scope(this);
    }

    private sealed class Scope(RecordingSystemAccess owner) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            owner._depth--;
        }
    }
}
