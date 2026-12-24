using System.Collections.Concurrent;
using Healthy.Staff.Application.Abstractions;

namespace Healthy.Staff.Infrastructure.Identity;

/// <summary>
/// Simulateur mémoire de <see cref="IProfessionalIdentityAdmin"/> (<c>Keycloak:Admin:Provider</c> = <c>Simulator</c>) : développement sans Keycloak et tests. Refusé en Production.
/// Un utilisateur est créé à la première écriture.
/// </summary>
public sealed class SimulatorProfessionalIdentityAdmin : IProfessionalIdentityAdmin
{
    private readonly ConcurrentDictionary<string, SimulatedIdentity> _users = new(StringComparer.Ordinal);

    /// <summary>État simulé d'un utilisateur, ou <see langword="null"/> s'il n'a jamais été écrit.</summary>
    public SimulatedIdentity? Get(string keycloakUserId) => _users.GetValueOrDefault(keycloakUserId);

    /// <inheritdoc />
    public Task SetProfessionalIdAsync(string keycloakUserId, Guid professionalId, CancellationToken cancellationToken = default)
    {
        _users.AddOrUpdate(keycloakUserId, _ => new SimulatedIdentity(professionalId, [], false), (_, current) => current with { ProfessionalId = professionalId });
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SetEstablishmentsAsync(string keycloakUserId, IReadOnlyList<IdentityEstablishment> establishments, CancellationToken cancellationToken = default)
    {
        _users.AddOrUpdate(keycloakUserId, _ => new SimulatedIdentity(null, establishments, false), (_, current) => current with { Establishments = establishments });
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SetMfaRequiredAsync(string keycloakUserId, bool required, CancellationToken cancellationToken = default)
    {
        _users.AddOrUpdate(
            keycloakUserId,
            _ => new SimulatedIdentity(null, [], required) { SessionLogouts = required ? 1 : 0 },
            (_, current) => current with { MfaRequired = required, SessionLogouts = current.SessionLogouts + (required && !current.MfaRequired ? 1 : 0) });
        return Task.CompletedTask;
    }
}

/// <summary>État simulé d'un utilisateur Keycloak.</summary>
/// <param name="ProfessionalId">Attribut <c>professional_id</c>.</param>
/// <param name="Establishments">Attribut <c>establishments</c>.</param>
/// <param name="MfaRequired">Rôle <c>mfa_required</c> attribué.</param>
public sealed record SimulatedIdentity(Guid? ProfessionalId, IReadOnlyList<IdentityEstablishment> Establishments, bool MfaRequired)
{
    /// <summary>Nombre de fermetures des sessions (passages de « non exigé » à « exigé »).</summary>
    public int SessionLogouts { get; init; }
}
