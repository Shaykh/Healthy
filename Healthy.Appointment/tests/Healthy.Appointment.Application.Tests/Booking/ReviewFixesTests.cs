using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.JoinWaitlist;
using Healthy.Appointment.Application.Commands.LeaveWaitlist;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.IntegrationEvents;
using Healthy.Appointment.Application.Queries.GetAppointment;
using Healthy.Appointment.Application.Queries.ListMyAppointments;
using Healthy.Appointment.Application.Queries.ListMyWaitlistEntries;
using Healthy.Appointment.Application.Tests.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Booking;

/// <summary>Correctifs de la revue de fin d'itération 16 (REV-16-001 à 017).</summary>
public sealed class ReviewFixesTests
{
    private readonly BookingWorld _w = new();

    private WaitlistOfferExpiryService Expiry(IWaitlistOfferService? offers = null) => new(
        new FakeWaitlistOfferGate(), _w.Waitlist, _w.Agenda.Windows, offers ?? _w.Offers, _w.SystemAccess, _w.Agenda.UnitOfWork, _w.Agenda.Clock, NullLogger<WaitlistOfferExpiryService>.Instance);

    private JoinWaitlistCommandHandler Join() => new(_w.User, _w.Guard, _w.EligibilityChecks, _w.Listings, _w.Waitlist, _w.Agenda.UnitOfWork, _w.Agenda.Clock);

    private RescheduleAppointmentCommand Move(Guid id, DateTime start) =>
        new(id, _w.Professional, _w.Site, _w.Act, start, SlotId.Create(_w.Professional, _w.Site, _w.Act, start));

    private ReleasedSlot Slot(DateTime? start = null)
    {
        var begin = start ?? _w.SlotStart;
        return new ReleasedSlot(_w.Clinic, _w.Professional, _w.Site, _w.Act, "C", "S", begin, begin.AddMinutes(30), null);
    }

    private WaitlistEntry Waiting(Guid patient, int ageHours)
    {
        var entry = WaitlistEntry.Create(patient, patient, _w.Professional, "Dr", null, null, AgendaWorld.Now.AddHours(-ageHours)).Value;
        _w.Waitlist.Entries.Add(entry);
        return entry;
    }

    private IReadOnlyList<WaitlistOffer> OpenOffers() => _w.Waitlist.Offers.Where(o => o.IsOpenAt(_w.Agenda.Clock.GetUtcNow().UtcDateTime)).ToList();

    [Fact] // REV-16-001 (RG-015, US-014 c2)
    public async Task Given_SuspensionWithoutCancellation_When_EventHandled_Then_AppointmentsKeptAndBookingRefused()
    {
        var a = await _w.BookedAsync();
        var handler = AgendaHandlers.Suspension(_w.Agenda, _w.Appointments, _w.SystemAccess);

        await handler.HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = _w.Professional, CancelUpcomingAppointments = false, OccurredOn = AgendaWorld.Now.AddMinutes(1) });

        a.Status.ShouldBe(AppointmentStatus.Confirmed);
        _w.Published<AppointmentCancelledV2IntegrationEvent>("appointment.cancelled.v2").ShouldBeEmpty();
        (await _w.BookHandler().HandleAsync(_w.Book(start: _w.SlotStart.AddMinutes(30)), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Theory] // REV-16-002
    [InlineData("practitioner")]
    [InlineData("replacement")]
    [InlineData("secretary")]
    [InlineData("reception")]
    public async Task Given_ProfessionalRole_When_Rescheduling_Then_NotFound(string role)
    {
        var a = await _w.BookedAsync();
        _w.AsStaff(role);

        var result = await _w.RescheduleHandler().HandleAsync(Move(a.Id, _w.SlotStart.AddMinutes(60)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.not_found");
        a.Start.ShouldBe(_w.SlotStart);
    }

    [Fact] // REV-16-003
    public async Task Given_ExpiredEntry_When_JoiningAgain_Then_OldEntryClosedAndNewOneCreated()
    {
        var first = (await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, null, AgendaWorld.Now.AddHours(1)), CancellationToken.None)).Value;
        _w.Agenda.Clock.Advance(TimeSpan.FromHours(2));

        var second = await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, null, null), CancellationToken.None);

        second.IsSuccess.ShouldBeTrue();
        _w.Waitlist.Entries.Single(e => e.Id == first.Id).Status.ShouldNotBe(WaitlistEntry.ActiveStatus);
    }

    [Fact] // REV-16-004 et 005
    public async Task Given_OpenOffer_When_AnotherPatientBooksThenCancels_Then_SingleOpenOfferAndSameCandidateNotifiedAgain()
    {
        Waiting(_w.Stranger, 2);
        Waiting(_w.Dependent, 1);
        await _w.Offers.OfferAsync(Slot());
        var a = await _w.BookedAsync();

        await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);

        OpenOffers().Single().PatientId.ShouldBe(_w.Stranger);
        _w.Waitlist.Offers.Count.ShouldBe(2);
        _w.Published<SlotReleasedIntegrationEvent>("appointment.slot-released").Count().ShouldBe(2);
    }

    [Fact] // REV-16-005 : après échéance, la même libération passe au suivant sans re-solliciter ; une nouvelle libération redonne droit à une offre.
    public async Task Given_ExpiredOffers_When_SameRelease_Then_NoLoop_AndNewReleaseOffersAgain()
    {
        Waiting(_w.Stranger, 2);
        Waiting(_w.Dependent, 1);
        await _w.Offers.OfferAsync(Slot());
        for (var i = 0; i < 4; i++)
        {
            _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(31));
            await Expiry().RunOnceAsync();
        }

        _w.Waitlist.Offers.Select(o => o.PatientId).ShouldBe([_w.Stranger, _w.Dependent]);

        (await _w.Offers.OfferAsync(Slot())).ShouldBeTrue();
        _w.Waitlist.Offers[^1].PatientId.ShouldBe(_w.Stranger);
    }

    [Fact] // REV-16-004 : deux offres échues du même créneau dans une passe (données antérieures au correctif).
    public async Task Given_TwoExpiredOffersOfTheSameSlot_When_TaskRuns_Then_OnlyOneNewOffer()
    {
        var first = Waiting(_w.Stranger, 3);
        var second = Waiting(_w.Dependent, 2);
        Waiting(Guid.NewGuid(), 1);
        var slotId = SlotId.Create(_w.Professional, _w.Site, _w.Act, _w.SlotStart);
        foreach (var entry in new[] { first, second })
            _w.Waitlist.Offers.Add(WaitlistOffer.Create(entry, _w.Clinic, _w.Site, _w.Act, "C", "S", _w.SlotStart, _w.SlotStart.AddMinutes(30), slotId, AgendaWorld.Now));
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(31));

        await Expiry().RunOnceAsync();

        OpenOffers().Count.ShouldBe(1);
    }

    [Fact] // REV-16-004 : l'échec d'une offre n'annule pas le reste du lot.
    public async Task Given_OneOfferFailing_When_TaskRuns_Then_TheOthersAreStillProcessed()
    {
        var entry = Waiting(_w.Stranger, 2);
        foreach (var start in new[] { _w.SlotStart, _w.SlotStart.AddMinutes(30) })
            _w.Waitlist.Offers.Add(WaitlistOffer.Create(entry, _w.Clinic, _w.Site, _w.Act, "C", "S", start, start.AddMinutes(30), SlotId.Create(_w.Professional, _w.Site, _w.Act, start), AgendaWorld.Now));
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(31));
        var failing = new Mock<IWaitlistOfferService>();
        failing.Setup(o => o.OfferAsync(It.Is<ReleasedSlot>(s => s.Start == _w.SlotStart), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        var processed = await Expiry(failing.Object).RunOnceAsync();

        processed.ShouldBe(1);
        failing.Verify(o => o.OfferAsync(It.Is<ReleasedSlot>(s => s.Start == _w.SlotStart.AddMinutes(30)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact] // REV-16-006
    public async Task Given_MinimumNoticeAlreadyPassed_When_SlotReleased_Then_NoOfferNorEvent()
    {
        Waiting(_w.Stranger, 1);
        _w.Agenda.Clock.Advance(_w.SlotStart.AddHours(-1) - AgendaWorld.Now);

        (await _w.Offers.OfferAsync(Slot())).ShouldBeFalse();

        _w.Waitlist.Offers.ShouldBeEmpty();
        _w.Published<SlotReleasedIntegrationEvent>("appointment.slot-released").ShouldBeEmpty();
    }

    [Fact] // REV-16-006
    public async Task Given_PractitionerSuspendedSinceTheOffer_When_ItExpires_Then_NoNewOffer()
    {
        Waiting(_w.Stranger, 2);
        Waiting(_w.Dependent, 1);
        await _w.Offers.OfferAsync(Slot());
        await AgendaHandlers.Suspension(_w.Agenda, _w.Appointments, _w.SystemAccess)
            .HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = _w.Professional, OccurredOn = AgendaWorld.Now.AddMinutes(1) });
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(31));

        await Expiry().RunOnceAsync();

        _w.Waitlist.Offers.Count.ShouldBe(1);
        _w.Published<SlotReleasedIntegrationEvent>("appointment.slot-released").Count().ShouldBe(1);
    }

    [Fact] // REV-16-006
    public async Task Given_RuleRemoved_When_SlotReleased_Then_NoOffer()
    {
        Waiting(_w.Stranger, 1);
        _w.Agenda.Repository.AllRules.Clear();

        (await _w.Offers.OfferAsync(Slot())).ShouldBeFalse();
    }

    [Fact] // REV-16-010
    public async Task Given_RemovedOrFulfilledEntry_When_Leaving_Then_NotFoundAndStatusKept()
    {
        var removed = Waiting(_w.Patient, 1);
        removed.Remove();
        var fulfilled = WaitlistEntry.Create(_w.Patient, _w.Patient, Guid.NewGuid(), "Dr", null, null, AgendaWorld.Now).Value;
        fulfilled.Fulfil();
        _w.Waitlist.Entries.Add(fulfilled);
        var leave = new LeaveWaitlistCommandHandler(_w.User, _w.Guard, _w.Waitlist, _w.Agenda.UnitOfWork);

        (await leave.HandleAsync(new LeaveWaitlistCommand(removed.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.waitlist_entry_not_found");
        (await leave.HandleAsync(new LeaveWaitlistCommand(fulfilled.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.waitlist_entry_not_found");
        fulfilled.Status.ShouldBe(WaitlistEntry.FulfilledStatus);
    }

    [Fact] // REV-16-010
    public async Task Given_UnknownScope_When_Listing_Then_InvalidQuery()
    {
        var result = await new ListMyAppointmentsQueryHandler(_w.User, _w.Guard, _w.Guardianships, _w.Appointments, _w.Agenda.Clock)
            .HandleAsync(new ListMyAppointmentsQuery("tomorrow", null), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_query");
    }

    [Theory] // REV-16-011
    [InlineData("patient")]
    [InlineData("secretary")]
    public async Task Given_CancellationReason_When_ReadingTheDetail_Then_ReturnedToPatientAndEstablishmentOnlyThere(string reader)
    {
        var a = await _w.BookedAsync();
        await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, "REASON-TEXT"), CancellationToken.None);
        if (reader == "secretary")
            _w.AsStaff(reader);

        var detail = await new GetAppointmentQueryHandler(_w.User, _w.Guard, _w.Appointments, _w.Agenda.Clock).HandleAsync(new GetAppointmentQuery(a.Id), CancellationToken.None);
        var list = await new ListMyAppointmentsQueryHandler(new TestPatientUser(_w.Patient), _w.Guard, _w.Guardianships, _w.Appointments, _w.Agenda.Clock)
            .HandleAsync(new ListMyAppointmentsQuery("past", null), CancellationToken.None);

        System.Text.Json.JsonSerializer.Serialize(detail.Value).ShouldContain("REASON-TEXT");
        System.Text.Json.JsonSerializer.Serialize(list.Value).ShouldNotContain("REASON-TEXT");
    }

    [Fact] // REV-16-014
    public async Task Given_SameSlot_When_Rescheduling_Then_InvalidSlotAndNoEvent()
    {
        var a = await _w.BookedAsync();

        var result = await _w.RescheduleHandler().HandleAsync(Move(a.Id, _w.SlotStart), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_slot");
        _w.Published<AppointmentRescheduledV2IntegrationEvent>("appointment.rescheduled.v2").ShouldBeEmpty();
    }

    [Fact] // REV-16-014
    public async Task Given_RaceLost_When_Rescheduling_Then_AlternativesExcludeTheOldPeriodNotTheNewOne()
    {
        var a = await _w.BookedAsync();
        _w.Agenda.UnitOfWork.ThrowOnSave = new Healthy.Appointment.Domain.Repositories.OccupiedPeriodConflictException();
        var spy = new Mock<IBookingPlanner>();
        spy.Setup(p => p.ResolveAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns<Guid, Guid, Guid, CancellationToken>((p, s, act, t) => _w.Planner.ResolveAsync(p, s, act, t));
        var target = _w.SlotStart.AddMinutes(60);
        spy.Setup(p => p.PlanAsync(It.IsAny<BookingTarget>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<Guid>(), It.IsAny<(DateTime, DateTime)?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Healthy.Shared.Domain.Common.Result.Success(new PlannedSlot(target, target.AddMinutes(30))));
        (DateTime Start, DateTime End)? excluded = null;
        spy.Setup(p => p.ListAlternativesAsync(It.IsAny<BookingTarget>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<(DateTime, DateTime)?>(), It.IsAny<CancellationToken>()))
            .Callback<BookingTarget, Guid, Guid, DateTime, (DateTime, DateTime)?, CancellationToken>((_, _, _, _, own, _) => excluded = own)
            .ReturnsAsync([]);
        var handler = new RescheduleAppointmentCommandHandler(
            _w.User, _w.Guard, _w.EligibilityChecks, spy.Object, _w.Appointments, _w.Agenda.Repository, _w.SystemAccess, _w.Offers, _w.PatientLock, _w.Agenda.Context, _w.Dispatcher, _w.Agenda.UnitOfWork,
            _w.Agenda.Recalculator, _w.Agenda.Clock, NullLogger<RescheduleAppointmentCommandHandler>.Instance);

        await handler.HandleAsync(Move(a.Id, target), CancellationToken.None);

        excluded.ShouldBe((_w.SlotStart, _w.SlotStart.AddMinutes(30)));
    }

    [Fact] // REV-16-016
    public async Task Given_OfferWhoseSlotIsAlreadyTaken_When_BookingWithIt_Then_OfferTaken()
    {
        Waiting(_w.Patient, 1);
        await _w.Offers.OfferAsync(Slot());
        var offer = _w.Waitlist.Offers.Single();
        _w.Agenda.Repository.AllOccupied.Add(OccupiedSlot.CreateForAppointment(Guid.NewGuid(), _w.Clinic, _w.Professional, _w.Site, _w.SlotStart, _w.SlotStart.AddMinutes(30)));

        var result = await _w.BookHandler().HandleAsync(_w.Book(offerId: offer.Id), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.offer_taken");
    }

    [Fact] // REV-16-017
    public async Task Given_EstablishmentWithoutOnSitePayment_When_Recomputing_Then_NoNextAvailability()
    {
        _w.Agenda.Context.Use(_w.Clinic);
        _w.Agenda.Repository.AllSettings.Add(BookingSettings.Create(_w.Clinic, 60, 2, 1, onSitePaymentAllowed: false));

        await _w.Agenda.Recalculator.RecomputeAsync(_w.Professional);

        _w.Agenda.Repository.AllNextAvailabilities.ShouldBeEmpty();
    }

    private PatientAccountDeletedIntegrationEventHandler Deletion() => new(
        _w.Appointments, _w.Agenda.Repository, _w.Waitlist, _w.Offers, _w.SystemAccess, new BookingProfileProjection(_w.Eligibility, _w.Agenda.UnitOfWork), _w.Agenda.Context, _w.Dispatcher, _w.Agenda.UnitOfWork,
        _w.Agenda.Recalculator, _w.Agenda.Clock,
        NullLogger<PatientAccountDeletedIntegrationEventHandler>.Instance);

    [Fact] // REV-16-009
    public async Task Given_DeletedAccount_When_EventHandledTwice_Then_AppointmentsCancelledEntriesClosedReasonsErasedOnce()
    {
        var upcoming = await _w.BookedAsync();
        var cancelledBefore = await _w.BookedAsync(start: _w.SlotStart.AddMinutes(30));
        await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(cancelledBefore.Id, "REASON-TEXT"), CancellationToken.None);
        var dependents = await _w.BookedAsync(patientId: _w.Dependent, start: _w.SlotStart.AddMinutes(60));
        var mine = Waiting(_w.Patient, 3);
        var other = Waiting(_w.Stranger, 2);
        var offer = WaitlistOffer.Create(mine, _w.Clinic, _w.Site, _w.Act, "C", "S", _w.SlotStart.AddMinutes(90), _w.SlotStart.AddMinutes(120),
            SlotId.Create(_w.Professional, _w.Site, _w.Act, _w.SlotStart.AddMinutes(90)), AgendaWorld.Now);
        _w.Waitlist.Offers.Add(offer);
        var message = new PatientAccountDeletedIntegrationEvent { PatientId = _w.Patient, OccurredOn = AgendaWorld.Now };

        await Deletion().HandleAsync(message);
        await Deletion().HandleAsync(message);

        upcoming.Status.ShouldBe(AppointmentStatus.Cancelled);
        upcoming.CancelledBy.ShouldBe("patient");
        cancelledBefore.CancellationReason.ShouldBeNull();
        dependents.Status.ShouldBe(AppointmentStatus.Confirmed);
        _w.Agenda.Repository.AllOccupied.ShouldNotContain(s => s.Id == upcoming.Id);
        _w.Published<AppointmentCancelledV2IntegrationEvent>("appointment.cancelled.v2").Count(e => e.AppointmentId == upcoming.Id).ShouldBe(1);
        mine.Status.ShouldBe(WaitlistEntry.RemovedStatus);
        offer.IsOpenAt(_w.Agenda.Clock.GetUtcNow().UtcDateTime).ShouldBeFalse();
        other.Status.ShouldBe(WaitlistEntry.ActiveStatus);
        _w.Published<SlotReleasedIntegrationEvent>("appointment.slot-released").Single(e => e.Start == upcoming.Start).WaitlistPatientId.ShouldBe(_w.Stranger);
        _w.SystemAccess.Opened.ShouldContain(AppointmentSystemReason.AccountDeletion);
    }

    [Fact] // REV-16-009 : un proche anonymisé avec le compte est traité comme le titulaire ; aucun des deux n'est candidat aux créneaux de l'autre.
    public async Task Given_AnonymisedDependent_When_EventHandledTwice_Then_TreatedLikeTheAccountAndNeverACandidate()
    {
        var mine = await _w.BookedAsync();
        var theirs = await _w.BookedAsync(patientId: _w.Dependent, start: _w.SlotStart.AddMinutes(60));
        var myEntry = Waiting(_w.Patient, 4);
        var theirEntry = Waiting(_w.Dependent, 3);
        var other = Waiting(_w.Stranger, 2);
        var message = new PatientAccountDeletedIntegrationEvent { PatientId = _w.Patient, AnonymisedDependentIds = [_w.Dependent], OccurredOn = AgendaWorld.Now };

        await Deletion().HandleAsync(message);
        await Deletion().HandleAsync(message);

        mine.Status.ShouldBe(AppointmentStatus.Cancelled);
        theirs.Status.ShouldBe(AppointmentStatus.Cancelled);
        _w.Agenda.Repository.AllOccupied.ShouldNotContain(s => s.Id == theirs.Id);
        _w.Published<AppointmentCancelledV2IntegrationEvent>("appointment.cancelled.v2").Count(e => e.AppointmentId == theirs.Id).ShouldBe(1);
        myEntry.Status.ShouldBe(WaitlistEntry.RemovedStatus);
        theirEntry.Status.ShouldBe(WaitlistEntry.RemovedStatus);
        other.Status.ShouldBe(WaitlistEntry.ActiveStatus);
        var released = _w.Published<SlotReleasedIntegrationEvent>("appointment.slot-released");
        released.ShouldNotBeEmpty();
        released.ShouldAllBe(e => e.WaitlistPatientId == _w.Stranger);
    }

    [Fact] // US-005 c1, US-003 c1 : les projections des contrôles de réservation sont effacées avec le compte.
    public async Task Given_DeletedAccountWithDependent_When_Handled_Then_ConsentsAndProfilesErased()
    {
        await Deletion().HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = _w.Patient, AnonymisedDependentIds = [_w.Dependent], OccurredOn = AgendaWorld.Now });

        _w.Eligibility.Consents.ShouldAllBe(c => c.PatientId == _w.Stranger);
        _w.Eligibility.Profile(_w.Patient).Erased.ShouldBeTrue();
        _w.Eligibility.Profile(_w.Dependent).MissingFields.ShouldBeNull();
        _w.Eligibility.Profile(_w.Stranger).Erased.ShouldBeFalse();
    }

    [Theory] // REV-16-007
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_ConcurrentModification_When_Saving_Then_InvalidTransition(bool cancel)
    {
        var a = await _w.BookedAsync();
        _w.Agenda.UnitOfWork.ThrowOnSave = new ConcurrentUpdateException();

        var result = cancel
            ? await _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None)
            : await _w.RescheduleHandler().HandleAsync(Move(a.Id, _w.SlotStart.AddMinutes(60)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_transition");
    }

    [Fact] // REV-16-003 : course entre deux inscriptions.
    public async Task Given_ConcurrentJoin_When_TheIndexRefuses_Then_AlreadyOnWaitlist()
    {
        _w.Agenda.UnitOfWork.ThrowOnSave = new DuplicateWaitlistEntryException();

        (await Join().HandleAsync(new JoinWaitlistCommand(_w.Professional, null, null, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.already_on_waitlist");
    }

    [Fact] // REV-16-010
    public async Task Given_PatientIdFilter_When_ListingEntries_Then_OnlyThatPersonOrNotFound()
    {
        Waiting(_w.Patient, 2);
        Waiting(_w.Dependent, 1);
        var handler = new ListMyWaitlistEntriesQueryHandler(_w.User, _w.Guardianships, _w.Waitlist, _w.Agenda.Clock);

        (await handler.HandleAsync(new ListMyWaitlistEntriesQuery(_w.Dependent), CancellationToken.None)).Value.Single().PatientId.ShouldBe(_w.Dependent);
        (await handler.HandleAsync(new ListMyWaitlistEntriesQuery(_w.Stranger), CancellationToken.None)).Error.Code.ShouldBe("appointment.patient_not_found");
    }
}
