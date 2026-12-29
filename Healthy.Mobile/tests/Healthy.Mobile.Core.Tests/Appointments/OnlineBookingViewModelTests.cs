using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.Tests.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Modes de paiement à la réservation (US-031 c2, US-061 c1) et sort de la somme à l'annulation (RG-036, D10).</summary>
public class OnlineBookingViewModelTests
{
    private readonly FakeAppointmentApi _api = new();
    private readonly FakePatientAccountApi _patients = PatientApi();
    private readonly FakeTokens _tokens = new();

    private BookingViewModel Booking() => new(_api, new FakeDirectoryApi(), _patients, _tokens, new IdempotencyKeys(), new StoredAppointmentCache(new InMemorySecureStore()));

    private void Conditions(bool onSite, bool online) => _api.Conditions = ApiResult<BookingConditionsModel>.Success(
        new BookingConditionsModel("Consultation", 30, 15000, 24, onSite, online, online ? 5000 : null, online ? OnlineAmountKinds.Deposit : null, online));

    [Fact]
    public async Task Given_BothModes_When_Loading_Then_ThePatientMustChooseBeforeConfirming()
    {
        Conditions(true, true);
        var model = Booking();

        await model.LoadAsync(new BookingRequest(Selection()));

        model.PaymentMode.ShouldBeNull();
        model.CanConfirm.ShouldBeTrue();
        model.OnlineAmountXof.ShouldBe(5000);
        model.DepositRetainedWhenLate.ShouldBeTrue();

        await model.ConfirmAsync();

        model.ErrorKey.ShouldBe("appointment.choose_payment_mode");
        _api.Booked.ShouldBeEmpty();

        model.SelectPaymentMode(PaymentModes.Online);
        model.HasError.ShouldBeFalse();

        model.IsOnline.ShouldBeTrue();
        model.CanConfirm.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_OnlineOnly_When_Loading_Then_ItIsChosenAndOnSiteCannotBeSelected()
    {
        Conditions(false, true);
        var model = Booking();
        await model.LoadAsync(new BookingRequest(Selection()));

        model.SelectPaymentMode(PaymentModes.OnSite);

        model.PaymentMode.ShouldBe(PaymentModes.Online);
    }

    [Fact]
    public async Task Given_OnSiteOnly_When_Loading_Then_TheScreenIsThatOfPaymentOnSite()
    {
        Conditions(true, false);
        var model = Booking();
        await model.LoadAsync(new BookingRequest(Selection()));

        model.OnlineAllowed.ShouldBeFalse();
        model.PaymentMode.ShouldBe(PaymentModes.OnSite);
        model.SelectPaymentMode(PaymentModes.Online);
        model.PaymentMode.ShouldBe(PaymentModes.OnSite);

        await model.ConfirmAsync();

        _api.Booked.ShouldHaveSingleItem().Draft.PaymentMode.ShouldBe(PaymentModes.OnSite);
        model.IsConfirmed.ShouldBeTrue();
        model.IsPendingPayment.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AHeldSlot_When_BookedOnline_Then_NothingIsAnnouncedAsConfirmed()
    {
        Conditions(true, true);
        _api.Book = _ => new BookingOutcome(ApiResult<AppointmentModel>.Success(Appointment(status: AppointmentStatuses.PendingPayment)), []);
        var model = Booking();
        await model.LoadAsync(new BookingRequest(Selection()));
        model.SelectPaymentMode(PaymentModes.Online);

        await model.ConfirmAsync();

        _api.Booked.ShouldHaveSingleItem().Draft.PaymentMode.ShouldBe(PaymentModes.Online);
        model.IsPendingPayment.ShouldBeTrue();
        model.IsConfirmed.ShouldBeFalse();
        model.CanConfirm.ShouldBeFalse();
    }

    private AppointmentDetailViewModel Detail(AppointmentModel appointment)
    {
        _api.Appointment = ApiResult<AppointmentModel>.Success(appointment);
        return new AppointmentDetailViewModel(_api, _patients, _tokens, new StoredAppointmentCache(new InMemorySecureStore()), new FakeCalendar(),
            new FakeActions(), new DirectoryOptions(),
            new Payments.FakePaymentApi { Payments = [new() { Status = Healthy.Mobile.Core.Payments.PaymentStatuses.Succeeded, AmountXof = appointment.OnlineAmountXof ?? 0 }] }, new MonotonicClock());
    }

    private static AppointmentModel Paid(string kind, int days) => Appointment(days: days) with
    {
        PaymentMode = PaymentModes.Online,
        OnlineAmountXof = 5000,
        OnlineAmountKind = kind,
    };

    [Theory]
    [InlineData(OnlineAmountKinds.Deposit, 6, "appointments.cancel_refunded")]
    [InlineData(OnlineAmountKinds.FullFee, 6, "appointments.cancel_refunded")]
    [InlineData(OnlineAmountKinds.Deposit, 1, "appointments.cancel_retained")]
    [InlineData(OnlineAmountKinds.FullFee, 1, "appointments.cancel_refunded")]
    public async Task Given_APaidAppointment_When_AskingToCancel_Then_TheFateOfTheMoneyIsTold(string kind, int days, string key)
    {
        // L'horloge du test est postérieure de 12 heures à la fin du délai gratuit d'un rendez-vous à un jour.
        var model = Detail(Paid(kind, days));
        await model.LoadAsync(Guid.NewGuid());

        model.CancellationNoticeKey.ShouldBe(key);
        model.CancellationNoticeAmount.ShouldBe(5000);
    }

    [Theory]
    [InlineData(6, "")]
    [InlineData(1, "appointments.late")]
    public async Task Given_PaymentOnSite_When_AskingToCancel_Then_TheMessageIsThatOfBefore(int days, string key)
    {
        var model = Detail(Appointment(days: days));
        await model.LoadAsync(Guid.NewGuid());

        model.CancellationNoticeKey.ShouldBe(key);
        model.CanPay.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_APendingPayment_When_Opened_Then_ItCanBePaidOrCancelledButNotMoved()
    {
        var model = Detail(Appointment(status: AppointmentStatuses.PendingPayment) with { PaymentMode = PaymentModes.Online, OnlineAmountXof = 5000 });
        await model.LoadAsync(Guid.NewGuid());

        model.CanPay.ShouldBeTrue();
        model.CanCancel.ShouldBeTrue();
        model.CanChange.ShouldBeFalse();
        model.AskReschedule().ShouldBeFalse();
        model.CancellationNoticeKey.ShouldBe("appointments.cancel_pending");
        model.AskCancel();
        model.IsConfirmingCancel.ShouldBeTrue();
    }

    /// <summary>Instant courant : quatre jours avant le jour 6 et après le délai gratuit d'un rendez-vous à un jour.</summary>
    private sealed class MonotonicClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now.AddHours(12);
    }
}
