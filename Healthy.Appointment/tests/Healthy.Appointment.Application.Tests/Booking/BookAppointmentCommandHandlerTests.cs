using Healthy.Appointment.Application.Tests.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.IntegrationEvents.Appointment;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Booking;

public sealed class BookAppointmentCommandHandlerTests
{
    private readonly BookingWorld _w = new();

    [Fact]
    public async Task Given_FreeSlot_When_PatientBooksOnSite_Then_ConfirmedWithOccupiedPeriodAndEvent()
    {
        var result = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("confirmed");
        result.Value.Code.ShouldStartWith("RV-");
        result.Value.PatientId.ShouldBe(_w.Patient);
        result.Value.AmountXof.ShouldBe(5000);
        _w.Agenda.Repository.AllOccupied.Single(s => s.Id == result.Value.Id).State.ShouldBe(OccupiedSlot.BookedState);
        var evt = _w.Published<AppointmentBookedIntegrationEvent>("appointment.booked").Single();
        evt.BookedByPatientId.ShouldBe(_w.Patient);
        evt.EstablishmentId.ShouldBe(_w.Clinic);
        _w.PatientLock.Acquired.ShouldBe(1);
        _w.PatientLock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task Given_Dependent_When_GuardianBooks_Then_BookedForDependentByGuardian()
    {
        var result = await _w.BookHandler().HandleAsync(_w.Book(patientId: _w.Dependent), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.PatientId.ShouldBe(_w.Dependent);
        result.Value.BookedByPatientId.ShouldBe(_w.Patient);
    }

    [Fact]
    public async Task Given_Stranger_When_PatientBooksForThem_Then_PatientNotFound()
    {
        var result = await _w.BookHandler().HandleAsync(_w.Book(patientId: _w.Stranger), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("appointment.patient_not_found");
        _w.Appointments.All.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_Staff_When_Booking_Then_BookingNotAllowed()
    {
        _w.AsStaff("secretary");

        var result = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.booking_not_allowed");
    }

    [Fact]
    public async Task Given_OnlinePayment_When_Booking_Then_PaymentModeUnavailable()
    {
        var result = await _w.BookHandler().HandleAsync(_w.Book(paymentMode: "online"), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.payment_mode_unavailable");
    }

    [Fact]
    public async Task Given_ForgedSlotId_When_Booking_Then_InvalidSlot()
    {
        var result = await _w.BookHandler().HandleAsync(_w.Book(slotId: Guid.NewGuid()), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_slot");
    }

    [Fact]
    public async Task Given_StartOffTheGrid_When_Booking_Then_InvalidSlot()
    {
        var result = await _w.BookHandler().HandleAsync(_w.Book(start: _w.SlotStart.AddMinutes(10)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_slot");
    }

    [Fact]
    public async Task Given_SlotBeforeMinimalNotice_When_Booking_Then_NotBookable()
    {
        _w.Agenda.Clock.Advance(TimeSpan.FromHours(25)); // mardi 07:00 : le créneau de 08:00 est dans le délai minimal de 2 h

        var result = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_SlotAlreadyTaken_When_AnotherPatientBooks_Then_SlotUnavailableWithThreeAlternatives()
    {
        (await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        _w.As(_w.Stranger);

        var result = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.slot_unavailable");
        var starts = ((System.Collections.IEnumerable)result.Error.Extensions["alternatives"]!).Cast<object>()
            .Select(o => (DateTime)o.GetType().GetProperty("start")!.GetValue(o)!).ToList();
        starts.Count.ShouldBe(3);
        starts.ShouldNotContain(_w.SlotStart);
    }

    [Fact]
    public async Task Given_RaceLostAtSave_When_Booking_Then_SlotUnavailable()
    {
        _w.Agenda.UnitOfWork.ThrowOnSave = new OccupiedPeriodConflictException();

        var result = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.slot_unavailable");
        // US-031 c1 : le perdant d'une course reçoit les trois créneaux suivants du même acte, calculés après l'échec de l'écriture.
        var starts = ((System.Collections.IEnumerable)result.Error.Extensions["alternatives"]!).Cast<object>()
            .Select(o => (DateTime)o.GetType().GetProperty("start")!.GetValue(o)!).ToList();
        starts.Count.ShouldBe(3);
        starts.ShouldNotContain(_w.SlotStart);
        starts.ShouldBe(starts.OrderBy(x => x).ToList());
        starts.ShouldAllBe(x => x > _w.SlotStart);
    }

    [Fact]
    public async Task Given_ThreeUpcomingWithPractitioner_When_BookingAFourth_Then_TooManyUpcoming()
    {
        for (var i = 0; i < 3; i++)
            (await _w.BookHandler().HandleAsync(_w.Book(start: _w.SlotStart.AddMinutes(30 * i)), CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var result = await _w.BookHandler().HandleAsync(_w.Book(start: _w.SlotStart.AddMinutes(90)), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.too_many_upcoming");
    }

    [Fact]
    public async Task Given_ThreeUpcoming_When_OneIsCancelled_Then_FourthAllowed()
    {
        var first = await _w.BookedAsync();
        await _w.BookedAsync(start: _w.SlotStart.AddMinutes(30));
        await _w.BookedAsync(start: _w.SlotStart.AddMinutes(60));
        (await _w.CancelHandler().HandleAsync(new(first.Id, null), CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var result = await _w.BookHandler().HandleAsync(_w.Book(start: _w.SlotStart.AddMinutes(90)), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_PatientBusyWithAnotherPractitioner_When_BookingOverlap_Then_PatientOverlap()
    {
        _w.Appointments.All.Add(Healthy.Appointment.Domain.Aggregates.Appointment.Book(
            Guid.NewGuid(), _w.Agenda.Cabinet, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _w.Patient, _w.Patient, _w.SlotStart.AddMinutes(10), _w.SlotStart.AddMinutes(40),
            "on_site", "first", 0, "x", "y", "z", 24, "RV-AAAAAA", AgendaWorld.Now).Value);

        var result = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.patient_overlap");
    }

    [Fact]
    public async Task Given_PatientOverlapRaisedByConstraint_When_Saving_Then_PatientOverlap()
    {
        _w.Agenda.UnitOfWork.ThrowOnSave = new PatientPeriodConflictException();

        (await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None)).Error.Code.ShouldBe("appointment.patient_overlap");
    }

    [Fact]
    public async Task Given_UnpublishedPractitioner_When_Booking_Then_NotBookable()
    {
        _w.Publish(professional: false);

        (await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_UnpublishedEstablishment_When_Booking_Then_NotBookable()
    {
        _w.Publish(establishment: false);

        (await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_NoListingReceived_When_Booking_Then_NotBookable()
    {
        _w.Listings.All.Clear();

        (await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_SuspendedPractitioner_When_Booking_Then_NotBookable()
    {
        var state = ProfessionalState.Create(_w.Professional);
        state.ApplySuspension(null, AgendaWorld.Now);
        _w.Agenda.Repository.AllStates.Add(state);

        (await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_ActNotBookableOnline_When_Booking_Then_NotBookable()
    {
        var act = _w.Agenda.Repository.AllActs.Single(a => a.Id == _w.Act);
        act.Apply(_w.Professional, "Consultation", 30, false, false, AgendaWorld.Now.AddMinutes(1));

        (await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None)).Error.Code.ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_OpenOffer_When_PatientBooksOfferedSlot_Then_OfferConsumedAndEntryFulfilled()
    {
        var entry = WaitlistEntry.Create(_w.Patient, _w.Patient, _w.Professional, "Dr Koffi", null, null, AgendaWorld.Now).Value;
        _w.Waitlist.Entries.Add(entry);
        var offer = WaitlistOffer.Create(entry, _w.Clinic, _w.Site, _w.Act, "Consultation", "Site", _w.SlotStart, _w.SlotStart.AddMinutes(30), SlotId.Create(_w.Professional, _w.Site, _w.Act, _w.SlotStart), AgendaWorld.Now);
        _w.Waitlist.Offers.Add(offer);

        var result = await _w.BookHandler().HandleAsync(_w.Book(offerId: offer.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        offer.Status.ShouldBe(WaitlistOffer.ConsumedStatus);
        entry.Status.ShouldBe(WaitlistEntry.FulfilledStatus);
    }

    [Fact]
    public async Task Given_ExpiredOrConsumedOrUnknownOffer_When_Booking_Then_RefusedWithStableCodes()
    {
        var entry = WaitlistEntry.Create(_w.Patient, _w.Patient, _w.Professional, "Dr Koffi", null, null, AgendaWorld.Now).Value;
        var slotId = SlotId.Create(_w.Professional, _w.Site, _w.Act, _w.SlotStart);
        var expired = WaitlistOffer.Create(entry, _w.Clinic, _w.Site, _w.Act, "C", "S", _w.SlotStart, _w.SlotStart.AddMinutes(30), slotId, AgendaWorld.Now.AddHours(-1));
        var consumed = WaitlistOffer.Create(entry, _w.Clinic, _w.Site, _w.Act, "C", "S", _w.SlotStart, _w.SlotStart.AddMinutes(30), slotId, AgendaWorld.Now);
        consumed.Consume();
        _w.Waitlist.Offers.AddRange([expired, consumed]);

        (await _w.BookHandler().HandleAsync(_w.Book(offerId: expired.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.offer_expired");
        (await _w.BookHandler().HandleAsync(_w.Book(offerId: consumed.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.offer_taken");
        (await _w.BookHandler().HandleAsync(_w.Book(offerId: Guid.NewGuid()), CancellationToken.None)).Error.Code.ShouldBe("appointment.offer_not_found");
    }
}
