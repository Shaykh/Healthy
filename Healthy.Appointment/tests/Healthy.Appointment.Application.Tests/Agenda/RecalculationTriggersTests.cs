using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Commands.BlockSlots;
using Healthy.Appointment.Application.Commands.CreateAvailabilityRule;
using Healthy.Appointment.Application.Commands.DeleteAvailabilityRule;
using Healthy.Appointment.Application.Commands.UnblockSlots;
using Healthy.Appointment.Application.Commands.UpdateAvailabilityRule;
using Healthy.Appointment.Application.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>CT-15-012 : chaque écriture de l'agenda et chaque événement consommé qui touche la disponibilité déclenche le recalcul (D8).</summary>
public sealed class RecalculationTriggersTests
{
    private static readonly DateTime Monday = new(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);

    private readonly AgendaWorld _world = new();

    private TestUser Practitioner => new(_world.Professional, "practitioner");

    private IReadOnlyList<DateTime?> Values => _world.Outbox.Events.Select(e => ((SlotsChangedIntegrationEvent)e.Event).NextAvailableAt).ToList();

    private CreateAvailabilityRuleCommandHandler Creator(INextAvailabilityRecalculator? recalculator = null) =>
        new(_world.AccessFor(_world.Clinic, Practitioner), _world.Repository, _world.Windows, _world.Lock, _world.Context, _world.UnitOfWork, _world.Clock, recalculator ?? _world.Recalculator);

    private Task<Healthy.Shared.Domain.Common.Result<Healthy.Appointment.Application.DTOs.AvailabilityRuleResponse>> CreateAsync(INextAvailabilityRecalculator? recalculator = null) =>
        Creator(recalculator).HandleAsync(new CreateAvailabilityRuleCommand(_world.Professional, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30], true, null, null), CancellationToken.None);

    [Fact]
    public async Task Given_RuleCreated_When_Handled_Then_TheNextAvailabilityIsPublished()
    {
        var created = await CreateAsync();

        created.IsSuccess.ShouldBeTrue();
        Values.ShouldBe([new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc)]);
    }

    [Fact]
    public async Task Given_RuleUpdated_When_Handled_Then_TheNewFirstSlotIsPublished()
    {
        var created = await CreateAsync();
        var updater = new UpdateAvailabilityRuleCommandHandler(
            _world.AccessFor(_world.Clinic, Practitioner), _world.Repository, _world.Windows, _world.Lock, _world.Context, _world.UnitOfWork, _world.Clock, _world.Recalculator);

        var updated = await updater.HandleAsync(
            new UpdateAvailabilityRuleCommand(created.Value.Id, _world.Professional, _world.ClinicSite, 1, "10:00", "12:00", [_world.Act30], true, null, null), CancellationToken.None);

        updated.IsSuccess.ShouldBeTrue();
        Values.Last().ShouldBe(new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Given_RuleDeleted_When_Handled_Then_ANullValueIsPublished()
    {
        var created = await CreateAsync();
        var deleter = new DeleteAvailabilityRuleCommandHandler(_world.AccessFor(_world.Clinic, Practitioner), _world.Repository, _world.UnitOfWork, _world.Recalculator);

        var deleted = await deleter.HandleAsync(new DeleteAvailabilityRuleCommand(created.Value.Id), CancellationToken.None);

        deleted.IsSuccess.ShouldBeTrue();
        Values.Last().ShouldBeNull();
    }

    [Fact]
    public async Task Given_BlockThenUnblock_When_Handled_Then_TheValueMovesAndComesBack()
    {
        await CreateAsync();
        var blocker = new BlockSlotsCommandHandler(_world.AccessFor(_world.Clinic, Practitioner), _world.Repository, _world.Context, _world.UnitOfWork, _world.Recalculator);
        var block = await blocker.HandleAsync(
            new BlockSlotsCommand(_world.Professional, new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 14, 11, 0, 0, DateTimeKind.Utc), null), CancellationToken.None);
        block.IsSuccess.ShouldBeTrue();
        Values.Last().ShouldBe(new DateTime(2026, 12, 14, 11, 0, 0, DateTimeKind.Utc));

        var unblocker = new UnblockSlotsCommandHandler(_world.AccessFor(_world.Clinic, Practitioner), _world.Repository, _world.UnitOfWork, _world.Recalculator);
        (await unblocker.HandleAsync(new UnblockSlotsCommand(block.Value.Id), CancellationToken.None)).IsSuccess.ShouldBeTrue();

        Values.Last().ShouldBe(new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Given_RuleCreated_When_Handled_Then_TheSafeRecalculationVariantIsUsedAfterTheWrite()
    {
        var failing = new Mock<INextAvailabilityRecalculator>();
        failing.Setup(r => r.TryRecomputeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var result = await CreateAsync(failing.Object);

        result.IsSuccess.ShouldBeTrue();
        failing.Verify(r => r.TryRecomputeAsync(_world.Professional, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_ActChangedEvent_When_Consumed_Then_TheProfessionalIsRecomputedInTheEventEstablishment()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);
        var handler = new ActChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<ActChangedIntegrationEventHandler>.Instance);

        // Le dernier acte est rendu non réservable en ligne : la valeur publiée devient nulle (rien n'avait été publié : aucun événement).
        await handler.HandleAsync(
            new ActChangedIntegrationEvent { ActId = _world.Act30, ProfessionalId = _world.Professional, Label = "Consultation", DurationMinutes = 30, OnlineBooking = true, EstablishmentId = _world.Clinic, OccurredOn = AgendaWorld.Now.AddMinutes(1) },
            CancellationToken.None);
        Values.ShouldBe([new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc)]);

        await handler.HandleAsync(
            new ActChangedIntegrationEvent { ActId = _world.Act30, ProfessionalId = _world.Professional, Label = "Consultation", DurationMinutes = 30, OnlineBooking = false, EstablishmentId = _world.Clinic, OccurredOn = AgendaWorld.Now.AddMinutes(2) },
            CancellationToken.None);

        Values.Last().ShouldBeNull();
        _world.Context.EstablishmentId.ShouldBeNull();
    }

    [Fact]
    public async Task Given_SuspensionEvent_When_Consumed_Then_EveryEstablishmentOfTheProfessionalPublishesNull()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);
        _world.Context.Use(_world.Clinic);
        await _world.Recalculator.RecomputeAsync(_world.Professional);
        var handler = new ProfessionalSuspendedIntegrationEventHandler(_world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<ProfessionalSuspendedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = _world.Professional, Until = null, OccurredOn = AgendaWorld.Now.AddMinutes(1) }, CancellationToken.None);

        Values.Last().ShouldBeNull();
    }

    [Fact]
    public async Task Given_SettingsAndSiteEvents_When_Consumed_Then_TheEstablishmentIsRecomputed()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 5, "09:00", "12:00", [_world.Act30]); // vendredi 2026-12-18
        _world.Context.Use(_world.Clinic);
        await _world.Recalculator.RecomputeAsync(_world.Professional);
        Values.Count.ShouldBe(1);

        var settings = new EstablishmentSettingsChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<EstablishmentSettingsChangedIntegrationEventHandler>.Instance);
        await settings.HandleAsync(
            new EstablishmentSettingsChangedIntegrationEvent
            {
                EstablishmentId = _world.Clinic,
                Settings = new EstablishmentSettingsPayload { BookingHorizonDays = 3, MinimumNoticeHours = 2, FreeCancellationHours = 24 },
                Version = 2
            },
            CancellationToken.None);
        Values.Last().ShouldBeNull();

        var site = new SiteChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<SiteChangedIntegrationEventHandler>.Instance);
        await site.HandleAsync(new SiteChangedIntegrationEvent { SiteId = _world.ClinicSite, Name = "Site", Active = false, EstablishmentId = _world.Clinic, OccurredOn = AgendaWorld.Now.AddMinutes(5) }, CancellationToken.None);
        Values.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_MembershipRevoked_When_Consumed_Then_ANullValueIsPublished()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30]);
        _world.Context.Use(_world.Clinic);
        await _world.Recalculator.RecomputeAsync(_world.Professional);
        var membership = _world.Repository.AllMemberships.First(m => m.EstablishmentId == _world.Clinic && m.ProfessionalId == _world.Professional);
        var handler = new MembershipChangedIntegrationEventHandler(_world.Context, _world.Repository, _world.UnitOfWork, _world.Recalculator, NullLogger<MembershipChangedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(
            new MembershipChangedIntegrationEvent { MembershipId = membership.Id, ProfessionalId = _world.Professional, Roles = ["practitioner"], Status = "revoked", EstablishmentId = _world.Clinic, OccurredOn = AgendaWorld.Now.AddMinutes(1) },
            CancellationToken.None);

        Values.Last().ShouldBeNull();
    }
}
