using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.GetMyProfessionalProfile;

/// <summary>Lit le profil du professionnel connecté ; <c>404</c> tant qu'aucun profil n'a été créé (<c>updateMyProfessionalProfile</c>).</summary>
public sealed class GetMyProfessionalProfileQueryHandler(IProfessionalRepository professionals, ICurrentUser user) : IQueryHandler<GetMyProfessionalProfileQuery, Result<ProfessionalResponse>>
{
    public async Task<Result<ProfessionalResponse>> HandleAsync(GetMyProfessionalProfileQuery query, CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated || user.Subject is null)
            return Result.Failure<ProfessionalResponse>(Error.Unauthenticated("An authenticated professional is required."));

        var professional = await professionals.GetByKeycloakUserIdAsync(user.Subject, cancellationToken);
        if (professional is null)
            return Result.Failure<ProfessionalResponse>(StaffErrors.ProfessionalNotFound(user.Subject));

        return Result.Success(professional.ToResponse(await professionals.GetDocumentsAsync(professional.Id, cancellationToken)));
    }
}
