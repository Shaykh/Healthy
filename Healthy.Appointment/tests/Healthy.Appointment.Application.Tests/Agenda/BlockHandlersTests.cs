using Healthy.Appointment.Application.Commands.BlockSlots;
using Healthy.Appointment.Application.Commands.UnblockSlots;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>CT-15-008 : blocage libre, refus avec la liste des rendez-vous (RG-045), recoupement de blocages, levée.</summary>
public sealed class BlockHandlersTests
{
    private static readonly DateTime Day = new(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);

    private readonly AgendaWorld _world = new();

    private TestUser Practitioner => new(_world.Professional, "practitioner");

    private BlockSlotsCommandHandler Blocker(TestUser user) =>
        new(_world.AccessFor(_world.Clinic, user), _world.Repository, _world.Context, _world.UnitOfWork, _world.Recalculator);

    private UnblockSlotsCommandHandler Unblocker(TestUser user) =>
        new(_world.AccessFor(_world.Clinic, user), _world.Repository, _world.UnitOfWork, _world.Recalculator);

    private BlockSlotsCommand Block(int fromHour = 8, int toHour = 12) => new(_world.Professional, Day.AddHours(fromHour), Day.AddHours(toHour), "Congrès");

    [Fact]
    public async Task Given_FreePeriod_When_Blocked_Then_BlockStoredWithItsReason()
    {
        var result = await Blocker(Practitioner).HandleAsync(Block(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Reason.ShouldBe("Congrès");
        result.Value.From.ShouldBe(Day.AddHours(8));
        result.Value.EstablishmentId.ShouldBe(_world.Clinic);
        _world.Repository.AllOccupied.Single().State.ShouldBe(OccupiedSlot.BlockedState);
        _world.UnitOfWork.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task Given_PeriodWithTwoAppointments_When_Blocked_Then_RefusedWithTheirList()
    {
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateAppointmentPeriod(_world.Clinic, _world.Professional, _world.ClinicSite, Day.AddHours(9), Day.AddHours(9.5), OccupiedSlot.BookedState));
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateAppointmentPeriod(_world.Clinic, _world.Professional, _world.ClinicSite, Day.AddHours(10), Day.AddHours(10.5), OccupiedSlot.HeldState));

        var result = await Blocker(Practitioner).HandleAsync(Block(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.block_has_appointments");
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
        System.Text.Json.JsonSerializer.Serialize(result.Error.Extensions["appointments"]).ShouldContain("2026-12-21T09:00:00Z");
        _world.Repository.AllOccupied.Count.ShouldBe(2);
        _world.UnitOfWork.Saves.ShouldBe(0);
    }

    [Fact]
    public async Task Given_ExistingBlock_When_BlockingAnOverlappingPeriod_Then_BlockOverlap()
    {
        await Blocker(Practitioner).HandleAsync(Block(8, 12), CancellationToken.None);

        var result = await Blocker(Practitioner).HandleAsync(Block(11, 14), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.block_overlap");
    }

    [Fact]
    public async Task Given_ExclusionConstraintHitByAnotherEstablishment_When_Saved_Then_BlockOverlap()
    {
        _world.UnitOfWork.ThrowOnSave = new OccupiedPeriodConflictException();

        var result = await Blocker(Practitioner).HandleAsync(Block(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.block_overlap");
    }

    [Fact]
    public async Task Given_EndNotAfterStart_When_Blocked_Then_InvalidBlock()
    {
        var result = await Blocker(Practitioner).HandleAsync(Block(12, 8), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_block");
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public async Task Given_Colleague_When_Blocking_Then_ForbiddenAndAForeignProfessionalIsNotFound()
    {
        (await Blocker(new TestUser(_world.Colleague, "practitioner")).HandleAsync(Block(), CancellationToken.None)).Error.Code.ShouldBe("appointment.agenda_not_allowed");
        (await Blocker(new TestUser(null, "secretary")).HandleAsync(Block() with { ProfessionalId = Guid.NewGuid() }, CancellationToken.None)).Error.Code.ShouldBe("appointment.professional_not_found");
    }

    [Fact]
    public async Task Given_Block_When_Lifted_Then_RemovedAndTheSlotsComeBack()
    {
        var created = await Blocker(Practitioner).HandleAsync(Block(), CancellationToken.None);

        var lifted = await Unblocker(Practitioner).HandleAsync(new UnblockSlotsCommand(created.Value.Id), CancellationToken.None);

        lifted.IsSuccess.ShouldBeTrue();
        _world.Repository.AllOccupied.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_UnknownBookedOrColleagueBlock_When_Lifted_Then_NotFoundOrForbidden()
    {
        var booked = OccupiedSlot.CreateAppointmentPeriod(_world.Clinic, _world.Professional, _world.ClinicSite, Day.AddHours(9), Day.AddHours(10), OccupiedSlot.BookedState);
        _world.Repository.AllOccupied.Add(booked);
        var created = await Blocker(Practitioner).HandleAsync(Block(13, 14), CancellationToken.None);

        (await Unblocker(Practitioner).HandleAsync(new UnblockSlotsCommand(Guid.NewGuid()), CancellationToken.None)).Error.Code.ShouldBe("appointment.block_not_found");
        (await Unblocker(Practitioner).HandleAsync(new UnblockSlotsCommand(booked.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.block_not_found");
        (await Unblocker(new TestUser(_world.Colleague, "practitioner")).HandleAsync(new UnblockSlotsCommand(created.Value.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.agenda_not_allowed");
    }

    [Fact]
    public async Task Given_BlockOfAnotherEstablishment_When_Lifted_Then_NotFound()
    {
        var foreign = OccupiedSlot.CreateBlock(_world.Cabinet, _world.Professional, Day.AddHours(8), Day.AddHours(9), null).Value;
        _world.Repository.AllOccupied.Add(foreign);

        (await Unblocker(Practitioner).HandleAsync(new UnblockSlotsCommand(foreign.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.block_not_found");
    }

    [Fact]
    public void Given_EmptyIdentifiers_When_Validated_Then_Rejected()
    {
        new BlockSlotsCommandValidator().Validate(new BlockSlotsCommand(Guid.Empty, Day, Day.AddHours(1), null)).IsValid.ShouldBeFalse();
        new UnblockSlotsCommandValidator().Validate(new UnblockSlotsCommand(Guid.Empty)).IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ReasonOver500Characters_When_Blocked_Then_InvalidBlockFromTheDomain()
    {
        var result = await Blocker(Practitioner).HandleAsync(new BlockSlotsCommand(_world.Professional, Day.AddHours(8), Day.AddHours(10), new string('x', 501)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_block");
    }
}
