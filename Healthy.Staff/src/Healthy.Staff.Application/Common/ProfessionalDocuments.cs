using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Common;

/// <summary>Lectures communes sur les projections d'un professionnel.</summary>
internal static class ProfessionalDocuments
{
    /// <summary>Indique si la profession exige une inscription à un Ordre (référentiel local, RG-010).</summary>
    public static async Task<bool> RequiresOrderRegistrationAsync(IProfessionalRepository repository, string profession, CancellationToken cancellationToken)
    {
        var entries = await repository.GetReferentialsAsync(ReferentialProjection.ProfessionsKind, [profession], cancellationToken);
        return entries.FirstOrDefault(e => e.Code == profession)?.RequiresOrderRegistration ?? false;
    }
}
