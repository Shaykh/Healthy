using System.Collections.Concurrent;
using Healthy.Patient.Application.Abstractions;

namespace Healthy.Patient.Infrastructure.Identity;

/// <summary>
/// Simulateur mémoire de <see cref="IPatientIdentityAdmin"/> (<c>Keycloak:Admin:Provider</c> = <c>Simulator</c>) : développement sans Keycloak et tests. Refusé en Production.
/// Un utilisateur est créé à la première écriture ; supprimer un utilisateur absent est sans effet.
/// </summary>
public sealed class SimulatorPatientIdentityAdmin : IPatientIdentityAdmin
{
    private readonly ConcurrentDictionary<string, SimulatedPatientIdentity> _users = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _logouts = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _deleted = new(StringComparer.Ordinal);

    /// <summary>État simulé d'un utilisateur, ou <see langword="null"/> s'il n'a jamais été écrit ou a été supprimé.</summary>
    public SimulatedPatientIdentity? Get(string keycloakUserId) => _users.GetValueOrDefault(keycloakUserId);

    /// <summary>Nombre de fermetures de sessions demandées pour l'utilisateur.</summary>
    public int LogoutCount(string keycloakUserId) => _logouts.GetValueOrDefault(keycloakUserId);

    /// <summary>Indique si l'utilisateur a été supprimé.</summary>
    public bool IsDeleted(string keycloakUserId) => _deleted.ContainsKey(keycloakUserId);

    /// <inheritdoc />
    public Task SetPatientIdAsync(string keycloakUserId, Guid patientId, CancellationToken cancellationToken = default)
    {
        _users.AddOrUpdate(keycloakUserId, _ => new SimulatedPatientIdentity(patientId, null), (_, current) => current with { PatientId = patientId });
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ChangePhoneAsync(string keycloakUserId, string newPhone, CancellationToken cancellationToken = default)
    {
        _users.AddOrUpdate(keycloakUserId, _ => new SimulatedPatientIdentity(null, newPhone), (_, current) => current with { Phone = newPhone });
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task LogoutAllSessionsAsync(string keycloakUserId, CancellationToken cancellationToken = default)
    {
        _logouts.AddOrUpdate(keycloakUserId, 1, (_, count) => count + 1);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteUserAsync(string keycloakUserId, CancellationToken cancellationToken = default)
    {
        _users.TryRemove(keycloakUserId, out _);
        _deleted[keycloakUserId] = true;
        return Task.CompletedTask;
    }
}

/// <summary>État simulé d'un utilisateur Keycloak du realm des patients.</summary>
/// <param name="PatientId">Attribut <c>patient_id</c>.</param>
/// <param name="Phone">Nom d'utilisateur et attribut <c>phone_number</c>.</param>
public sealed record SimulatedPatientIdentity(Guid? PatientId, string? Phone);
