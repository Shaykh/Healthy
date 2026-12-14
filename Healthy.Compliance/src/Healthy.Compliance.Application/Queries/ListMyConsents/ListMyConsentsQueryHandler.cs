using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.ListMyConsents;

/// <summary>
/// Liste l'historique des consentements du demandeur ou d'une personne à sa charge (POL-120, <c>self-or-guardian</c> : le représentant légal et l'aidant lisent ;
/// <c>404</c> hors portée) et calcule <c>consentsComplete</c> (RG-009 : consentements requis actifs pour la version en vigueur).
/// </summary>
public sealed class ListMyConsentsQueryHandler(
    IAccessGuard guard,
    ICurrentUser user,
    IConsentRepository repository,
    IConsentCatalog catalog)
    : IQueryHandler<ListMyConsentsQuery, Result<ConsentsResponse>>
{
    public async Task<Result<ConsentsResponse>> HandleAsync(ListMyConsentsQuery query, CancellationToken cancellationToken)
    {
        var patientId = query.PatientId ?? user.PatientId;
        if (patientId is null)
            return Result.Failure<ConsentsResponse>(AccessGuardErrors.OutOfScope);

        var scope = await guard.IsSelfOrGuardianAsync(patientId.Value, cancellationToken);
        if (scope.IsFailure)
            return Result.Failure<ConsentsResponse>(scope.Error);

        var consents = await repository.ListByPatientAsync(patientId.Value, cancellationToken);
        var complete = catalog.Current.Where(c => c.Required).Select(c => c.Kind).Distinct().All(kind =>
            consents.Any(c => c.Kind == kind && c.IsActive && c.Version == catalog.VersionOf(kind)));
        // Sans texte requis configuré, personne n'est « complet » : un état de configuration vide ne doit pas ouvrir la réservation.
        complete &= catalog.Current.Any(c => c.Required);

        return Result.Success(new ConsentsResponse(patientId.Value, complete, consents.Select(ConsentResponse.From).ToList()));
    }
}
