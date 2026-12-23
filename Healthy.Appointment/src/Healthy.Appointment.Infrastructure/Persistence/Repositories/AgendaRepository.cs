using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence.Repositories;

/// <summary>Implémentation EF Core de <see cref="IAgendaRepository"/> : le filtre global et la RLS bornent chaque lecture à l'établissement actif.</summary>
public sealed class AgendaRepository(AppointmentDbContext context) : IAgendaRepository
{
    /// <inheritdoc />
    public Task<AvailabilityRule?> GetRuleAsync(Guid ruleId, CancellationToken cancellationToken = default) =>
        context.AvailabilityRules.FirstOrDefaultAsync(r => r.Id == ruleId, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AvailabilityRule>> ListRulesAsync(IReadOnlyCollection<Guid>? professionalIds, Guid? siteId, CancellationToken cancellationToken = default)
    {
        var query = context.AvailabilityRules.AsQueryable();
        if (professionalIds is not null)
            query = query.Where(r => professionalIds.Contains(r.ProfessionalId));
        if (siteId is { } site)
            query = query.Where(r => r.SiteId == site);

        return await query.OrderBy(r => r.ProfessionalId).ThenBy(r => r.Weekday).ThenBy(r => r.StartTime).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddRuleAsync(AvailabilityRule rule, CancellationToken cancellationToken = default) =>
        await context.AvailabilityRules.AddAsync(rule, cancellationToken);

    /// <inheritdoc />
    public void RemoveRule(AvailabilityRule rule) => context.AvailabilityRules.Remove(rule);

    /// <inheritdoc />
    public Task<OccupiedSlot?> GetOccupiedAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Slots.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<OccupiedSlot>> ListOccupiedAsync(Guid professionalId, DateTime from, DateTime to, CancellationToken cancellationToken = default) =>
        await context.Slots.Where(s => s.ProfessionalId == professionalId && s.Start < to && from < s.End).OrderBy(s => s.Start).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task AddOccupiedAsync(OccupiedSlot slot, CancellationToken cancellationToken = default) =>
        await context.Slots.AddAsync(slot, cancellationToken);

    /// <inheritdoc />
    public void RemoveOccupied(OccupiedSlot slot) => context.Slots.Remove(slot);

    /// <inheritdoc />
    public Task<AgendaAct?> GetActAsync(Guid actId, CancellationToken cancellationToken = default) =>
        context.Acts.FirstOrDefaultAsync(a => a.Id == actId, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgendaAct>> ListActsAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        await context.Acts.Where(a => a.ProfessionalId == professionalId && !a.Deleted).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgendaAct>> ListActsAsync(IReadOnlyCollection<Guid>? professionalIds, CancellationToken cancellationToken = default)
    {
        var query = context.Acts.Where(a => !a.Deleted);
        if (professionalIds is not null)
            query = query.Where(a => professionalIds.Contains(a.ProfessionalId));

        return await query.OrderBy(a => a.Label).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgendaPractitioner>> ListMembershipsAsync(CancellationToken cancellationToken = default) =>
        await context.EstablishmentPractitioners.ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgendaSite>> ListSitesAsync(CancellationToken cancellationToken = default) =>
        await context.Sites.OrderBy(s => s.Name).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProfessionalState>> ListProfessionalStatesAsync(IReadOnlyCollection<Guid> professionalIds, CancellationToken cancellationToken = default) =>
        await context.ProfessionalStates.Where(p => professionalIds.Contains(p.Id)).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task AddActAsync(AgendaAct act, CancellationToken cancellationToken = default) => await context.Acts.AddAsync(act, cancellationToken);

    /// <inheritdoc />
    public Task<AgendaPractitioner?> GetMembershipAsync(Guid membershipId, CancellationToken cancellationToken = default) =>
        context.EstablishmentPractitioners.FirstOrDefaultAsync(p => p.Id == membershipId, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgendaPractitioner>> ListMembershipsAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        await context.EstablishmentPractitioners.Where(p => p.ProfessionalId == professionalId).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task AddMembershipAsync(AgendaPractitioner membership, CancellationToken cancellationToken = default) =>
        await context.EstablishmentPractitioners.AddAsync(membership, cancellationToken);

    /// <inheritdoc />
    public Task<ProfessionalState?> GetProfessionalStateAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        context.ProfessionalStates.FirstOrDefaultAsync(p => p.Id == professionalId, cancellationToken);

    /// <inheritdoc />
    public async Task AddProfessionalStateAsync(ProfessionalState state, CancellationToken cancellationToken = default) =>
        await context.ProfessionalStates.AddAsync(state, cancellationToken);

    /// <inheritdoc />
    public Task<BookingSettings?> GetSettingsAsync(CancellationToken cancellationToken = default) =>
        context.BookingSettings.FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task AddSettingsAsync(BookingSettings settings, CancellationToken cancellationToken = default) =>
        await context.BookingSettings.AddAsync(settings, cancellationToken);

    /// <inheritdoc />
    public Task<AgendaSite?> GetSiteAsync(Guid siteId, CancellationToken cancellationToken = default) =>
        context.Sites.FirstOrDefaultAsync(s => s.Id == siteId, cancellationToken);

    /// <inheritdoc />
    public async Task AddSiteAsync(AgendaSite site, CancellationToken cancellationToken = default) => await context.Sites.AddAsync(site, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<OccupiedSlot>> ListBlocksAsync(IReadOnlyCollection<Guid>? professionalIds, DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        var query = context.Slots.Where(s => s.State == OccupiedSlot.BlockedState && s.Start < to && from < s.End);
        if (professionalIds is not null)
            query = query.Where(s => professionalIds.Contains(s.ProfessionalId));

        return await query.OrderBy(s => s.Start).ThenBy(s => s.ProfessionalId).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OccupiedSlot>> ListAllBlocksAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        await context.Slots.Where(s => s.State == OccupiedSlot.BlockedState && s.ProfessionalId == professionalId).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<NextAvailability>> ListNextAvailabilitiesAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        await context.NextAvailabilities.Where(n => n.ProfessionalId == professionalId).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListProfessionalsWithPublishedValueAsync(CancellationToken cancellationToken = default) =>
        await context.NextAvailabilities.Where(n => n.NextAvailableAt != null).Select(n => n.ProfessionalId).Distinct().ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task AddNextAvailabilityAsync(NextAvailability availability, CancellationToken cancellationToken = default) =>
        await context.NextAvailabilities.AddAsync(availability, cancellationToken);
}
