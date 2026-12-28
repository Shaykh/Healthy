using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.IntegrationEvents;
using Healthy.Appointment.Application.Tests.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Booking;

/// <summary>Cas d'erreur et limites de la réservation (itérations 16 et 17) : reprise d'expiration, résultat du paiement, déplacement et suspension. Horloge injectée.</summary>
public sealed class BookingEdgeCasesTests
{
    private readonly BookingWorld _w = new();

    public BookingEdgeCasesTests() => _w.Agenda.Booking.Value.OnlinePaymentEnabled = true;

    /// <summary>Porte de test : peut refuser un premier passage (contrainte d'exclusion), échouer sur un rendez-vous ou ne pas obtenir le verrou.</summary>
    private sealed class FaultyGate(FakeAppointmentRepository appointments) : IPaymentHoldGate
    {
        public Exception? FirstRun { get; set; }
        public Guid? FailingLock { get; set; }
        public bool LockUnavailable { get; set; }

        public Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default)
        {
            if (FirstRun is { } failure)
            {
                FirstRun = null;
                return Task.FromException<T>(failure);
            }

            return work(cancellationToken);
        }

        public Task LockAsync(Guid appointmentId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> TryLockExpiredHoldAsync(Guid appointmentId, DateTime now, CancellationToken cancellationToken = default)
        {
            if (appointmentId == FailingLock)
                return Task.FromException<bool>(new InvalidOperationException("database unavailable"));
            return Task.FromResult(!LockUnavailable && appointments.All.Any(a => a.Id == appointmentId && a.Status == AppointmentStatus.PendingPayment && a.HoldExpiresAt <= now));
        }
    }

    private PaymentHoldExpiryService Expiry(IPaymentHoldGate gate) => new(
        gate, _w.Appointments, _w.Agenda.Repository, _w.Offers, _w.SystemAccess, _w.Agenda.Context, _w.Dispatcher, _w.Agenda.UnitOfWork,
        _w.Agenda.Recalculator, _w.Agenda.Clock, NullLogger<PaymentHoldExpiryService>.Instance);

    private PaymentSucceededIntegrationEventHandler Success(IPaymentHoldGate gate) => new(
        gate, _w.Appointments, _w.Agenda.Repository, _w.Waitlist, _w.Eligibility, _w.PatientLock, _w.SystemAccess, _w.Agenda.Context, _w.Dispatcher, _w.Agenda.UnitOfWork,
        _w.Agenda.Recalculator, _w.Agenda.Clock, NullLogger<PaymentSucceededIntegrationEventHandler>.Instance);

    private static PaymentSucceededIntegrationEvent Succeeded(Guid appointmentId, Guid? establishmentId) => new()
    {
        PaymentId = Guid.NewGuid(),
        AppointmentId = appointmentId,
        AmountXof = 5000,
        Channel = "orange",
        ProviderReference = "ref",
        EstablishmentId = establishmentId
    };

    private async Task<AppointmentAggregate> PendingAsync(int slot = 0)
    {
        var result = await _w.BookHandler().HandleAsync(_w.Book(start: _w.SlotStart.AddMinutes(30 * slot), paymentMode: "online"), CancellationToken.None);
        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Code : string.Empty);
        return _w.Appointments.All.Single(a => a.Id == result.Value.Id);
    }

    private RescheduleAppointmentCommand Move(AppointmentAggregate a, int slot)
    {
        var start = _w.SlotStart.AddMinutes(30 * slot);
        return new RescheduleAppointmentCommand(a.Id, _w.Professional, _w.Site, _w.Act, start, SlotId.Create(_w.Professional, _w.Site, _w.Act, start));
    }

    [Fact]
    public async Task Given_AHoldThatCannotBeProcessed_When_TheExpiryRuns_Then_TheOthersStillExpire()
    {
        var failing = await PendingAsync(0);
        var other = await PendingAsync(1);
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(15));

        var expired = await Expiry(new FaultyGate(_w.Appointments) { FailingLock = failing.Id }).RunOnceAsync();

        expired.ShouldBe(1);
        failing.Status.ShouldBe(AppointmentStatus.PendingPayment);
        other.Status.ShouldBe(AppointmentStatus.Expired);
    }

    [Fact]
    public async Task Given_AHoldTakenByAnotherInstance_When_TheExpiryRuns_Then_ItIsLeftUntouched()
    {
        var appointment = await PendingAsync();
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(15));

        (await Expiry(new FaultyGate(_w.Appointments) { LockUnavailable = true }).RunOnceAsync()).ShouldBe(0);

        appointment.Status.ShouldBe(AppointmentStatus.PendingPayment);
        _w.Agenda.Repository.AllOccupied.ShouldContain(s => s.Id == appointment.Id);
    }

    [Fact]
    public async Task Given_APaymentWithoutEstablishment_When_Handled_Then_ItIsAPermanentFailure()
    {
        await Should.ThrowAsync<PermanentIntegrationEventException>(() => Success(new FaultyGate(_w.Appointments)).HandleAsync(Succeeded(Guid.NewGuid(), null)));
    }

    [Fact]
    public async Task Given_APaymentForAnUnknownAppointment_When_Handled_Then_ItIsAPermanentFailure()
    {
        await Should.ThrowAsync<PermanentIntegrationEventException>(() => Success(new FaultyGate(_w.Appointments)).HandleAsync(Succeeded(Guid.NewGuid(), _w.Clinic)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_TheSlotTakenDuringTheLateRecovery_When_Paid_Then_ThePaymentIsDeclaredUnapplied(bool occupiedPeriod)
    {
        var appointment = await PendingAsync();
        _w.Agenda.Clock.Advance(TimeSpan.FromMinutes(16));
        await Expiry(new FaultyGate(_w.Appointments)).RunOnceAsync();
        Exception conflict = occupiedPeriod ? new OccupiedPeriodConflictException() : new PatientPeriodConflictException();

        await Success(new FaultyGate(_w.Appointments) { FirstRun = conflict }).HandleAsync(Succeeded(appointment.Id, appointment.EstablishmentId));

        appointment.Status.ShouldBe(AppointmentStatus.Expired);
        _w.Published<Healthy.Shared.IntegrationEvents.Appointment.AppointmentPaymentUnappliedIntegrationEvent>("appointment.payment-unapplied")
            .Single().ReasonCode.ShouldBe("slot_unavailable");
        _w.Published<Healthy.Shared.IntegrationEvents.Appointment.AppointmentBookedIntegrationEvent>("appointment.booked").ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AFailedPayment_When_Handled_Then_TheHoldIsKeptAndNothingIsPublished()
    {
        var appointment = await PendingAsync();
        var published = _w.Agenda.Outbox.Events.Count;
        var logs = new CapturingLoggerFactory();
        var paymentId = Guid.NewGuid();

        await new PaymentFailedIntegrationEventHandler(new Logger<PaymentFailedIntegrationEventHandler>(logs))
            .HandleAsync(new PaymentFailedIntegrationEvent { PaymentId = paymentId, AppointmentId = appointment.Id, ReasonCode = "declined" });

        appointment.Status.ShouldBe(AppointmentStatus.PendingPayment);
        _w.Agenda.Outbox.Events.Count.ShouldBe(published);
        logs.Lines.ShouldContain($"PaymentId={paymentId}");
        logs.Lines.ShouldContain("ReasonCode=declined");
    }

    [Fact]
    public async Task Given_ACallerWhoIsNotAPatient_When_Rescheduling_Then_TheAppointmentIsNotRevealed()
    {
        var appointment = await PendingAsync();
        _w.AsStaff("secretary");

        var result = await _w.RescheduleHandler().HandleAsync(Move(appointment, 2), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.not_found");
    }

    [Fact]
    public async Task Given_AnUnpublishedListing_When_RescheduledOnSite_Then_Refused()
    {
        var appointment = await _w.BookedAsync();
        _w.Publish(professional: false);

        var result = await _w.RescheduleHandler().HandleAsync(Move(appointment, 2), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        appointment.Start.ShouldBe(_w.SlotStart);
    }

    [Theory]
    [InlineData(true, "appointment.patient_overlap")]
    [InlineData(false, "appointment.invalid_transition")]
    public async Task Given_AnInconsistencyAtSaveTime_When_Rescheduling_Then_TheMatchingRefusalIsReturned(bool overlap, string code)
    {
        var appointment = await _w.BookedAsync();
        if (overlap)
            _w.Agenda.UnitOfWork.ThrowOnSave = new PatientPeriodConflictException();
        else
            _w.Agenda.Repository.RemoveOccupied(_w.Agenda.Repository.AllOccupied.Single(s => s.Id == appointment.Id));

        var result = await _w.RescheduleHandler().HandleAsync(Move(appointment, 2), CancellationToken.None);

        result.Error.Code.ShouldBe(code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_ASuspensionWithoutEstablishmentOrOlderThanTheState_When_Handled_Then_NothingIsCancelled(bool older)
    {
        var settings = BookingSettings.Create(_w.Clinic, 60, 2, 1);
        settings.ApplySuspension(null, AgendaWorld.Now);
        _w.Agenda.Repository.AllSettings.Add(settings);
        var canceller = new Mock<IUpcomingAppointmentsCanceller>();
        var recalculator = new Mock<INextAvailabilityRecalculator>();
        var handler = new EstablishmentSuspendedIntegrationEventHandler(_w.Agenda.Context, _w.Agenda.Repository, canceller.Object, _w.Agenda.UnitOfWork, recalculator.Object,
            NullLogger<EstablishmentSuspendedIntegrationEventHandler>.Instance);

        await handler.HandleAsync(new EstablishmentSuspendedIntegrationEvent
        {
            Name = "Clinique",
            Reason = "test",
            EstablishmentId = older ? _w.Clinic : null,
            CancelUpcomingAppointments = true,
            OccurredOn = AgendaWorld.Now.AddDays(-1)
        });

        _w.Agenda.UnitOfWork.Saves.ShouldBe(0);
        canceller.VerifyNoOtherCalls();
        recalculator.VerifyNoOtherCalls();
    }
}
