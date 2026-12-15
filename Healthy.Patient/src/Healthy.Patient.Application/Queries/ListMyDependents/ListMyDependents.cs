using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.ListMyDependents;

/// <summary>Personnes à la charge du patient connecté (<c>listMyDependents</c>, POL-120, <c>self</c>).</summary>
public sealed record ListMyDependentsQuery : IQuery<Result<IReadOnlyList<PatientProfileResponse>>>;

/// <summary>Validateur de <see cref="ListMyDependentsQuery"/> (aucun paramètre).</summary>
public sealed class ListMyDependentsQueryValidator : AbstractValidator<ListMyDependentsQuery>;

/// <summary>Liste vide pour un patient sans profil ; chaque personne est lue comme personne à charge (<c>relationship</c>, <c>legalRepresentative</c> de l'appelant), sans couverture, avec la liste de ses responsables (<c>guardians</c>, EVO-13-001).</summary>
public sealed class ListMyDependentsQueryHandler(
    CurrentPatientResolver resolver,
    IPatientAccountRepository accounts,
    IEstablishmentContextAccessor contextAccessor) : IQueryHandler<ListMyDependentsQuery, Result<IReadOnlyList<PatientProfileResponse>>>
{
    public async Task<Result<IReadOnlyList<PatientProfileResponse>>> HandleAsync(ListMyDependentsQuery query, CancellationToken cancellationToken)
    {
        var caller = await resolver.ResolveAsync(cancellationToken);
        if (caller is null)
            return Result.Success<IReadOnlyList<PatientProfileResponse>>([]);

        var profiles = new List<PatientProfileResponse>();
        using (contextAccessor.Use(null, caller.Id))
        {
            foreach (var link in await accounts.GetDependenciesOfGuardianAsync(caller.Id, cancellationToken))
            {
                var dependent = await accounts.FindAsync(link.DependentPatientId, cancellationToken);
                if (dependent is null)
                    continue;

                // Un appel par personne (au plus quelques proches) : la fonction SQL ne répond qu'à un responsable de cette personne (EVO-13-001).
                var guardians = (await accounts.GetDependentGuardiansAsync(dependent.Id, cancellationToken))
                    .Select(g => new DependentGuardianDto(g.FirstName, g.LastName, g.LegalRepresentative, g.IsSelf))
                    .ToList();
                profiles.Add(dependent.ToProfile([], link, guardians));
            }
        }

        return Result.Success<IReadOnlyList<PatientProfileResponse>>(profiles);
    }
}
