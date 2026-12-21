using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Staff.Infrastructure.Persistence.Repositories;

/// <summary>
/// Dépôt EF Core des appartenances (filtrées par l'établissement actif et la RLS) et de leurs liens transverses. Le lien est écrit dans la même transaction que
/// l'appartenance (<see cref="SyncLinkAsync"/>).
/// </summary>
public sealed class MembershipRepository(StaffDbContext context) : IMembershipRepository
{
    public Task<Membership?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Memberships.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<Membership?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        context.Memberships.FirstOrDefaultAsync(m => m.TokenHash == tokenHash, cancellationToken);

    public async Task<IReadOnlyList<Membership>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.Memberships.AsNoTracking().Where(m => m.Status != MembershipStatus.Revoked).OrderBy(m => m.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Membership>> FindOpenByEmailAsync(string normalisedEmail, CancellationToken cancellationToken = default) =>
        await context.Memberships.Where(m => m.Email == normalisedEmail && (m.Status == MembershipStatus.Invited || m.Status == MembershipStatus.Active)).ToListAsync(cancellationToken);

    public Task<Membership?> FindOpenByProfessionalAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        context.Memberships.FirstOrDefaultAsync(
            m => m.ProfessionalId == professionalId && (m.Status == MembershipStatus.Invited || m.Status == MembershipStatus.Active), cancellationToken);

    public async Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken = default) =>
        (await context.Memberships.AsNoTracking().Where(m => m.Status == MembershipStatus.Active).ToListAsync(cancellationToken)).Count(m => m.IsActiveAdmin);

    public async Task AddAsync(Membership membership, CancellationToken cancellationToken = default) =>
        await context.Memberships.AddAsync(membership, cancellationToken);

    public async Task SyncLinkAsync(Membership membership, CancellationToken cancellationToken = default)
    {
        var link = await context.MembershipLinks.FirstOrDefaultAsync(l => l.Id == membership.Id, cancellationToken);
        if (link is null)
            await context.MembershipLinks.AddAsync(MembershipLink.From(membership), cancellationToken);
        else
            link.Apply(membership);
    }

    public async Task<IReadOnlyList<Guid>> GetLinkedEstablishmentIdsAsync(CancellationToken cancellationToken = default) =>
        await context.MembershipLinks.AsNoTracking().Select(l => l.LinkedEstablishmentId).Distinct().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MembershipLink>> GetLinksAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        await context.MembershipLinks.AsNoTracking().Where(l => l.ProfessionalId == professionalId).OrderBy(l => l.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MembershipLink>> GetPendingPractitionerLinksAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        await context.MembershipLinks.AsNoTracking().Where(l => l.ProfessionalId == professionalId && l.PendingPractitionerGrant).ToListAsync(cancellationToken);
}
