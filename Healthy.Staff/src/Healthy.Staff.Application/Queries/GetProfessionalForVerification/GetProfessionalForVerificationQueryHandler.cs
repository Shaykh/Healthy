using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.GetProfessionalForVerification;

/// <summary>Profil et références des justificatifs d'un professionnel ; le contenu des justificatifs se lit chez Compliance (lien de 5 minutes, lecture journalisée).</summary>
public sealed class GetProfessionalForVerificationQueryHandler(IProfessionalRepository professionals) : IQueryHandler<GetProfessionalForVerificationQuery, Result<ProfessionalResponse>>
{
    public async Task<Result<ProfessionalResponse>> HandleAsync(GetProfessionalForVerificationQuery query, CancellationToken cancellationToken)
    {
        var professional = await professionals.GetAsync(query.ProfessionalId, cancellationToken);
        if (professional is null)
            return Result.Failure<ProfessionalResponse>(StaffErrors.ProfessionalNotFound(query.ProfessionalId));

        return Result.Success(professional.ToResponse(await professionals.GetDocumentsAsync(professional.Id, cancellationToken)));
    }
}
