using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.IntegrationEvents;
using Healthy.Appointment.Application.Queries.GetBookingConditions;
using Healthy.Appointment.Application.Tests.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Booking;

/// <summary>Paiement en ligne (itération 17, D4, D5, D6, D9, D10 ; CT-17-001, 006 à 009, 012, 013). Horloge injectée : lundi 14/12/2026 06:00 UTC, créneau le lendemain à 08:00.</summary>
public sealed class OnlinePaymentTests
{
    private readonly BookingWorld _w = new();

    public OnlinePaymentTests() => _w.Agenda.Booking.Value.OnlinePaymentEnabled = true;

    private sealed class PassThroughGate(FakeAppointmentRepository appointments) : IPaymentHoldGate
    {
        public Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default) => work(cancellationToken);

        public Task LockAsync(Guid appointmentId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> TryLockExpiredHoldAsync(Guid appointmentId, DateTime now, CancellationToken cancellationToken = default) =>
            Task.FromResult(appointments.All.Any(a => a.Id == appointmentId && a.Status == AppointmentStatus.PendingPayment && a.HoldExpiresAt <= now));
    }

    private PaymentHoldExpiryService Expiry() => new(
        new PassThroughGate(_w.Appointments), _w.Appointments, _w.Agenda.Repository, _w.Offers, _w.SystemAccess, _w.Agenda.Context, _w.Dispatcher, _w.Agenda.UnitOfWork,
        _w.Agenda.Recalculator, _w.Agenda.Clock, NullLogger<PaymentHoldExpiryService>.Instance);

    private PaymentSucceededIntegrationEventHandler Success() => new(
        new PassThroughGate(_w.Appointments), _w.Appointments, _w.Agenda.Repository, _w.Waitlist, _w.Eligibility, _w.PatientLock, _w.SystemAccess, _w.Agenda.Context, _w.Dispatcher, _w.Agenda.UnitOfWork,
        _w.Agenda.Recalculator, _w.Agenda.Clock, new Logger<PaymentSucceededIntegrationEventHandler>(_w.Loggers));

    private static PaymentSucceededIntegrationEvent Succeeded(AppointmentAggregate a, Guid? paymentId = null) => new()
    {
        PaymentId = paymentId ?? Guid.NewGuid(),
        AppointmentId = a.Id,
        PatientId = a.PatientId,
        BookedByPatientId = a.BookedByPatientId,
        AmountXof = a.OnlineAmountXof ?? 0,
        Channel = "orange",
        ProviderReference = "provider-reference-secret",
        EstablishmentId = a.EstablishmentId
    };

    private async Task<AppointmentAggregate> PendingAsync(DateTime? start = null, Guid? patientId = null)
    {
        var result = await _w.BookHandler().HandleAsync(_w.Book(patientId, start, "online"), CancellationToken.None);
        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Code : string.Empty);
        return _w.Appointments.All.Single(a => a.Id == result.Value.Id);
    }

    private OccupiedSlot? SlotOf(AppointmentAggregate a) => _w.Agenda.Repository.AllOccupied.SingleOrDefault(s => s.Id == a.Id);

    private void Deposit(int amount)
    {
        _w.Agenda.Repository.AllActs.RemoveAll(a => a.Id == _w.Act);
        _w.Agenda.Repository.AllActs.Add(AgendaAct.Create(_w.Act, _w.Clinic, _w.Professional, "Consultation", 30, true, false, AgendaWorld.Now, feeXof: 5000, depositXof: amount));
    }

    private Task<Healthy.Shared.Domain.Common.Result<Healthy.Appointment.Application.DTOs.AppointmentResponse>> CancelAsync(AppointmentAggregate a) =>
        _w.CancelHandler().HandleAsync(new CancelAppointmentCommand(a.Id, null), CancellationToken.None);

    private AppointmentCancelledV2IntegrationEvent Cancelled() => _w.Published<AppointmentCancelledV2IntegrationEvent>("appointment.cancelled.v2").Single();

    private string UnappliedReason() => _w.Published<AppointmentPaymentUnappliedIntegrationEvent>("appointment.payment-unapplied").Single().ReasonCode;

    // ----- Réservation (CT-17-001, 008, 009)

    [Fact]
    public async Task Given_OnlinePayment_When_Booking_Then_TheSlotIsHeldAndOnlyThePaymentRequestIsPublished()
    {
        var result = await _w.BookHandler().HandleAsync(_w.Book(paymentMode: "online"), CancellationToken.None);

        result.Value.Status.ShouldBe("pending_payment");
        result.Value.OnlineAmountXof.ShouldBe(5000);
        result.Value.OnlineAmountKind.ShouldBe("full_fee");
        result.Value.HoldExpiresAt.ShouldBe(AgendaWorld.Now.AddMinutes(15));
        result.Value.HoldRemainingSeconds.ShouldBe(900);
        _w.Agenda.Repository.AllOccupied.Single().State.ShouldBe(OccupiedSlot.HeldState);
        var requested = _w.Published<AppointmentPaymentRequestedIntegrationEvent>("appointment.payment-requested").Single();
        requested.AmountXof.ShouldBe(5000);
        requested.ExpiresAt.ShouldBe(AgendaWorld.Now.AddMinutes(15));
        requested.BookedByPatientId.ShouldBe(_w.Patient);
        requested.EstablishmentId.ShouldBe(_w.Clinic);
        _w.Published<AppointmentBookedIntegrationEvent>("appointment.booked").ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AStartSoonerThanTheHold_When_Booking_Then_TheHoldEndsAtTheStart()
    {
        _w.Agenda.Repository.AllSettings.Add(BookingSettings.Create(_w.Clinic, 60, 0, 1));
        _w.Agenda.Clock.Advance(_w.SlotStart.AddMinutes(-5) - AgendaWorld.Now);

        var appointment = await PendingAsync();

        appointment.HoldExpiresAt.ShouldBe(_w.SlotStart);
    }

    [Fact]
    public async Task Given_AnActFeeChangedAfterTheBooking_When_Reading_Then_TheAmountStaysFrozen()
    {
        Deposit(1500);
        var appointment = await PendingAsync();

        Deposit(4000);

        appointment.OnlineAmountXof.ShouldBe(1500);
        appointment.OnlineAmountKind.ShouldBe("deposit");
    }

    [Fact]
    public async Task Given_AnEstablishmentWithoutOnSitePayment_When_BookingOnSite_Then_TheModeIsRefused()
    {
        _w.Agenda.Repository.AllSettings.Add(BookingSettings.Create(_w.Clinic, 60, 2, 1, onSitePaymentAllowed: false));

        var result = await _w.BookHandler().HandleAsync(_w.Book(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.payment_mode_unavailable");
    }

    [Theory]
    [InlineData(true, "online", 1)]
    [InlineData(false, "", 0)]
    public async Task Given_NoOnSitePayment_When_TheSwitchChanges_Then_ConditionsAndNextAvailabilityFollowTheSameRule(bool enabled, string modes, int published)
    {
        _w.Agenda.Booking.Value.OnlinePaymentEnabled = enabled;
        _w.Agenda.Repository.AllSettings.Add(BookingSettings.Create(_w.Clinic, 60, 2, 1, onSitePaymentAllowed: false));

        var conditions = await new GetBookingConditionsQueryHandler(_w.Planner).HandleAsync(new GetBookingConditionsQuery(_w.Professional, _w.Site, _w.Act), CancellationToken.None);
        _w.Agenda.Context.Use(_w.Clinic);
        await _w.Agenda.Recalculator.RecomputeAsync(_w.Professional);

        if (enabled)
            string.Join(",", conditions.Value.PaymentModes).ShouldBe(modes);
        else
            conditions.Error.Code.ShouldBe("appointment.not_bookable");
        _w.Agenda.Repository.AllNextAvailabilities.Count.ShouldBe(published);
    }

    [Theory]
    [InlineData(0, 5000, "full_fee", "refunded")]
    [InlineData(2000, 2000, "deposit", "retained")]
    public async Task Given_TheConditions_When_Reading_Then_TheOnlineAmountAndItsLateFateAreAnnounced(int deposit, int amount, string kind, string late)
    {
        Deposit(deposit);

        var conditions = (await new GetBookingConditionsQueryHandler(_w.Planner).HandleAsync(new GetBookingConditionsQuery(_w.Professional, _w.Site, _w.Act), CancellationToken.None)).Value;

        conditions.PaymentModes.ShouldBe(["online", "on_site"]);
        conditions.OnlineAmountXof.ShouldBe(amount);
        conditions.OnlineAmountKind.ShouldBe(kind);
        conditions.LateCancellationRefund.ShouldBe(late);
    }

    [Fact]
    public async Task Given_TheSwitchOff_When_ReadingTheConditions_Then_NoOnlineFieldIsGiven()
    {
        _w.Agenda.Booking.Value.OnlinePaymentEnabled = false;

        var conditions = (await new GetBookingConditionsQueryHandler(_w.Planner).HandleAsync(new GetBookingConditionsQuery(_w.Professional, _w.Site, _w.Act), CancellationToken.None)).Value;

        conditions.PaymentModes.ShouldBe(["on_site"]);
        conditions.OnlineAmountXof.ShouldBeNull();
        conditions.OnlineAmountKind.ShouldBeNull();
        conditions.LateCancellationRefund.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ThreePendingAppointments_When_BookingAFourth_Then_TooManyUpcoming()
    {
        for (var i = 0; i < 3; i++)
            await PendingAsync(_w.SlotStart.AddMinutes(30 * i));

        var result = await _w.BookHandler().HandleAsync(_w.Book(start: _w.SlotStart.AddMinutes(120), paymentMode: "online"), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.too_many_upcoming");
    }

    // ----- Expiration (CT-17-006)

    [Fact]
    public async Task Given_AHoldNotYetOver_When_TheTaskRuns_Then_NothingExpires()
    {
        var appointment = await PendingAsync();
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(14));

        (await Expiry().RunOnceAsync()).ShouldBe(0);

        appointment.Status.ShouldBe(AppointmentStatus.PendingPayment);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // interrupteur désactivé ensuite : l'expiration reste traitée
    public async Task Given_AHoldOver_When_TheTaskRuns_Then_ItExpiresFreesTheSlotAndServesTheWaitlist(bool enabled)
    {
        var appointment = await PendingAsync();
        _w.Waitlist.Entries.Add(WaitlistEntry.Create(_w.Stranger, _w.Stranger, _w.Professional, "Dr", null, null, AgendaWorld.Now).Value);
        _w.Agenda.Booking.Value.OnlinePaymentEnabled = enabled;
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(15));

        (await Expiry().RunOnceAsync()).ShouldBe(1);
        (await Expiry().RunOnceAsync()).ShouldBe(0);

        appointment.Status.ShouldBe(AppointmentStatus.Expired);
        SlotOf(appointment).ShouldBeNull();
        _w.Published<AppointmentExpiredIntegrationEvent>("appointment.expired").Single().BookedByPatientId.ShouldBe(_w.Patient);
        _w.Waitlist.Offers.Single().PatientId.ShouldBe(_w.Stranger);
        _w.SystemAccess.Opened.ShouldContain(AppointmentSystemReason.PaymentHoldExpiry);
    }

    // ----- Liste d'attente (R5) : l'inscription n'est soldée qu'à la confirmation

    private async Task<(AppointmentAggregate Appointment, WaitlistEntry Entry, WaitlistOffer Offer)> BookedFromOfferAsync(string mode = "online")
    {
        var entry = WaitlistEntry.Create(_w.Patient, _w.Patient, _w.Professional, "Dr", null, null, AgendaWorld.Now).Value;
        var offer = WaitlistOffer.Create(entry, _w.Clinic, _w.Site, _w.Act, "Consultation", "Site", _w.SlotStart, _w.SlotStart.AddMinutes(30),
            SlotId.Create(_w.Professional, _w.Site, _w.Act, _w.SlotStart), AgendaWorld.Now);
        _w.Waitlist.Entries.Add(entry);
        _w.Waitlist.Offers.Add(offer);
        var result = await _w.BookHandler().HandleAsync(_w.Book(paymentMode: mode, offerId: offer.Id), CancellationToken.None);
        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Code : string.Empty);
        return (_w.Appointments.All.Single(a => a.Id == result.Value.Id), entry, offer);
    }

    [Theory]
    [InlineData("online", "active")]
    [InlineData("on_site", "fulfilled")]
    public async Task Given_AnOffer_When_Booking_Then_TheEntryIsSettledOnlyIfTheAppointmentIsConfirmed(string mode, string status)
    {
        var (_, entry, offer) = await BookedFromOfferAsync(mode);

        entry.Status.ShouldBe(status);
        offer.Status.ShouldBe(WaitlistOffer.ConsumedStatus);
    }

    [Fact]
    public async Task Given_APendingAppointmentFromAnOffer_When_ThePaymentSucceeds_Then_TheEntryIsSettled()
    {
        var (appointment, entry, _) = await BookedFromOfferAsync();

        await Success().HandleAsync(Succeeded(appointment));

        entry.Status.ShouldBe(WaitlistEntry.FulfilledStatus);
    }

    [Fact]
    public async Task Given_AnExpiredHoldFromAnOffer_When_PaidLate_Then_TheEntryStaysActiveUntilTheConfirmationAndOneOfferIsOpen()
    {
        var (appointment, entry, _) = await BookedFromOfferAsync();
        _w.Waitlist.Entries.Add(WaitlistEntry.Create(_w.Stranger, _w.Stranger, _w.Professional, "Dr", null, null, AgendaWorld.Now).Value);
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(15));
        (await Expiry().RunOnceAsync()).ShouldBe(1);

        entry.Status.ShouldBe(WaitlistEntry.ActiveStatus);
        _w.Waitlist.Offers.Single(o => o.Status == WaitlistOffer.OpenStatus).PatientId.ShouldBe(_w.Stranger);

        await Success().HandleAsync(Succeeded(appointment));

        appointment.Status.ShouldBe(AppointmentStatus.Confirmed);
        entry.Status.ShouldBe(WaitlistEntry.FulfilledStatus);
        _w.Waitlist.Offers.Count(o => o.Status == WaitlistOffer.OpenStatus).ShouldBe(1);
    }

    [Fact]
    public async Task Given_APendingAppointmentFromAnOffer_When_CancelledBeforePayment_Then_TheEntryStaysActive()
    {
        var (appointment, entry, _) = await BookedFromOfferAsync();

        (await CancelAsync(appointment)).IsSuccess.ShouldBeTrue();

        entry.Status.ShouldBe(WaitlistEntry.ActiveStatus);
        _w.Waitlist.Offers.ShouldNotContain(o => o.Status == WaitlistOffer.OpenStatus);
    }

    [Fact]
    public async Task Given_AnEntryRemovedBeforeThePayment_When_ThePaymentSucceeds_Then_ItStaysRemoved()
    {
        var (appointment, entry, _) = await BookedFromOfferAsync();
        entry.Remove();

        await Success().HandleAsync(Succeeded(appointment));

        entry.Status.ShouldBe(WaitlistEntry.RemovedStatus);
    }

    // ----- Résultat du paiement (CT-17-007)

    [Fact]
    public async Task Given_APendingAppointment_When_ThePaymentSucceeds_Then_ItIsConfirmedAndBookedIsPublishedOnce()
    {
        var appointment = await PendingAsync();
        var paid = Succeeded(appointment);

        await Success().HandleAsync(paid);
        await Success().HandleAsync(paid);

        appointment.Status.ShouldBe(AppointmentStatus.Confirmed);
        appointment.PaymentId.ShouldBe(paid.PaymentId);
        SlotOf(appointment)!.State.ShouldBe(OccupiedSlot.BookedState);
        var booked = _w.Published<AppointmentBookedIntegrationEvent>("appointment.booked").Single();
        booked.PaymentMode.ShouldBe("online");
        booked.AmountXof.ShouldBe(5000);
        _w.Published<AppointmentPaymentUnappliedIntegrationEvent>("appointment.payment-unapplied").ShouldBeEmpty();
        _w.Loggers.Lines.ShouldNotContain(line => line.Contains("provider-reference-secret", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Given_AnAppliedPaymentThenACancellation_When_TheSuccessIsReplayed_Then_NothingIsDeclaredUnapplied()
    {
        Deposit(2000);
        var appointment = await PendingAsync();
        var paid = Succeeded(appointment);
        await Success().HandleAsync(paid);
        await CancelAsync(appointment);

        await Success().HandleAsync(paid);

        _w.Published<AppointmentPaymentUnappliedIntegrationEvent>("appointment.payment-unapplied").ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnExpiredAppointmentWhoseSlotIsFree_When_ThePaymentSucceeds_Then_TheSlotIsTakenBackAndConfirmed()
    {
        var appointment = await PendingAsync();
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(16));
        await Expiry().RunOnceAsync();

        await Success().HandleAsync(Succeeded(appointment));

        appointment.Status.ShouldBe(AppointmentStatus.Confirmed);
        SlotOf(appointment)!.State.ShouldBe(OccupiedSlot.BookedState);
        _w.Published<AppointmentBookedIntegrationEvent>("appointment.booked").Count().ShouldBe(1);
    }

    [Theory]
    [InlineData("suspended_professional", "slot_unavailable")]
    [InlineData("suspended_establishment", "slot_unavailable")]
    [InlineData("three_others", "slot_unavailable")]
    [InlineData("overlap", "slot_unavailable")]
    [InlineData("erased", "appointment_cancelled")]
    [InlineData("past", "appointment_past")]
    public async Task Given_AnExpiredAppointmentNoLongerBookable_When_ThePaymentSucceeds_Then_ItIsDeclaredUnappliedOnce(string cause, string reason)
    {
        var appointment = await PendingAsync();
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(16));
        await Expiry().RunOnceAsync();
        switch (cause)
        {
            case "suspended_professional":
                var state = ProfessionalState.Create(_w.Professional);
                state.ApplySuspension(null, AgendaWorld.Now);
                _w.Agenda.Repository.AllStates.Add(state);
                break;
            case "suspended_establishment":
                var settings = BookingSettings.Create(_w.Clinic, 60, 2, 1);
                settings.ApplySuspension(null, AgendaWorld.Now);
                _w.Agenda.Repository.AllSettings.Add(settings);
                break;
            case "three_others":
                for (var i = 1; i <= 3; i++)
                    await PendingAsync(_w.SlotStart.AddMinutes(30 * i));
                break;
            case "overlap":
                _w.Appointments.All.Add(AppointmentAggregate.Book(
                    Guid.NewGuid(), _w.Agenda.Cabinet, Guid.NewGuid(), _w.Agenda.CabinetSite, Guid.NewGuid(), _w.Patient, _w.Patient, appointment.Start, appointment.End,
                    "on_site", "first", 1, "A", "B", "C", 24, "RV-ZZZ234", AgendaWorld.Now).Value);
                break;
            case "erased":
                _w.Eligibility.Profile(_w.Patient).Erased = true;
                break;
            default:
                _w.Agenda.Clock.Advance(appointment.Start - AgendaWorld.Now);
                break;
        }

        var paid = Succeeded(appointment);
        await Success().HandleAsync(paid);
        await Success().HandleAsync(paid);

        appointment.Status.ShouldBe(AppointmentStatus.Expired);
        SlotOf(appointment).ShouldBeNull();
        UnappliedReason().ShouldBe(reason);
    }

    [Fact]
    public async Task Given_ACancelledPendingAppointment_When_ThePaymentSucceeds_Then_ItIsDeclaredUnapplied()
    {
        var appointment = await PendingAsync();
        await CancelAsync(appointment);

        await Success().HandleAsync(Succeeded(appointment));

        appointment.Status.ShouldBe(AppointmentStatus.Cancelled);
        UnappliedReason().ShouldBe("appointment_cancelled");
    }

    [Fact]
    public async Task Given_APendingAppointmentAlreadyStarted_When_ThePaymentSucceeds_Then_ItExpiresAndIsDeclaredUnapplied()
    {
        var appointment = await PendingAsync();
        _w.Agenda.Clock.Advance(appointment.Start - AgendaWorld.Now);

        await Success().HandleAsync(Succeeded(appointment));

        appointment.Status.ShouldBe(AppointmentStatus.Expired);
        SlotOf(appointment).ShouldBeNull();
        UnappliedReason().ShouldBe("appointment_past");
    }

    [Fact]
    public async Task Given_AConfirmedAppointment_When_AnotherPaymentSucceeds_Then_ThatPaymentIsDeclaredUnapplied()
    {
        var appointment = await PendingAsync();
        await Success().HandleAsync(Succeeded(appointment));
        var second = Guid.NewGuid();

        await Success().HandleAsync(Succeeded(appointment, second));

        _w.Published<AppointmentPaymentUnappliedIntegrationEvent>("appointment.payment-unapplied").Single().PaymentId.ShouldBe(second);
        appointment.Status.ShouldBe(AppointmentStatus.Confirmed);
    }

    // ----- Annulation et déplacement (CT-17-012, 013)

    [Fact]
    public async Task Given_APendingAppointment_When_ThePatientCancelsIt_Then_ItIsRefundEligibleAndWasNeverConfirmed()
    {
        Deposit(2000);
        var appointment = await PendingAsync();
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(1));
        _w.Agenda.Repository.AllSettings.Clear();

        (await CancelAsync(appointment)).IsSuccess.ShouldBeTrue();

        Cancelled().RefundEligible.ShouldBeTrue();
        Cancelled().WasConfirmed.ShouldBeFalse();
        SlotOf(appointment).ShouldBeNull();
    }

    [Theory]
    [InlineData(2000, false, false, true)]  // acompte, patient, dans le délai
    [InlineData(2000, true, false, false)]  // acompte, patient, hors délai : retenu
    [InlineData(0, true, false, true)]      // tarif entier, hors délai : remboursé
    [InlineData(2000, true, true, true)]    // acompte, établissement, hors délai : remboursé
    [InlineData(5000, true, false, true)]   // acompte égal au tarif : tarif entier, remboursé même hors délai (R4)
    public async Task Given_APaidAppointment_When_Cancelling_Then_RefundEligibleFollowsTheRule(int deposit, bool late, bool byEstablishment, bool eligible)
    {
        Deposit(deposit);
        var appointment = await PendingAsync();
        await Success().HandleAsync(Succeeded(appointment));
        if (late)
            _w.Agenda.Clock.Advance(appointment.CancellableFreeUntil.AddMinutes(1) - AgendaWorld.Now);
        if (byEstablishment)
            _w.AsStaff("secretary");

        (await CancelAsync(appointment)).IsSuccess.ShouldBeTrue();

        Cancelled().RefundEligible.ShouldBe(eligible);
        Cancelled().WasConfirmed.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ALateReschedule_When_CancellingAfterwards_Then_TheDepositIsStillRetained()
    {
        Deposit(2000);
        var appointment = await PendingAsync();
        await Success().HandleAsync(Succeeded(appointment));
        var deadline = appointment.CancellableFreeUntil;
        _w.Agenda.Clock.Advance(deadline.AddMinutes(1) - AgendaWorld.Now);
        var newStart = _w.SlotStart.AddDays(7);
        // Interrupteur désactivé et plus de paiement sur place : le rendez-vous payé se déplace quand même (RG-037).
        _w.Agenda.Booking.Value.OnlinePaymentEnabled = false;
        _w.Agenda.Repository.AllSettings.Add(BookingSettings.Create(_w.Clinic, 60, 2, 1, onSitePaymentAllowed: false));

        var moved = await _w.RescheduleHandler().HandleAsync(
            new RescheduleAppointmentCommand(appointment.Id, _w.Professional, _w.Site, _w.Act, newStart, SlotId.Create(_w.Professional, _w.Site, _w.Act, newStart)), CancellationToken.None);
        await CancelAsync(appointment);

        moved.IsSuccess.ShouldBeTrue(moved.IsFailure ? moved.Error.Code : string.Empty);
        moved.Value.CancellableFreeUntil.ShouldBe(deadline);
        Cancelled().RefundEligible.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_APendingAppointment_When_Rescheduling_Then_TheTransitionIsInvalid()
    {
        var appointment = await PendingAsync();
        var newStart = _w.SlotStart.AddHours(1);

        var moved = await _w.RescheduleHandler().HandleAsync(
            new RescheduleAppointmentCommand(appointment.Id, _w.Professional, _w.Site, _w.Act, newStart, SlotId.Create(_w.Professional, _w.Site, _w.Act, newStart)), CancellationToken.None);

        moved.Error.Code.ShouldBe("appointment.invalid_transition");
    }

    // ----- Paramètres (D5)

    [Fact]
    public async Task Given_EstablishmentSettings_When_Projected_Then_TheDepositPercentageIsKept()
    {
        var handler = new EstablishmentSettingsChangedIntegrationEventHandler(
            _w.Agenda.Context, _w.Agenda.Repository, _w.Agenda.UnitOfWork, _w.Agenda.Recalculator, NullLogger<EstablishmentSettingsChangedIntegrationEventHandler>.Instance);
        EstablishmentSettingsChangedIntegrationEvent Settings(int version, int percent) => new()
        {
            EstablishmentId = _w.Clinic,
            Version = version,
            Settings = new EstablishmentSettingsPayload { BookingHorizonDays = 60, MinimumNoticeHours = 2, FreeCancellationHours = 24, OnSitePaymentAllowed = true, DepositPercent = percent }
        };

        await handler.HandleAsync(Settings(1, 20));
        await handler.HandleAsync(Settings(1, 30)); // même version republiée (publish-settings) : appliquée

        _w.Agenda.Repository.AllSettings.Single().DepositPercent.ShouldBe(30);
    }
}
