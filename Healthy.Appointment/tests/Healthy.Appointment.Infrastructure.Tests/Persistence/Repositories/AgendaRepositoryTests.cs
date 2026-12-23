using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence.Repositories;

/// <summary>
/// Tests de <see cref="AgendaRepository"/> sur une base InMemory : filtres par praticien, site et fenêtre, ordre des résultats et filtre global d'établissement
/// (la RLS de PostgreSQL est couverte par les tests d'intégration).
/// </summary>
public sealed class AgendaRepositoryTests : IDisposable
{
    private static readonly DateTime T0 = new(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc);

    private readonly Guid _clinic = Guid.NewGuid();
    private readonly Guid _cabinet = Guid.NewGuid();
    private readonly Guid _first = Guid.NewGuid();
    private readonly Guid _second = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly EstablishmentContext _accessor = new();
    private readonly AppointmentDbContext _context;
    private readonly AgendaRepository _repository;

    public AgendaRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _context = new AppointmentDbContext(options, _accessor);
        _repository = new AgendaRepository(_context);
    }

    public void Dispose() => _context.Dispose();

    private AvailabilityRule Rule(Guid establishment, Guid professional, Guid site, int weekday, string start) =>
        AvailabilityRule.Create(establishment, professional, site, weekday, TimeOnly.Parse(start), TimeOnly.Parse(start).AddHours(2), [Guid.NewGuid()], true, null, null).Value;

    [Fact]
    public async Task Given_RulesOfTwoEstablishments_When_Listing_Then_OnlyTheActiveEstablishmentIsReadInOrderAndFiltered()
    {
        var otherSite = Guid.NewGuid();
        await _repository.AddRuleAsync(Rule(_clinic, _second, _site, 2, "09:00"));
        await _repository.AddRuleAsync(Rule(_clinic, _first, _site, 3, "09:00"));
        await _repository.AddRuleAsync(Rule(_clinic, _first, _site, 1, "14:00"));
        await _repository.AddRuleAsync(Rule(_clinic, _first, otherSite, 1, "08:00"));
        await _repository.AddRuleAsync(Rule(_cabinet, _first, _site, 1, "08:00"));
        await _context.SaveChangesAsync();

        using (_accessor.Use(_clinic))
        {
            var all = await _repository.ListRulesAsync(null, null);
            all.Count.ShouldBe(4);
            all.Select(r => r.ProfessionalId).Distinct().Count().ShouldBe(2);

            var mine = await _repository.ListRulesAsync([_first], _site);
            mine.Select(r => (r.Weekday, r.StartTime.Hour)).ShouldBe([(1, 14), (3, 9)]);

            var rule = mine[0];
            (await _repository.GetRuleAsync(rule.Id))!.Id.ShouldBe(rule.Id);
            _repository.RemoveRule(rule);
            await _context.SaveChangesAsync();
            (await _repository.GetRuleAsync(rule.Id)).ShouldBeNull();
        }

        using (_accessor.Use(_cabinet))
            (await _repository.ListRulesAsync(null, null)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_BlocksAndAppointmentPeriods_When_Listing_Then_WindowProfessionalAndStateAreRespected()
    {
        var block = OccupiedSlot.CreateBlock(_clinic, _first, T0, T0.AddHours(2), "Congrès").Value;
        var later = OccupiedSlot.CreateBlock(_clinic, _first, T0.AddDays(3), T0.AddDays(4), null).Value;
        var otherProfessional = OccupiedSlot.CreateBlock(_clinic, _second, T0, T0.AddHours(1), null).Value;
        var booked = OccupiedSlot.CreateAppointmentPeriod(_clinic, _first, _site, T0.AddHours(5), T0.AddHours(6), OccupiedSlot.BookedState);
        var elsewhere = OccupiedSlot.CreateBlock(_cabinet, _first, T0, T0.AddHours(1), null).Value;
        foreach (var slot in new[] { block, later, otherProfessional, booked, elsewhere })
            await _repository.AddOccupiedAsync(slot);
        await _context.SaveChangesAsync();

        using (_accessor.Use(_clinic))
        {
            (await _repository.ListOccupiedAsync(_first, T0, T0.AddDays(1))).Select(s => s.Id).ShouldBe([block.Id, booked.Id]);
            (await _repository.ListBlocksAsync([_first], T0, T0.AddDays(5))).Select(s => s.Id).ShouldBe([block.Id, later.Id]);
            (await _repository.ListBlocksAsync(null, T0, T0.AddDays(1))).Count.ShouldBe(2);
            (await _repository.ListAllBlocksAsync(_first)).Select(s => s.Id).ShouldBe([block.Id, later.Id], ignoreOrder: true);
            (await _repository.GetOccupiedAsync(block.Id))!.Reason.ShouldBe("Congrès");
            (await _repository.GetOccupiedAsync(elsewhere.Id)).ShouldBeNull();

            _repository.RemoveOccupied(block);
            await _context.SaveChangesAsync();
            (await _repository.GetOccupiedAsync(block.Id)).ShouldBeNull();
        }
    }

    [Fact]
    public async Task Given_ActsMembershipsAndSites_When_Listing_Then_DeletedActsAreExcludedAndScopeIsTheActiveEstablishment()
    {
        var kept = AgendaAct.Create(Guid.NewGuid(), _clinic, _first, "Bilan", 45, true, false, T0);
        var first = AgendaAct.Create(Guid.NewGuid(), _clinic, _first, "Acte A", 30, true, false, T0);
        var deleted = AgendaAct.Create(Guid.NewGuid(), _clinic, _first, "Supprimé", 30, true, true, T0);
        var colleagueAct = AgendaAct.Create(Guid.NewGuid(), _clinic, _second, "Suivi", 30, false, false, T0);
        var elsewhere = AgendaAct.Create(Guid.NewGuid(), _cabinet, _first, "Ailleurs", 30, true, false, T0);
        foreach (var act in new[] { kept, first, deleted, colleagueAct, elsewhere })
            await _repository.AddActAsync(act);
        var membership = AgendaPractitioner.Create(Guid.NewGuid(), _clinic, _first, ["practitioner"], "active", T0);
        var invited = AgendaPractitioner.Create(Guid.NewGuid(), _clinic, null, ["practitioner"], "invited", T0);
        await _repository.AddMembershipAsync(membership);
        await _repository.AddMembershipAsync(invited);
        await _repository.AddMembershipAsync(AgendaPractitioner.Create(Guid.NewGuid(), _cabinet, _first, ["practitioner"], "active", T0));
        await _repository.AddSiteAsync(AgendaSite.Create(Guid.NewGuid(), _clinic, "Zone B", true, T0));
        var siteA = AgendaSite.Create(Guid.NewGuid(), _clinic, "Annexe A", true, T0);
        await _repository.AddSiteAsync(siteA);
        await _context.SaveChangesAsync();

        using (_accessor.Use(_clinic))
        {
            (await _repository.ListActsAsync(_first)).Select(a => a.Label).ShouldBe(["Bilan", "Acte A"], ignoreOrder: true);
            (await _repository.ListActsAsync((IReadOnlyCollection<Guid>?)null)).Select(a => a.Label).ShouldBe(["Acte A", "Bilan", "Suivi"]);
            (await _repository.ListActsAsync([_second])).Single().Label.ShouldBe("Suivi");
            (await _repository.GetActAsync(kept.Id))!.DurationMinutes.ShouldBe(45);
            (await _repository.GetActAsync(elsewhere.Id)).ShouldBeNull();

            (await _repository.ListMembershipsAsync()).Count.ShouldBe(2);
            (await _repository.ListMembershipsAsync(_first)).Single().Id.ShouldBe(membership.Id);
            (await _repository.GetMembershipAsync(invited.Id))!.Status.ShouldBe("invited");
            (await _repository.ListSitesAsync()).Select(s => s.Name).ShouldBe(["Annexe A", "Zone B"]);
            (await _repository.GetSiteAsync(siteA.Id))!.Name.ShouldBe("Annexe A");
        }
    }

    [Fact]
    public async Task Given_StatesSettingsAndPublishedValues_When_Reading_Then_TransverseStatesIgnoreTheEstablishmentAndOnlyNonNullValuesAreListed()
    {
        var state = ProfessionalState.Create(_first);
        state.ApplyProfile("Dr Kouassi", T0);
        await _repository.AddProfessionalStateAsync(state);
        await _repository.AddProfessionalStateAsync(ProfessionalState.Create(_second));
        await _repository.AddSettingsAsync(BookingSettings.Create(_clinic, 30, 4, 1));
        await _repository.AddSettingsAsync(BookingSettings.Create(_cabinet, 90, 0, 1));
        await _repository.AddNextAvailabilityAsync(NextAvailability.Create(_clinic, _first, _site, T0.AddDays(1), T0));
        await _repository.AddNextAvailabilityAsync(NextAvailability.Create(_clinic, _second, _site, null, T0));
        await _repository.AddNextAvailabilityAsync(NextAvailability.Create(_cabinet, _second, _site, T0.AddDays(2), T0));
        await _context.SaveChangesAsync();

        (await _repository.GetProfessionalStateAsync(_first))!.DisplayName.ShouldBe("Dr Kouassi");
        (await _repository.GetProfessionalStateAsync(Guid.NewGuid())).ShouldBeNull();
        (await _repository.ListProfessionalStatesAsync([_first, _second])).Count.ShouldBe(2);

        using (_accessor.Use(_clinic))
        {
            (await _repository.GetSettingsAsync())!.BookingHorizonDays.ShouldBe(30);
            (await _repository.ListNextAvailabilitiesAsync(_first)).Single().NextAvailableAt.ShouldBe(T0.AddDays(1));
            (await _repository.ListNextAvailabilitiesAsync(_second)).Single().NextAvailableAt.ShouldBeNull();
            (await _repository.ListProfessionalsWithPublishedValueAsync()).ShouldBe([_first]);
        }

        using (_accessor.Use(_cabinet))
        {
            (await _repository.GetSettingsAsync())!.BookingHorizonDays.ShouldBe(90);
            (await _repository.ListProfessionalsWithPublishedValueAsync()).ShouldBe([_second]);
        }
    }
}
