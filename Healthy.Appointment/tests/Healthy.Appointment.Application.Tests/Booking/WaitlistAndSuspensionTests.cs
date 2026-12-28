using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.JoinWaitlist;
using Healthy.Appointment.Application.Commands.LeaveWaitlist;
using Healthy.Appointment.Application.IntegrationEvents;
using Healthy.Appointment.Application.Queries.GetAgenda;
using Healthy.Appointment.Application.Queries.GetBookingConditions;
using Healthy.Appointment.Application.Queries.GetWaitlistOffer;
using Healthy.Appointment.Application.Queries.ListMyWaitlistEntries;
using Healthy.Appointment.Application.Tests.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Booking;

public sealed class WaitlistAndSuspensionTests
{
    private readonly BookingWorld _w = new();

    private JoinWaitlistCommandHandler Join() => new(_w.User, _w.Guard, _w.EligibilityChecks, _w.Listings, _w.Waitlist, _w.Agenda.UnitOfWork, _w.Agenda.Clock);

    private WaitlistOfferExpiryService Expiry() => new(
        new FakeWaitlistOfferGate(), _w.Waitlist, _w.Agenda.Windows, _w.Offers, _w.SystemAccess, _w.Agenda.UnitOfWork, _w.Agenda.Clock, NullLogger<WaitlistOfferExpiryService>.Instance);

    [Fact]
    public async Task Given_PublishedPractitioner_When_Joining_Then_EntryCreatedAndSecondJoinRefused()
    {
        var first = await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, null, null), CancellationToken.None);
        var second = await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, null, null), CancellationToken.None);

        first.IsSuccess.ShouldBeTrue();
        first.Value.ProfessionalDisplayName.ShouldBe("Dr Koffi");
        second.Error.Code.ShouldBe("appointment.already_on_waitlist");
    }

    [Fact]
    public async Task Given_InvertedWindow_When_Joining_Then_InvalidWaitlistWindow()
    {
        var result = await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, AgendaWorld.Now.AddDays(5), AgendaWorld.Now.AddDays(2)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_waitlist_window");
    }

    [Fact]
    public async Task Given_StrangerOrUnpublished_When_Joining_Then_NotFoundOrNotBookable()
    {
        (await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, _w.Stranger, null, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.patient_not_found");
        _w.Publish(professional: false);
        (await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, null, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_Entry_When_LeavingByOtherPatient_Then_NotFoundThenRemovedByOwner()
    {
        var entry = (await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, null, null), CancellationToken.None)).Value;
        _w.As(_w.Stranger);
        var leave = new LeaveWaitlistCommandHandler(_w.User, _w.Guard, _w.Waitlist, _w.Agenda.UnitOfWork);
        (await leave.HandleAsync(new LeaveWaitlistCommand(entry.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.waitlist_entry_not_found");

        _w.As(_w.Patient);
        (await new LeaveWaitlistCommandHandler(_w.User, _w.Guard, _w.Waitlist, _w.Agenda.UnitOfWork).HandleAsync(new LeaveWaitlistCommand(entry.Id), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        _w.Waitlist.Entries.Single().Status.ShouldBe(WaitlistEntry.RemovedStatus);
        var mine = await new ListMyWaitlistEntriesQueryHandler(_w.User, _w.Guardianships, _w.Waitlist, _w.Agenda.Clock).HandleAsync(new ListMyWaitlistEntriesQuery(), CancellationToken.None);
        mine.Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TwoWaiting_When_SlotReleased_Then_OnlyTheOldestGetsAnOffer()
    {
        var older = WaitlistEntry.Create(_w.Stranger, _w.Stranger, _w.Professional, "Dr", null, null, AgendaWorld.Now.AddHours(-2)).Value;
        var newer = WaitlistEntry.Create(_w.Dependent, _w.Patient, _w.Professional, "Dr", null, null, AgendaWorld.Now.AddHours(-1)).Value;
        _w.Waitlist.Entries.AddRange([newer, older]);
        var slot = new ReleasedSlot(_w.Clinic, _w.Professional, _w.Site, _w.Act, "C", "S", _w.SlotStart, _w.SlotStart.AddMinutes(30), null);

        (await _w.Offers.OfferAsync(slot)).ShouldBeTrue();
        (await _w.Offers.OfferAsync(slot)).ShouldBeFalse(); // jamais deux offres ouvertes pour un créneau
        _w.Waitlist.Offers[0].Expire();
        (await _w.Offers.OfferAsync(slot)).ShouldBeTrue();
        _w.Waitlist.Offers[1].Expire();
        (await _w.Offers.OfferAsync(slot)).ShouldBeFalse();

        _w.Waitlist.Offers.Select(o => o.PatientId).ShouldBe([_w.Stranger, _w.Dependent]);
        _w.Waitlist.Offers[1].RecipientPatientId.ShouldBe(_w.Patient);
    }

    [Fact]
    public async Task Given_WindowNotContainingSlot_When_SlotReleased_Then_NoOffer()
    {
        _w.Waitlist.Entries.Add(WaitlistEntry.Create(_w.Stranger, _w.Stranger, _w.Professional, "Dr", AgendaWorld.Now.AddDays(10), null, AgendaWorld.Now).Value);

        (await _w.Offers.OfferAsync(new ReleasedSlot(_w.Clinic, _w.Professional, _w.Site, _w.Act, "C", "S", _w.SlotStart, _w.SlotStart.AddMinutes(30), null))).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ExpiredOfferAndFreeSlot_When_TaskRuns_Then_ExpiredAndNextCandidateOffered()
    {
        var first = WaitlistEntry.Create(_w.Stranger, _w.Stranger, _w.Professional, "Dr", null, null, AgendaWorld.Now.AddHours(-2)).Value;
        var second = WaitlistEntry.Create(_w.Dependent, _w.Patient, _w.Professional, "Dr", null, null, AgendaWorld.Now.AddHours(-1)).Value;
        _w.Waitlist.Entries.AddRange([first, second]);
        await _w.Offers.OfferAsync(new ReleasedSlot(_w.Clinic, _w.Professional, _w.Site, _w.Act, "C", "S", _w.SlotStart, _w.SlotStart.AddMinutes(30), null));

        (await Expiry().RunOnceAsync()).ShouldBe(0);
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(31));
        (await Expiry().RunOnceAsync()).ShouldBe(1);

        _w.Waitlist.Offers[0].Status.ShouldBe(WaitlistOffer.ExpiredStatus);
        _w.Waitlist.Offers[1].PatientId.ShouldBe(_w.Dependent);
        _w.Waitlist.Offers[1].IsOpenAt(_w.Agenda.Clock.GetUtcNow().UtcDateTime).ShouldBeTrue();
        _w.SystemAccess.Opened.ShouldContain(AppointmentSystemReason.WaitlistOfferTask);
    }

    [Fact]
    public async Task Given_ExpiredOfferAndSlotNowTaken_When_TaskRuns_Then_NoNewOffer()
    {
        _w.Waitlist.Entries.Add(WaitlistEntry.Create(_w.Stranger, _w.Stranger, _w.Professional, "Dr", null, null, AgendaWorld.Now.AddHours(-2)).Value);
        _w.Waitlist.Entries.Add(WaitlistEntry.Create(_w.Dependent, _w.Patient, _w.Professional, "Dr", null, null, AgendaWorld.Now.AddHours(-1)).Value);
        await _w.Offers.OfferAsync(new ReleasedSlot(_w.Clinic, _w.Professional, _w.Site, _w.Act, "C", "S", _w.SlotStart, _w.SlotStart.AddMinutes(30), null));
        _w.Agenda.Repository.AllOccupied.Add(OccupiedSlot.CreateForAppointment(Guid.NewGuid(), _w.Clinic, _w.Professional, _w.Site, _w.SlotStart, _w.SlotStart.AddMinutes(30)));
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(31));

        await Expiry().RunOnceAsync();

        _w.Waitlist.Offers.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_Offer_When_ReadingIt_Then_RecipientSeesItAndStrangerDoesNot_AndExpiredOrTakenAreRefused()
    {
        var entry = WaitlistEntry.Create(_w.Dependent, _w.Patient, _w.Professional, "Dr", null, null, AgendaWorld.Now).Value;
        _w.Waitlist.Entries.Add(entry);
        await _w.Offers.OfferAsync(new ReleasedSlot(_w.Clinic, _w.Professional, _w.Site, _w.Act, "C", "S", _w.SlotStart, _w.SlotStart.AddMinutes(30), null));
        var offer = _w.Waitlist.Offers.Single();
        GetWaitlistOfferQueryHandler Handler() => new(_w.User, _w.Guard, _w.Waitlist, _w.Agenda.Windows, _w.Agenda.Clock);

        (await Handler().HandleAsync(new GetWaitlistOfferQuery(offer.Id), CancellationToken.None)).Value.Slot.SlotId.ShouldBe(offer.SlotId);
        _w.As(_w.Stranger);
        (await Handler().HandleAsync(new GetWaitlistOfferQuery(offer.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.offer_not_found");

        _w.As(_w.Patient);
        _w.Agenda.Repository.AllOccupied.Add(OccupiedSlot.CreateForAppointment(Guid.NewGuid(), _w.Clinic, _w.Professional, _w.Site, _w.SlotStart, _w.SlotStart.AddMinutes(30)));
        (await Handler().HandleAsync(new GetWaitlistOfferQuery(offer.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.offer_taken");
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(31));
        (await Handler().HandleAsync(new GetWaitlistOfferQuery(offer.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.offer_expired");
    }

    [Fact]
    public async Task Given_OfferToAnother_When_ABookerTakesTheSlotWithoutOffer_Then_OfferIsNotExclusive()
    {
        var entry = WaitlistEntry.Create(_w.Stranger, _w.Stranger, _w.Professional, "Dr", null, null, AgendaWorld.Now).Value;
        _w.Waitlist.Entries.Add(entry);
        await _w.Offers.OfferAsync(new ReleasedSlot(_w.Clinic, _w.Professional, _w.Site, _w.Act, "C", "S", _w.SlotStart, _w.SlotStart.AddMinutes(30), null));

        var booked = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        booked.IsSuccess.ShouldBeTrue();
        _w.Waitlist.Offers.Single().Status.ShouldBe(WaitlistOffer.OpenStatus);
    }

    [Fact]
    public async Task Given_ProfessionalSuspended_When_EventHandled_Then_UpcomingAppointmentsCancelledByEstablishment()
    {
        var a = await _w.BookedAsync();
        var handler = AgendaHandlers.Suspension(_w.Agenda, _w.Appointments, _w.SystemAccess);

        await handler.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = _w.Professional, Until = null, CancelUpcomingAppointments = true, OccurredOn = AgendaWorld.Now.AddMinutes(1) });

        a.Status.ShouldBe(AppointmentStatus.Cancelled);
        a.CancelledBy.ShouldBe("establishment");
        _w.Agenda.Repository.AllOccupied.ShouldNotContain(s => s.Id == a.Id);
        _w.Published<AppointmentCancelledV2IntegrationEvent>("appointment.cancelled.v2").Single().CancelledBy.ShouldBe("establishment");
    }

    [Fact]
    public async Task Given_ProfessionalWithoutAnyAvailabilityRuleLeft_When_Suspended_Then_TheirAppointmentsAreStillCancelled()
    {
        var a = await _w.BookedAsync();
        _w.Agenda.Repository.AllRules.Clear(); // la plage a été supprimée depuis la réservation : la vue des plages ne connaît plus l'établissement
        var handler = AgendaHandlers.Suspension(_w.Agenda, _w.Appointments, _w.SystemAccess);

        await handler.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = _w.Professional, Until = null, CancelUpcomingAppointments = true, OccurredOn = AgendaWorld.Now.AddMinutes(1) });

        a.Status.ShouldBe(AppointmentStatus.Cancelled);
        a.CancelledBy.ShouldBe("establishment");
        _w.SystemAccess.Opened.ShouldContain(AppointmentSystemReason.ProfessionalSuspension);
    }

    [Fact]
    public async Task Given_EstablishmentSuspendedWithCancellation_When_EventHandled_Then_AppointmentsCancelledAndBookingRefused()
    {
        var a = await _w.BookedAsync();
        var canceller = new UpcomingAppointmentsCanceller(_w.Appointments, _w.Agenda.Repository, _w.Dispatcher, _w.Agenda.UnitOfWork, _w.Agenda.Clock, NullLogger<UpcomingAppointmentsCanceller>.Instance);
        var handler = new EstablishmentSuspendedIntegrationEventHandler(_w.Agenda.Context, _w.Agenda.Repository, canceller, _w.Agenda.UnitOfWork, _w.Agenda.Recalculator, NullLogger<EstablishmentSuspendedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new EstablishmentSuspendedIntegrationEvent { EstablishmentId = _w.Clinic, CancelUpcomingAppointments = true, OccurredOn = AgendaWorld.Now.AddMinutes(1) });

        a.Status.ShouldBe(AppointmentStatus.Cancelled);
        (await _w.BookHandler().HandleAsync(_w.Book(start: _w.SlotStart.AddMinutes(30)), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_EstablishmentSuspendedWithoutCancellation_When_EventHandled_Then_AppointmentsKept()
    {
        var a = await _w.BookedAsync();
        var canceller = new UpcomingAppointmentsCanceller(_w.Appointments, _w.Agenda.Repository, _w.Dispatcher, _w.Agenda.UnitOfWork, _w.Agenda.Clock, NullLogger<UpcomingAppointmentsCanceller>.Instance);
        var handler = new EstablishmentSuspendedIntegrationEventHandler(_w.Agenda.Context, _w.Agenda.Repository, canceller, _w.Agenda.UnitOfWork, _w.Agenda.Recalculator, NullLogger<EstablishmentSuspendedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new EstablishmentSuspendedIntegrationEvent { EstablishmentId = _w.Clinic, CancelUpcomingAppointments = false, OccurredOn = AgendaWorld.Now.AddMinutes(1) });

        a.Status.ShouldBe(AppointmentStatus.Confirmed);
    }

    [Fact]
    public async Task Given_ListingEvents_When_Handled_Then_ProjectedAndOlderEventIgnored()
    {
        _w.Listings.All.Clear();
        var handler = new ListingChangedIntegrationEventHandler(_w.Listings, _w.Agenda.UnitOfWork, NullLogger<ListingChangedIntegrationEventHandler>.Instance);
        var id = Guid.NewGuid();

        await handler.HandleAsync(new DirectoryListingChangedIntegrationEvent { Kind = "professional", TargetId = id, DisplayName = "A", Published = true, OccurredOn = AgendaWorld.Now });
        await handler.HandleAsync(new DirectoryListingChangedIntegrationEvent { Kind = "professional", TargetId = id, DisplayName = "B", Published = false, OccurredOn = AgendaWorld.Now.AddMinutes(-5) });
        _w.Listings.All.Single().Published.ShouldBeTrue();
        await handler.HandleAsync(new DirectoryListingChangedIntegrationEvent { Kind = "professional", TargetId = id, DisplayName = "B", Published = false, OccurredOn = AgendaWorld.Now.AddMinutes(5) });

        _w.Listings.All.Single().Published.ShouldBeFalse();
        _w.Listings.All.Single().DisplayName.ShouldBe("B");
    }

    [Fact]
    public async Task Given_Act_When_ReadingConditions_Then_OnSiteOnlyWithFeeAndCancellationDelay()
    {
        var handler = new GetBookingConditionsQueryHandler(_w.Planner);

        var result = await handler.HandleAsync(new GetBookingConditionsQuery(_w.Professional, _w.Site, _w.Act), CancellationToken.None);

        result.Value.PaymentModes.ShouldBe(["on_site"]);
        result.Value.FeeXof.ShouldBe(5000);
        result.Value.DurationMinutes.ShouldBe(30);
        result.Value.FreeCancellationHours.ShouldBe(24);
        (await handler.HandleAsync(new GetBookingConditionsQuery(null, _w.Site, _w.Act), CancellationToken.None)).Error.Code.ShouldBe("appointment.invalid_slot_query");
        _w.Publish(professional: false);
        (await handler.HandleAsync(new GetBookingConditionsQuery(_w.Professional, _w.Site, _w.Act), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_BookedAppointmentAndBlock_When_ReadingAgenda_Then_AppointmentsReturnedAndBlockUnblockWarnsWithAppointmentId()
    {
        var a = await _w.BookedAsync();
        _w.AsStaff("secretary");
        var from = _w.SlotStart.Date;

        var agenda = await new GetAgendaQueryHandler(_w.Agenda.AccessFor(_w.Clinic, (TestUser)_w.User), _w.Agenda.Repository, _w.Appointments, _w.Agenda.Options, _w.Agenda.Clock)
            .HandleAsync(new GetAgendaQuery(null, null, from, from.AddDays(2)), CancellationToken.None);

        agenda.Value.Appointments.Single().Id.ShouldBe(a.Id);
        agenda.Value.Appointments.Single().Code.ShouldBe(a.Code);

        // RG-045 : le blocage d'une période qui contient un rendez-vous réel liste son identifiant.
        var access = _w.Agenda.AccessFor(_w.Clinic, (TestUser)_w.User);
        var block = await new Healthy.Appointment.Application.Commands.BlockSlots.BlockSlotsCommandHandler(access, _w.Agenda.Repository, _w.Agenda.Context, _w.Agenda.UnitOfWork, _w.Agenda.Recalculator)
            .HandleAsync(new(_w.Professional, from, from.AddDays(2), null), CancellationToken.None);
        block.IsFailure.ShouldBeTrue();
        block.Error.Code.ShouldBe("appointment.block_has_appointments");
        System.Text.Json.JsonSerializer.Serialize(block.Error.Extensions).ShouldContain(a.Id.ToString());
    }
}
