using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.Queries.GetAppointment;
using Healthy.Appointment.Application.Queries.ListMyAppointments;
using Healthy.Appointment.Application.Tests.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Shared.IntegrationEvents.Appointment;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Booking;

public sealed class CancelAndRescheduleTests
{
    private const string Secret = "SECRET-REASON-hiv-positive-0102030405";
    private readonly BookingWorld _w = new();

    [Fact]
    public async Task Given_ConfirmedAppointment_When_PatientCancels_Then_CancelledByPatientAndPeriodFreed()
    {
        var a = await _w.BookedAsync();

        var result = await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("cancelled");
        result.Value.CancelledBy.ShouldBe("patient");
        _w.Agenda.Repository.AllOccupied.ShouldNotContain(s => s.Id == a.Id);
        _w.Published<AppointmentCancelledV2IntegrationEvent>("appointment.cancelled.v2").Single().CancelledBy.ShouldBe("patient");
        _w.SystemAccess.Opened.ShouldContain(AppointmentSystemReason.WaitlistSlotRelease);
    }

    [Fact]
    public async Task Given_ReasonWithFreeText_When_Cancelling_Then_StoredButNeverInEventsLogsOrResponse()
    {
        var a = await _w.BookedAsync();

        var result = await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, Secret), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        a.CancellationReason.ShouldBe(Secret);
        System.Text.Json.JsonSerializer.Serialize(_w.Agenda.Outbox.Events.Select(e => e.Event), new System.Text.Json.JsonSerializerOptions { IncludeFields = true }).ShouldNotContain("SECRET-REASON");
        string.Join("\n", _w.Loggers.Lines).ShouldNotContain("SECRET-REASON");
        System.Text.Json.JsonSerializer.Serialize(result.Value).ShouldNotContain("SECRET-REASON");
    }

    [Fact]
    public async Task Given_ReasonOver500Characters_When_Cancelling_Then_InvalidCancellation()
    {
        var a = await _w.BookedAsync();

        var result = await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, new string('x', 501)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_cancellation");
        a.Status.ShouldBe(AppointmentStatus.Confirmed);
    }

    [Fact]
    public async Task Given_AlreadyCancelled_When_CancellingAgain_Then_InvalidTransition()
    {
        var a = await _w.BookedAsync();
        await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);

        var result = await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_transition");
    }

    [Fact]
    public async Task Given_StartedAppointment_When_Cancelling_Then_InvalidTransition()
    {
        var a = await _w.BookedAsync();
        _w.Agenda.Clock.Advance(TimeSpan.FromDays(2));

        (await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.invalid_transition");
    }

    [Fact]
    public async Task Given_OtherPatient_When_Cancelling_Then_NotFound()
    {
        var a = await _w.BookedAsync();
        _w.As(_w.Stranger);

        var result = await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.not_found");
        a.Status.ShouldBe(AppointmentStatus.Confirmed);
    }

    [Fact]
    public async Task Given_Guardian_When_CancellingDependentsAppointment_Then_Cancelled()
    {
        var a = await _w.BookedAsync(patientId: _w.Dependent);

        (await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_EstablishmentStaff_When_Cancelling_Then_CancelledByEstablishment()
    {
        var a = await _w.BookedAsync();
        _w.AsStaff("secretary");

        var result = await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);

        result.Value.CancelledBy.ShouldBe("establishment");
    }

    [Fact]
    public async Task Given_StaffOfAnotherEstablishment_When_Cancelling_Then_NotFound()
    {
        var a = await _w.BookedAsync();
        _w.AsStaff("secretary");
        _w.Agenda.Context.Use(_w.Agenda.Cabinet);

        (await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_found");
    }

    [Fact]
    public async Task Given_WaitingPatient_When_SlotReleased_Then_OfferedToThemAndEventWritten()
    {
        var a = await _w.BookedAsync();
        var waiting = WaitlistEntry.Create(_w.Stranger, _w.Stranger, _w.Professional, "Dr Koffi", null, null, AgendaWorld.Now).Value;
        _w.Waitlist.Entries.Add(waiting);

        await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);

        var offer = _w.Waitlist.Offers.Single();
        offer.PatientId.ShouldBe(_w.Stranger);
        offer.Start.ShouldBe(a.Start);
        offer.ExpiresAt.ShouldBe(AgendaWorld.Now.AddMinutes(30));
        _w.Published<SlotReleasedIntegrationEvent>("appointment.slot-released").Single().OfferId.ShouldBe(offer.Id);
    }

    [Fact]
    public async Task Given_OnlyTheCancellingPatientWaiting_When_SlotReleased_Then_NoOffer()
    {
        var a = await _w.BookedAsync();
        _w.Waitlist.Entries.Add(WaitlistEntry.Create(_w.Patient, _w.Patient, _w.Professional, "Dr Koffi", null, null, AgendaWorld.Now).Value);

        await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);

        _w.Waitlist.Offers.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_Appointment_When_ReschedulingToFreeSlotOfSameAct_Then_SamePeriodRowMovedAndEventWritten()
    {
        var a = await _w.BookedAsync();
        var newStart = _w.SlotStart.AddMinutes(60);

        var result = await _w.RescheduleHandler().HandleAsync(new RescheduleAppointmentCommand(a.Id, _w.Professional, _w.Site, _w.Act, newStart, SlotId.Create(_w.Professional, _w.Site, _w.Act, newStart)), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(a.Id);
        result.Value.Start.ShouldBe(newStart);
        _w.Agenda.Repository.AllOccupied.Single(s => s.Id == a.Id).Start.ShouldBe(newStart);
        var evt = _w.Published<AppointmentRescheduledV2IntegrationEvent>("appointment.rescheduled.v2").Single();
        evt.OldStart.ShouldBe(_w.SlotStart);
        evt.NewStart.ShouldBe(newStart);
    }

    [Fact]
    public async Task Given_Appointment_When_ReschedulingOntoOwnOverlappingPeriod_Then_Accepted()
    {
        var a = await _w.BookedAsync(start: _w.SlotStart.AddMinutes(30));
        // L'acte passe à 45 minutes : le créneau de 08:00 (08:00-08:45) recoupe le rendez-vous de 08:30 sans lui être identique.
        _w.Agenda.Repository.AllActs.RemoveAll(x => x.Id == _w.Act);
        _w.Agenda.Repository.AllActs.Add(AgendaAct.Create(_w.Act, _w.Clinic, _w.Professional, "Consultation", 45, true, false, AgendaWorld.Now, feeXof: 5000));
        var overlapping = _w.SlotStart;

        var result = await _w.RescheduleHandler().HandleAsync(new RescheduleAppointmentCommand(a.Id, _w.Professional, _w.Site, _w.Act, overlapping, SlotId.Create(_w.Professional, _w.Site, _w.Act, overlapping)), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_Appointment_When_ReschedulingToAnotherAct_Then_InvalidSlot()
    {
        var a = await _w.BookedAsync();
        _w.Agenda.AddRule(_w.Clinic, _w.Site, 2, "13:00", "15:00", [_w.Act, _w.Agenda.Act45]); // la plage propose aussi l'autre acte : seul le contrôle V3 peut refuser
        var newStart = _w.SlotStart.AddHours(5);

        var result = await _w.RescheduleHandler().HandleAsync(new RescheduleAppointmentCommand(a.Id, _w.Professional, _w.Site, _w.Agenda.Act45, newStart, SlotId.Create(_w.Professional, _w.Site, _w.Agenda.Act45, newStart)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_slot");
    }

    [Fact]
    public async Task Given_Appointment_When_ReschedulingToAnotherProfessional_Then_InvalidSlot()
    {
        var a = await _w.BookedAsync();
        var newStart = _w.SlotStart.AddMinutes(60);

        var result = await _w.RescheduleHandler().HandleAsync(new RescheduleAppointmentCommand(a.Id, _w.Agenda.Colleague, _w.Site, _w.Act, newStart, SlotId.Create(_w.Agenda.Colleague, _w.Site, _w.Act, newStart)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_slot");
    }

    [Fact]
    public async Task Given_Appointment_When_ReschedulingToSiteOfAnotherEstablishment_Then_InvalidSlot()
    {
        var a = await _w.BookedAsync();
        _w.Agenda.AddRule(_w.Agenda.Cabinet, _w.Agenda.CabinetSite, 2, "08:00", "12:00", [_w.Act]);
        var newStart = _w.SlotStart.AddMinutes(60);

        var result = await _w.RescheduleHandler().HandleAsync(new RescheduleAppointmentCommand(a.Id, _w.Professional, _w.Agenda.CabinetSite, _w.Act, newStart, SlotId.Create(_w.Professional, _w.Agenda.CabinetSite, _w.Act, newStart)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_slot");
        a.Start.ShouldBe(_w.SlotStart);
    }

    [Fact]
    public async Task Given_TakenTarget_When_Rescheduling_Then_SlotUnavailableAndNothingChanged()
    {
        var a = await _w.BookedAsync();
        var other = await _w.BookedAsync(start: _w.SlotStart.AddMinutes(30));

        var result = await _w.RescheduleHandler().HandleAsync(new RescheduleAppointmentCommand(a.Id, _w.Professional, _w.Site, _w.Act, other.Start, SlotId.Create(_w.Professional, _w.Site, _w.Act, other.Start)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.slot_unavailable");
        a.Start.ShouldBe(_w.SlotStart);
    }

    [Fact]
    public async Task Given_RaceLostAtSave_When_Rescheduling_Then_SlotUnavailableWithThreeAlternatives()
    {
        var a = await _w.BookedAsync();
        _w.Agenda.UnitOfWork.ThrowOnSave = new Healthy.Appointment.Domain.Repositories.OccupiedPeriodConflictException();
        var target = _w.SlotStart.AddMinutes(60);

        var result = await _w.RescheduleHandler().HandleAsync(new RescheduleAppointmentCommand(a.Id, _w.Professional, _w.Site, _w.Act, target, SlotId.Create(_w.Professional, _w.Site, _w.Act, target)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.slot_unavailable");
        ((System.Collections.IEnumerable)result.Error.Extensions["alternatives"]!).Cast<object>().Count().ShouldBe(3);
    }

    [Fact]
    public async Task Given_OtherPatient_When_Rescheduling_Then_NotFound()
    {
        var a = await _w.BookedAsync();
        _w.As(_w.Stranger);
        var newStart = _w.SlotStart.AddMinutes(60);

        var result = await _w.RescheduleHandler().HandleAsync(new RescheduleAppointmentCommand(a.Id, _w.Professional, _w.Site, _w.Act, newStart, SlotId.Create(_w.Professional, _w.Site, _w.Act, newStart)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.not_found");
    }

    [Fact]
    public async Task Given_CancelledAppointment_When_Rescheduling_Then_InvalidTransition()
    {
        var a = await _w.BookedAsync();
        await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);
        var newStart = _w.SlotStart.AddMinutes(60);

        var result = await _w.RescheduleHandler().HandleAsync(new RescheduleAppointmentCommand(a.Id, _w.Professional, _w.Site, _w.Act, newStart, SlotId.Create(_w.Professional, _w.Site, _w.Act, newStart)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_transition");
    }

    [Fact]
    public async Task Given_Appointments_When_ListingMineAndGettingOne_Then_ScopedToPatientAndDependents()
    {
        var mine = await _w.BookedAsync();
        var dependents = await _w.BookedAsync(patientId: _w.Dependent, start: _w.SlotStart.AddMinutes(30));
        var handler = new ListMyAppointmentsQueryHandler(_w.User, _w.Guard, _w.Guardianships, _w.Appointments, _w.Agenda.Clock);

        var all = await handler.HandleAsync(new ListMyAppointmentsQuery(null, null), CancellationToken.None);
        var onlyDependent = await handler.HandleAsync(new ListMyAppointmentsQuery("upcoming", _w.Dependent), CancellationToken.None);
        var stranger = await handler.HandleAsync(new ListMyAppointmentsQuery(null, _w.Stranger), CancellationToken.None);

        all.Value.Items.Select(i => i.Id).ShouldBe([mine.Id, dependents.Id]);
        all.Value.TotalCount.ShouldBe(2);
        onlyDependent.Value.Items.Single().Id.ShouldBe(dependents.Id);
        stranger.Error.Code.ShouldBe("appointment.patient_not_found");

        var get = new GetAppointmentQueryHandler(_w.User, _w.Guard, _w.Appointments, _w.Agenda.Clock);
        (await get.HandleAsync(new GetAppointmentQuery(mine.Id), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        _w.As(_w.Stranger);
        (await new GetAppointmentQueryHandler(_w.User, _w.Guard, _w.Appointments, _w.Agenda.Clock).HandleAsync(new GetAppointmentQuery(mine.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_found");
    }
}
