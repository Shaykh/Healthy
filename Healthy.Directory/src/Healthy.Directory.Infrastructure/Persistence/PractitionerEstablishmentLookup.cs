using Healthy.Directory.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Directory.Infrastructure.Persistence;

/// <summary>Établissements d'un professionnel par la vue <c>practitioner_establishments</c> (contexte système, D3) : identifiants seulement.</summary>
internal sealed class PractitionerEstablishmentLookup(DirectorySystemDbContext context) : IPractitionerEstablishmentLookup
{
    public async Task<IReadOnlyList<Guid>> GetEstablishmentIdsAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        await context.PractitionerEstablishments
            .Where(r => r.ProfessionalId == professionalId)
            .Select(r => r.Id)
            .Distinct()
            .ToListAsync(cancellationToken);
}
