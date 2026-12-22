using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Shared.IntegrationEvents.Appointment;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>CT-15-012 (partie unitaire) : recalcul de la prochaine disponibilité par site et publication de <c>appointment.slots-changed</c> seulement au changement (D8).</summary>
public sealed class NextAvailabilityRecalculatorTests
{
    // Horloge du monde de test : lundi 2026-12-14 06:00 UTC, délai minimal par défaut 2 heures.
    private readonly AgendaWorld _world = new();

    private IEnumerable<SlotsChangedIntegrationEvent> Published => _world.Outbox.Events.Where(e => e.RoutingKey == "appointment.slots-changed").Select(e => (SlotsChangedIntegrationEvent)e.Event);

    private async Task RecomputeAsync(Guid establishment)
    {
        _world.Context.Use(establishment);
        await _world.Recalculator.RecomputeAsync(_world.Professional);
    }

    [Fact]
    public async Task Given_NewRule_When_Recomputed_Then_TheFirstSlotIsPublishedOnceAndStored()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);

        await RecomputeAsync(_world.Clinic);

        var published = Published.Single();
        published.ProfessionalId.ShouldBe(_world.Professional);
        published.SiteId.ShouldBe(_world.ClinicSite);
        published.NextAvailableAt.ShouldBe(new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc));
        published.EstablishmentId.ShouldBe(_world.Clinic);
        _world.Repository.AllNextAvailabilities.Single().NextAvailableAt.ShouldBe(published.NextAvailableAt);
        _world.RecalcUnitOfWork.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task Given_UnchangedValue_When_RecomputedAgain_Then_NothingIsPublishedNorSaved()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);
        await RecomputeAsync(_world.Clinic);

        await RecomputeAsync(_world.Clinic);

        Published.Count().ShouldBe(1);
        _world.RecalcUnitOfWork.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task Given_FirstSlotBlocked_When_Recomputed_Then_TheNewValueIsPublished()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);
        await RecomputeAsync(_world.Clinic);
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateBlock(_world.Clinic, _world.Professional, new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc), null).Value);

        await RecomputeAsync(_world.Clinic);

        Published.Last().NextAvailableAt.ShouldBe(new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc));
        Published.Count().ShouldBe(2);
    }

    [Fact]
    public async Task Given_AllRulesDeleted_When_Recomputed_Then_ANullValueIsPublished()
    {
        var rule = _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);
        await RecomputeAsync(_world.Clinic);
        _world.Repository.AllRules.Remove(rule);

        await RecomputeAsync(_world.Clinic);

        Published.Last().NextAvailableAt.ShouldBeNull();
        _world.Repository.AllNextAvailabilities.Single().NextAvailableAt.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NoRuleAndNoPublishedValue_When_Recomputed_Then_NothingIsPublished()
    {
        await RecomputeAsync(_world.Clinic);

        Published.ShouldBeEmpty();
        _world.RecalcUnitOfWork.Saves.ShouldBe(0);
    }

    [Fact]
    public async Task Given_TimePassing_When_FirstSlotEntersTheMinimumNotice_Then_TheHourlyRecomputePublishesTheLaterSlot()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);
        await RecomputeAsync(_world.Clinic);
        Published.Single().NextAvailableAt.ShouldBe(new DateTime(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc));

        // Une heure plus tard (07:00), le créneau de 08:00 est dans le délai minimal de 2 heures.
        _world.Clock.Advance(TimeSpan.FromHours(1));

        await RecomputeAsync(_world.Clinic);

        Published.Last().NextAvailableAt.ShouldBe(new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc));
        Published.Count().ShouldBe(2);
    }

    [Fact]
    public async Task Given_SuspendedProfessional_When_Recomputed_Then_ANullValueIsPublished()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);
        await RecomputeAsync(_world.Clinic);
        var state = ProfessionalState.Create(_world.Professional);
        state.ApplySuspension(null, AgendaWorld.Now);
        _world.Repository.AllStates.Add(state);

        await RecomputeAsync(_world.Clinic);

        Published.Last().NextAvailableAt.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ActNotBookableOnline_When_Recomputed_Then_NoValueIsPublished()
    {
        _world.Repository.AllActs.Clear();
        _world.Repository.AllActs.Add(AgendaAct.Create(_world.Act30, _world.Clinic, _world.Professional, "Consultation", 30, false, false, AgendaWorld.Now));
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);

        await RecomputeAsync(_world.Clinic);

        Published.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_InactiveSite_When_Recomputed_Then_TheSiteHasNoValue()
    {
        _world.Repository.AllSites.Single(s => s.Id == _world.ClinicSite).Apply("Site", false, AgendaWorld.Now.AddMinutes(1));
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);

        await RecomputeAsync(_world.Clinic);

        Published.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_SettingsWithAShortHorizon_When_RecomputedForTheEstablishment_Then_RulesBeyondItGiveNoValue()
    {
        _world.Repository.AllSettings.Add(BookingSettings.Create(_world.Clinic, 3, 2, 1));
        _world.AddRule(_world.Clinic, _world.ClinicSite, 5, "09:00", "12:00", [_world.Act30]); // vendredi 2026-12-18 : au-delà de 3 jours
        _world.Context.Use(_world.Clinic);

        await _world.Recalculator.RecomputeEstablishmentAsync();

        Published.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_RulesInTwoEstablishments_When_RecomputedEverywhere_Then_EachEstablishmentPublishesItsOwnSite()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);
        _world.Repository.AllActs.Add(AgendaAct.Create(Guid.NewGuid(), _world.Cabinet, _world.Professional, "Consultation", 30, true, false, AgendaWorld.Now));
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 1, "14:00", "16:00", [_world.Repository.AllActs.Last().Id]);

        await _world.Recalculator.RecomputeEverywhereAsync(_world.Professional);

        Published.Select(e => e.SiteId).ShouldBe([_world.ClinicSite, _world.CabinetSite], ignoreOrder: true);
        _world.Context.EstablishmentId.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NoEstablishmentContext_When_Recomputing_Then_AnExceptionIsThrownButTheSafeVariantSwallowsIt()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => _world.Recalculator.RecomputeAsync(_world.Professional));

        await _world.Recalculator.TryRecomputeAsync(_world.Professional);
    }
}
