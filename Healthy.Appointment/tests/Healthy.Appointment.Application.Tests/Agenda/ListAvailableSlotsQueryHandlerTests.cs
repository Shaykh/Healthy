using Healthy.Appointment.Application.Queries.ListAvailableSlots;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>CT-15-003, 005, 006 : créneaux publics (réservable en ligne, durée de l'acte, délai, horizon, occupation de tous les établissements, projections).</summary>
public sealed class ListAvailableSlotsQueryHandlerTests
{
    // Lundi 21 décembre 2026 ; « maintenant » : lundi 14 décembre 2026, 06:00 UTC (Abidjan = UTC).
    private static readonly DateTime Monday = new(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);

    private readonly AgendaWorld _world = new();

    private ListAvailableSlotsQueryHandler Handler() =>
        new(_world.Windows, _world.Repository, AgendaHandlers.Published(_world), _world.Context, _world.Options, _world.Booking, _world.Clock);

    private ListAvailableSlotsQuery Query(Guid? act = null, Guid? site = null, DateTime? from = null, DateTime? to = null) =>
        new(_world.Professional, act ?? _world.Act30, site, from ?? Monday, to ?? Monday.AddDays(1));

    [Fact]
    public async Task Given_ThirtyMinuteAct_When_Listed_Then_ThirtyMinuteSlotsOfTheRule()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30, _world.Act45]);

        var result = await Handler().HandleAsync(Query(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count.ShouldBe(4);
        result.Value.ShouldAllBe(s => s.End - s.Start == TimeSpan.FromMinutes(30) && s.State == "free" && s.SiteId == _world.ClinicSite);
        result.Value[0].Start.ShouldBe(Monday.AddHours(8));
        result.Value.Select(s => s.Id).Distinct().Count().ShouldBe(4);
    }

    [Fact]
    public async Task Given_FortyFiveMinuteActOnTheSameRule_When_Listed_Then_FortyFiveMinuteSlotsAndTheLastPartialOneIsDropped()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30, _world.Act45]);

        var result = await Handler().HandleAsync(Query(act: _world.Act45), CancellationToken.None);

        result.Value.Count.ShouldBe(2);
        result.Value.ShouldAllBe(s => s.End - s.Start == TimeSpan.FromMinutes(45));
        result.Value[1].Start.ShouldBe(Monday.AddHours(8).AddMinutes(45));
    }

    [Fact]
    public async Task Given_RuleNotBookableOnline_When_Listed_Then_NoPublicSlot()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30], online: false);

        (await Handler().HandleAsync(Query(), CancellationToken.None)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_MinimumNoticeAndHorizon_When_Listed_Then_ClosestAndFarthestSlotsAreRemoved()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30]);
        // Délai de 2 h par défaut : « maintenant » = 06:00, premier créneau possible à 08:00 ; on avance à 07:00 pour retirer un créneau dans le délai.
        var now = new DateTime(2026, 12, 21, 7, 0, 0, DateTimeKind.Utc);
        var handler = new ListAvailableSlotsQueryHandler(_world.Windows, _world.Repository, AgendaHandlers.Published(_world), _world.Context, _world.Options, _world.Booking, new FixedTimeProvider(now));

        var tooClose = await handler.HandleAsync(Query(from: Monday), CancellationToken.None);
        tooClose.Value.Select(s => s.Start.Hour).ShouldNotContain(8);
        tooClose.Value.First().Start.ShouldBe(Monday.AddHours(9));

        // Délai porté à 0 par les paramètres : le créneau de 08:00 (dans 1 h) redevient disponible.
        _world.Context.Use(_world.Clinic);
        _world.Repository.AllSettings.Add(BookingSettings.Create(_world.Clinic, 60, 0, 1));
        (await handler.HandleAsync(Query(from: Monday), CancellationToken.None)).Value.First().Start.ShouldBe(Monday.AddHours(8));

        // Horizon de 3 jours : le lundi 21 décembre, 7 jours après « maintenant » de la fixture, n'est plus ouvert.
        _world.Repository.AllSettings.Clear();
        _world.Repository.AllSettings.Add(BookingSettings.Create(_world.Clinic, 3, 2, 1));
        var beyond = new ListAvailableSlotsQueryHandler(_world.Windows, _world.Repository, AgendaHandlers.Published(_world), _world.Context, _world.Options, _world.Booking, _world.Clock);
        (await beyond.HandleAsync(Query(), CancellationToken.None)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_BlockInAnotherEstablishment_When_Listed_Then_TheOverlappingSlotsDisappear()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30]);
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 1, "14:00", "16:00", [_world.Act30]);
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateBlock(_world.Cabinet, _world.Professional, Monday.AddHours(8).AddMinutes(30), Monday.AddHours(9), null).Value);

        var result = await Handler().HandleAsync(Query(), CancellationToken.None);

        result.Value.Select(s => s.Start).ShouldBe([Monday.AddHours(8), Monday.AddHours(9), Monday.AddHours(9).AddMinutes(30)]);
    }

    [Fact]
    public async Task Given_BlockInTheActEstablishment_When_Listed_Then_SlotsRemovedAndLiftingRestoresThem()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30]);
        var block = OccupiedSlot.CreateBlock(_world.Clinic, _world.Professional, Monday.AddHours(8), Monday.AddHours(10), null).Value;
        _world.Repository.AllOccupied.Add(block);

        (await Handler().HandleAsync(Query(), CancellationToken.None)).Value.ShouldBeEmpty();

        _world.Repository.AllOccupied.Remove(block);
        (await Handler().HandleAsync(Query(), CancellationToken.None)).Value.Count.ShouldBe(4);
    }

    [Fact]
    public async Task Given_UnknownSuspendedOrDeletedOrNotOnlineAct_When_Listed_Then_EmptyList()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30]);
        (await Handler().HandleAsync(Query(act: Guid.NewGuid()), CancellationToken.None)).Value.ShouldBeEmpty();

        var offline = Guid.NewGuid();
        _world.Repository.AllActs.Add(AgendaAct.Create(offline, _world.Clinic, _world.Professional, "Domicile", 30, false, false, AgendaWorld.Now));
        (await Handler().HandleAsync(Query(act: offline), CancellationToken.None)).Value.ShouldBeEmpty();

        _world.Repository.AllActs.Single(a => a.Id == _world.Act30).Apply(_world.Professional, "Consultation", 30, true, true, AgendaWorld.Now.AddMinutes(1));
        (await Handler().HandleAsync(Query(), CancellationToken.None)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_SuspendedProfessional_When_Listed_Then_EmptyList()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30]);
        var state = ProfessionalState.Create(_world.Professional);
        state.ApplySuspension(null, AgendaWorld.Now);
        _world.Repository.AllStates.Add(state);

        (await Handler().HandleAsync(Query(), CancellationToken.None)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_RevokedMembershipOrInactiveSite_When_Listed_Then_EmptyList()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30]);
        _world.Repository.AllSites.Single(s => s.Id == _world.ClinicSite).Apply("Site", false, AgendaWorld.Now.AddMinutes(1));
        (await Handler().HandleAsync(Query(), CancellationToken.None)).Value.ShouldBeEmpty();

        _world.Repository.AllSites.Single(s => s.Id == _world.ClinicSite).Apply("Site", true, AgendaWorld.Now.AddMinutes(2));
        (await Handler().HandleAsync(Query(), CancellationToken.None)).Value.Count.ShouldBe(4);

        foreach (var membership in _world.Repository.AllMemberships.Where(m => m.EstablishmentId == _world.Clinic && m.ProfessionalId == _world.Professional))
            membership.Apply(_world.Professional, ["practitioner"], "revoked", AgendaWorld.Now.AddMinutes(1));
        (await Handler().HandleAsync(Query(), CancellationToken.None)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TwoSites_When_FilteredBySite_Then_OnlyThatSite()
    {
        var second = Guid.NewGuid();
        _world.Repository.AllSites.Add(AgendaSite.Create(second, _world.Clinic, "Annexe", true, AgendaWorld.Now));
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "09:00", [_world.Act30]);
        _world.AddRule(_world.Clinic, second, 2, "08:00", "09:00", [_world.Act30]);

        var all = await Handler().HandleAsync(Query(to: Monday.AddDays(2)), CancellationToken.None);
        var filtered = await Handler().HandleAsync(Query(site: second, to: Monday.AddDays(2)), CancellationToken.None);

        all.Value.Count.ShouldBe(4);
        filtered.Value.ShouldAllBe(s => s.SiteId == second);
        filtered.Value.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_NoContextAfterTheCall_When_Listed_Then_TheEstablishmentContextIsRestored()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "10:00", [_world.Act30]);

        await Handler().HandleAsync(Query(), CancellationToken.None);

        _world.Context.EstablishmentId.ShouldBeNull();
    }

    [Fact]
    public async Task Given_InvalidQueries_When_Listed_Then_InvalidSlotQuery()
    {
        var handler = Handler();
        var queries = new[]
        {
            new ListAvailableSlotsQuery(null, _world.Act30, null, null, null),
            new ListAvailableSlotsQuery(_world.Professional, null, null, null, null),
            new ListAvailableSlotsQuery(Guid.Empty, _world.Act30, null, null, null),
            new ListAvailableSlotsQuery(_world.Professional, _world.Act30, null, Monday, Monday.AddHours(-1)),
            new ListAvailableSlotsQuery(_world.Professional, _world.Act30, null, Monday, Monday.AddDays(32))
        };

        foreach (var query in queries)
        {
            var result = await handler.HandleAsync(query, CancellationToken.None);
            result.Error.Code.ShouldBe("appointment.invalid_slot_query");
            result.Error.Category.ShouldBe(ErrorCategory.Validation);
        }

        (await handler.HandleAsync(new ListAvailableSlotsQuery(_world.Professional, _world.Act30, null, Monday, Monday.AddDays(31)), CancellationToken.None)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_NoWindowAndNoDates_When_Listed_Then_DefaultSevenDayWindowFromNow()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "09:00", [_world.Act30]);
        // maintenant = lundi 14 décembre 06:00 ; fenêtre par défaut jusqu'au 21 décembre 06:00 : le lundi 14 (08:00 et 08:30) y est, le lundi 21 n'y est pas.
        var result = await Handler().HandleAsync(new ListAvailableSlotsQuery(_world.Professional, _world.Act30, null, null, null), CancellationToken.None);

        result.Value.Select(s => s.Start).ShouldBe([new DateTime(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 14, 8, 30, 0, DateTimeKind.Utc)]);
    }
}
