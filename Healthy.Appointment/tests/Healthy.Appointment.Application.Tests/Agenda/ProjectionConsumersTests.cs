using Healthy.Appointment.Application.IntegrationEvents;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>CT-15-014 : consommateurs des projections d'Appointment, idempotents et rejouables (événement rejoué ou plus ancien sans effet).</summary>
public sealed class ProjectionConsumersTests
{
    private static readonly DateTime T0 = new(2026, 12, 14, 6, 0, 0, DateTimeKind.Utc);

    private readonly AgendaWorld _world = new();
    private static readonly Guid Leaver = Guid.NewGuid();


    private ActChangedIntegrationEvent Act(Guid actId, int minutes = 30, bool online = true, bool deleted = false, DateTime? at = null, Guid? establishment = null) => new()
    {
        ActId = actId,
        ProfessionalId = _world.Professional,
        Label = "Consultation",
        DurationMinutes = minutes,
        OnlineBooking = online,
        Deleted = deleted,
        OccurredOn = at ?? T0,
        EstablishmentId = establishment ?? _world.Cabinet
    };

    [Fact]
    public async Task Given_ActEvent_When_ReplayedAndOlderEventArrives_Then_OneRowAndTheNewestStateWins()
    {
        var handler = new ActChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<ActChangedIntegrationEventHandler>.Instance);
        var actId = Guid.NewGuid();

        await handler.HandleAsync(Act(actId, 30), CancellationToken.None);
        await handler.HandleAsync(Act(actId, 30), CancellationToken.None);
        await handler.HandleAsync(Act(actId, 45, at: T0.AddMinutes(5)), CancellationToken.None);
        await handler.HandleAsync(Act(actId, 60, at: T0.AddMinutes(1)), CancellationToken.None);

        var act = _world.Repository.AllActs.Single(a => a.Id == actId);
        act.DurationMinutes.ShouldBe(45);
        act.EstablishmentId.ShouldBe(_world.Cabinet);
        _world.Context.EstablishmentId.ShouldBeNull();
    }

    [Fact]
    public async Task Given_DeletedAct_When_Consumed_Then_TombstoneKept()
    {
        var handler = new ActChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<ActChangedIntegrationEventHandler>.Instance);
        var actId = Guid.NewGuid();

        await handler.HandleAsync(Act(actId), CancellationToken.None);
        await handler.HandleAsync(Act(actId, deleted: true, at: T0.AddMinutes(1)), CancellationToken.None);

        _world.Repository.AllActs.Single(a => a.Id == actId).Deleted.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_EventsWithoutEstablishment_When_Consumed_Then_PermanentFailure()
    {
        var act = new ActChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<ActChangedIntegrationEventHandler>.Instance);
        var membership = new MembershipChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);
        var settings = new EstablishmentSettingsChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<EstablishmentSettingsChangedIntegrationEventHandler>.Instance);
        var site = new SiteChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<SiteChangedIntegrationEventHandler>.Instance);

        await Should.ThrowAsync<PermanentIntegrationEventException>(() => act.HandleAsync(new ActChangedIntegrationEvent { ActId = Guid.NewGuid() }));
        await Should.ThrowAsync<PermanentIntegrationEventException>(() => membership.HandleAsync(new MembershipChangedIntegrationEvent { MembershipId = Guid.NewGuid() }));
        await Should.ThrowAsync<PermanentIntegrationEventException>(() => settings.HandleAsync(new EstablishmentSettingsChangedIntegrationEvent()));
        await Should.ThrowAsync<PermanentIntegrationEventException>(() => site.HandleAsync(new SiteChangedIntegrationEvent { SiteId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task Given_MembershipEvents_When_ReplayedRevokedAndOlder_Then_StateFollowsTheNewestEvent()
    {
        var handler = new MembershipChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);
        var membershipId = Guid.NewGuid();
        var professional = Guid.NewGuid();
        MembershipChangedIntegrationEvent Event(string status, DateTime at) => new()
        {
            MembershipId = membershipId,
            ProfessionalId = professional,
            Roles = ["practitioner"],
            Status = status,
            OccurredOn = at,
            EstablishmentId = _world.Cabinet
        };

        await handler.HandleAsync(Event("active", T0), CancellationToken.None);
        await handler.HandleAsync(Event("active", T0), CancellationToken.None);
        _world.Repository.AllMemberships.Count(m => m.Id == membershipId).ShouldBe(1);
        _world.Repository.AllMemberships.Single(m => m.Id == membershipId).IsActivePractitioner.ShouldBeTrue();

        await handler.HandleAsync(Event("revoked", T0.AddMinutes(2)), CancellationToken.None);
        await handler.HandleAsync(Event("active", T0.AddMinutes(1)), CancellationToken.None);

        _world.Repository.AllMemberships.Single(m => m.Id == membershipId).IsActivePractitioner.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_SuspensionAndProfileEvents_When_Replayed_Then_OneStateRowWithoutSideEffects()
    {
        var suspended = new ProfessionalSuspendedIntegrationEventHandler(_world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<ProfessionalSuspendedIntegrationEventHandler>.Instance);
        var profile = new ProfessionalProfileChangedIntegrationEventHandler(_world.Repository, _world.UnitOfWork, NullLogger<ProfessionalProfileChangedIntegrationEventHandler>.Instance);
        var professional = Guid.NewGuid();
        var suspension = new ProfessionalSuspendedIntegrationEvent { ProfessionalId = professional, Reason = "x", OccurredOn = T0 };

        await suspended.HandleAsync(suspension, CancellationToken.None);
        await suspended.HandleAsync(suspension, CancellationToken.None);
        await profile.HandleAsync(new ProfessionalProfileChangedIntegrationEvent { ProfessionalId = professional, DisplayName = "Dr Kouassi", OccurredOn = T0 }, CancellationToken.None);
        await profile.HandleAsync(new ProfessionalProfileChangedIntegrationEvent { ProfessionalId = professional, DisplayName = "Ancien nom", OccurredOn = T0.AddMinutes(-5) }, CancellationToken.None);

        var state = _world.Repository.AllStates.Single(s => s.Id == professional);
        state.IsSuspendedAt(T0.AddDays(1)).ShouldBeTrue();
        state.DisplayName.ShouldBe("Dr Kouassi");
        _world.Repository.AllOccupied.ShouldBeEmpty();
        _world.Repository.AllRules.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_SuspensionWithEndDate_When_TheDatePasses_Then_NotSuspendedAnymore()
    {
        var suspended = new ProfessionalSuspendedIntegrationEventHandler(_world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<ProfessionalSuspendedIntegrationEventHandler>.Instance);
        var professional = Guid.NewGuid();

        await suspended.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = professional, Until = T0.AddDays(2), OccurredOn = T0 }, CancellationToken.None);

        var state = _world.Repository.AllStates.Single(s => s.Id == professional);
        state.IsSuspendedAt(T0.AddDays(1)).ShouldBeTrue();
        state.IsSuspendedAt(T0.AddDays(3)).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_SettingsVersions_When_ReplayedAndOlderArrives_Then_HighestVersionKept()
    {
        var handler = new EstablishmentSettingsChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<EstablishmentSettingsChangedIntegrationEventHandler>.Instance);
        EstablishmentSettingsChangedIntegrationEvent Event(int version, int horizon, int notice) => new()
        {
            Version = version,
            Settings = new EstablishmentSettingsPayload { BookingHorizonDays = horizon, MinimumNoticeHours = notice },
            EstablishmentId = _world.Cabinet
        };

        await handler.HandleAsync(Event(2, 30, 4), CancellationToken.None);
        await handler.HandleAsync(Event(2, 30, 4), CancellationToken.None);
        await handler.HandleAsync(Event(1, 90, 0), CancellationToken.None);

        var settings = _world.Repository.AllSettings.Single(s => s.EstablishmentId == _world.Cabinet);
        settings.BookingHorizonDays.ShouldBe(30);
        settings.MinimumNoticeHours.ShouldBe(4);
        settings.Version.ShouldBe(2);
    }

    [Fact]
    public async Task Given_SiteEvents_When_DeactivatedReplayedAndOlder_Then_SiteInactive()
    {
        var handler = new SiteChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<SiteChangedIntegrationEventHandler>.Instance);
        var siteId = Guid.NewGuid();
        SiteChangedIntegrationEvent Event(bool active, DateTime at) => new() { SiteId = siteId, Name = "Annexe", Active = active, OccurredOn = at, EstablishmentId = _world.Cabinet };

        await handler.HandleAsync(Event(true, T0), CancellationToken.None);
        await handler.HandleAsync(Event(false, T0.AddMinutes(2)), CancellationToken.None);
        await handler.HandleAsync(Event(false, T0.AddMinutes(2)), CancellationToken.None);
        await handler.HandleAsync(Event(true, T0.AddMinutes(1)), CancellationToken.None);

        _world.Repository.AllSites.Count(s => s.Id == siteId).ShouldBe(1);
        _world.Repository.AllSites.Single(s => s.Id == siteId).Active.ShouldBeFalse();
    }

    [Theory]
    [InlineData("revoked")]
    [InlineData("expired")]
    public async Task Given_RevokedMembership_When_Consumed_Then_TheRulesAndBlocksOfThatEstablishmentAreDeleted(string status)
    {
        var handler = new MembershipChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);
        var membershipId = Guid.NewGuid();
        _world.Repository.AllMemberships.Add(AgendaPractitioner.Create(membershipId, _world.Cabinet, Leaver, ["practitioner"], "active", T0));
        _world.Repository.AllRules.Add(AvailabilityRule.Create(_world.Cabinet, Leaver, _world.CabinetSite, 1, TimeOnly.Parse("09:00"), TimeOnly.Parse("12:00"), [_world.Act30], true, null, null).Value);
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateBlock(_world.Cabinet, Leaver, T0.AddDays(1), T0.AddDays(2), "x").Value);
        _world.Repository.AllRules.Add(AvailabilityRule.Create(_world.Clinic, Leaver, _world.ClinicSite, 1, TimeOnly.Parse("09:00"), TimeOnly.Parse("12:00"), [_world.Act30], true, null, null).Value);
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateBlock(_world.Clinic, Leaver, T0.AddDays(3), T0.AddDays(4), "y").Value);
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateBlock(_world.Cabinet, _world.Professional, T0.AddDays(5), T0.AddDays(6), "z").Value);
        var revocation = new MembershipChangedIntegrationEvent
        {
            MembershipId = membershipId,
            ProfessionalId = Leaver,
            Roles = ["practitioner"],
            Status = status,
            OccurredOn = T0.AddMinutes(1),
            EstablishmentId = _world.Cabinet
        };

        await handler.HandleAsync(revocation, CancellationToken.None);

        _world.Repository.AllRules.Count(r => r.EstablishmentId == _world.Cabinet && r.ProfessionalId == Leaver).ShouldBe(0);
        _world.Repository.AllOccupied.Count(s => s.EstablishmentId == _world.Cabinet && s.ProfessionalId == Leaver).ShouldBe(0);
        _world.Repository.AllRules.Count(r => r.EstablishmentId == _world.Clinic && r.ProfessionalId == Leaver).ShouldBe(1);
        _world.Repository.AllOccupied.Count(s => s.EstablishmentId == _world.Clinic && s.ProfessionalId == Leaver).ShouldBe(1);
        _world.Repository.AllOccupied.Count(s => s.ProfessionalId == _world.Professional).ShouldBe(1);

        // Rejeu : plus rien à supprimer, l'autre établissement reste intact.
        await handler.HandleAsync(revocation, CancellationToken.None);
        _world.Repository.AllRules.Count(r => r.ProfessionalId == Leaver).ShouldBe(1);
    }

    [Fact]
    public async Task Given_PractitionerRoleRemoved_When_Consumed_Then_TheRulesAreDeleted()
    {
        var handler = new MembershipChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);
        var membership = _world.Repository.AllMemberships.First(m => m.EstablishmentId == _world.Cabinet && m.ProfessionalId == _world.Professional);
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 2, "09:00", "12:00", [_world.Act30]);

        await handler.HandleAsync(
            new MembershipChangedIntegrationEvent { MembershipId = membership.Id, ProfessionalId = _world.Professional, Roles = ["secretary"], Status = "active", OccurredOn = T0.AddMinutes(1), EstablishmentId = _world.Cabinet },
            CancellationToken.None);

        _world.Repository.AllRules.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ActiveMembership_When_Consumed_Then_NothingIsDeleted()
    {
        var handler = new MembershipChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);
        var membership = _world.Repository.AllMemberships.First(m => m.EstablishmentId == _world.Cabinet && m.ProfessionalId == _world.Professional);
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 2, "09:00", "12:00", [_world.Act30]);

        await handler.HandleAsync(
            new MembershipChangedIntegrationEvent { MembershipId = membership.Id, ProfessionalId = _world.Professional, Roles = ["practitioner"], Status = "active", OccurredOn = T0.AddMinutes(1), EstablishmentId = _world.Cabinet },
            CancellationToken.None);

        _world.Repository.AllRules.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_Suspension_When_Consumed_Then_RulesAndBlocksAreKept()
    {
        var suspended = new ProfessionalSuspendedIntegrationEventHandler(_world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<ProfessionalSuspendedIntegrationEventHandler>.Instance);
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 2, "09:00", "12:00", [_world.Act30]);
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateBlock(_world.Cabinet, _world.Professional, T0.AddDays(5), T0.AddDays(6), "z").Value);

        await suspended.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = _world.Professional, OccurredOn = T0 }, CancellationToken.None);

        _world.Repository.AllRules.Count.ShouldBe(1);
        _world.Repository.AllOccupied.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_ProfileOfAnUnknownProfessionalAndOlderSuspension_When_Consumed_Then_StateIsCreatedAndTheOlderEventIgnored()
    {
        var profile = new ProfessionalProfileChangedIntegrationEventHandler(_world.Repository, _world.UnitOfWork, NullLogger<ProfessionalProfileChangedIntegrationEventHandler>.Instance);
        var suspended = new ProfessionalSuspendedIntegrationEventHandler(_world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<ProfessionalSuspendedIntegrationEventHandler>.Instance);
        var professional = Guid.NewGuid();

        await profile.HandleAsync(new ProfessionalProfileChangedIntegrationEvent { ProfessionalId = professional, DisplayName = "Dr Yao", OccurredOn = T0 }, CancellationToken.None);
        await suspended.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = professional, OccurredOn = T0.AddMinutes(10) }, CancellationToken.None);
        var saves = _world.UnitOfWork.Saves;
        await suspended.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = professional, Until = T0.AddDays(1), OccurredOn = T0.AddMinutes(5) }, CancellationToken.None);

        var state = _world.Repository.AllStates.Single(s => s.Id == professional);
        state.DisplayName.ShouldBe("Dr Yao");
        state.SuspendedUntil.ShouldBeNull();
        _world.UnitOfWork.Saves.ShouldBe(saves);
    }
}
