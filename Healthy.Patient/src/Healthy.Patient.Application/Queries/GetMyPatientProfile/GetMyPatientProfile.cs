using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.GetMyPatientProfile;

/// <summary>Profil du patient connecté (<c>getMyPatientProfile</c>, POL-120, <c>self</c>).</summary>
public sealed record GetMyPatientProfileQuery : IQuery<Result<PatientProfileResponse>>;

/// <summary>Validateur de <see cref="GetMyPatientProfileQuery"/> (aucun paramètre).</summary>
public sealed class GetMyPatientProfileQueryValidator : AbstractValidator<GetMyPatientProfileQuery>;

/// <summary><c>404</c> <c>patient.profile_not_found</c> tant que le profil n'est pas créé ; couvertures lues sous le contexte du patient (RLS).</summary>
public sealed class GetMyPatientProfileQueryHandler(
    CurrentPatientResolver resolver,
    IPatientAccountRepository accounts,
    IEstablishmentContextAccessor contextAccessor) : IQueryHandler<GetMyPatientProfileQuery, Result<PatientProfileResponse>>
{
    public async Task<Result<PatientProfileResponse>> HandleAsync(GetMyPatientProfileQuery query, CancellationToken cancellationToken)
    {
        var patient = await resolver.ResolveAsync(cancellationToken);
        if (patient is null)
            return Result.Failure<PatientProfileResponse>(PatientErrors.ProfileNotFound);

        using (contextAccessor.Use(null, patient.Id))
            return Result.Success(patient.ToProfile(await accounts.GetCoveragesAsync(patient.Id, cancellationToken)));
    }
}
