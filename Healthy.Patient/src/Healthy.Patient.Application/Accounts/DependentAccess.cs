using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Accounts;

/// <summary>
/// Résolution commune des routes sur une personne à charge (<c>x-abac: self-or-guardian</c>, RG-004), <b>après</b> le contrôle <c>IAccessGuard.IsSelfOrGuardianAsync</c> fait par le
/// gestionnaire (règle 11.A.1 : seul un gestionnaire utilise <see cref="IAccessGuard"/>) : l'appelant doit avoir un profil et un lien explicite avec la personne (un patient qui passe son propre
/// identifiant n'est pas « à sa charge »). Toute ressource hors portée donne <c>404</c> ; un aidant qui tente une opération réservée au représentant légal reçoit <c>403</c>.
/// </summary>
public sealed class DependentAccess(
    CurrentPatientResolver resolver,
    IPatientAccountRepository accounts,
    IEstablishmentContextAccessor contextAccessor)
{
    /// <summary>Résultat d'un contrôle réussi.</summary>
    /// <param name="Caller">Patient appelant.</param>
    /// <param name="Dependent">Personne à charge.</param>
    /// <param name="Link">Lien de l'appelant avec la personne.</param>
    public sealed record Resolved(PatientAggregate Caller, PatientAggregate Dependent, Dependency Link);

    /// <summary>Contrôle l'accès de l'appelant à <paramref name="dependentId"/>.</summary>
    /// <param name="dependentId">Personne à charge visée.</param>
    /// <param name="requireLegalRepresentative">Vrai pour une opération réservée au représentant légal (modification, second responsable).</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    public async Task<Result<Resolved>> ResolveAsync(Guid dependentId, bool requireLegalRepresentative, CancellationToken cancellationToken)
    {
        var caller = await resolver.ResolveAsync(cancellationToken);
        if (caller is null)
            return Result.Failure<Resolved>(AccessGuardErrors.OutOfScope);

        Dependency? link;
        using (contextAccessor.Use(null, caller.Id))
            link = await accounts.FindDependencyAsync(caller.Id, dependentId, cancellationToken);

        var dependent = link is null ? null : await accounts.FindAsync(dependentId, cancellationToken);
        if (link is null || dependent is null)
            return Result.Failure<Resolved>(AccessGuardErrors.OutOfScope);

        if (requireLegalRepresentative && !link.LegalRepresentative)
            return Result.Failure<Resolved>(PatientErrors.LegalRepresentativeRequired);

        return Result.Success(new Resolved(caller, dependent, link));
    }
}
