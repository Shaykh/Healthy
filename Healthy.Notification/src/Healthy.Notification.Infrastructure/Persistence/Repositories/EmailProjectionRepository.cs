using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Notification.Infrastructure.Persistence.Repositories;

/// <summary>
/// Dépôt des projections d'e-mail. Les administrateurs d'établissement passent par le filtre global et la RLS : l'appelant positionne le contexte d'établissement.
/// </summary>
public sealed class EmailProjectionRepository(NotificationDbContext context) : IEmailProjectionRepository
{
    public Task<ProfessionalContact?> GetContactAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        context.ProfessionalContacts.FirstOrDefaultAsync(c => c.Id == professionalId, cancellationToken);

    public async Task AddContactAsync(ProfessionalContact contact, CancellationToken cancellationToken = default) =>
        await context.ProfessionalContacts.AddAsync(contact, cancellationToken);

    public Task<EstablishmentAdmin?> GetAdminAsync(Guid membershipId, CancellationToken cancellationToken = default) =>
        context.EstablishmentAdmins.FirstOrDefaultAsync(a => a.Id == membershipId, cancellationToken);

    public async Task AddAdminAsync(EstablishmentAdmin admin, CancellationToken cancellationToken = default) =>
        await context.EstablishmentAdmins.AddAsync(admin, cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetActiveAdminProfessionalIdsAsync(Guid establishmentId, CancellationToken cancellationToken = default) =>
        await context.EstablishmentAdmins
            .Where(a => a.EstablishmentId == establishmentId && a.IsActiveAdmin && a.ProfessionalId != null)
            .Select(a => a.ProfessionalId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
}
