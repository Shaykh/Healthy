using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Payments;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.Tests.Payments;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Détail d'un rendez-vous (US-035, US-038) : annulation avec avertissement, refus hors connexion, calendrier, partage.</summary>
public class AppointmentDetailViewModelTests
{
    private readonly FakeAppointmentApi _api = new();
    private readonly StoredAppointmentCache _cache = new(new InMemorySecureStore());
    private readonly FakeCalendar _calendar = new();
    private readonly FakeActions _actions = new();
    private readonly FixedTimeProvider _clock = new(Now);
    private readonly FakePaymentApi _payments = new();

    private async Task<AppointmentDetailViewModel> CreateAsync()
    {
        var (session, _) = await SignedInAsync();
        return new AppointmentDetailViewModel(_api, PatientApi(), session, _cache, _calendar, _actions, new DirectoryOptions(), _payments, _clock);
    }

    private async Task<AppointmentDetailViewModel> LoadedAsync(AppointmentModel appointment)
    {
        _api.Appointment = ApiResult<AppointmentModel>.Success(appointment);
        var model = await CreateAsync();
        await model.LoadAsync(appointment.Id);
        return model;
    }

    private const string SecretReason = "Voyage imprévu";

    private static AppointmentModel CancelledWith(string? reason) => Appointment(status: AppointmentStatuses.Cancelled) with { CancellationReason = reason };

    [Fact]
    public async Task Given_ACancelledAppointmentWithAReason_When_Opened_Then_TheReasonIsShown()
    {
        var model = await LoadedAsync(CancelledWith(SecretReason));

        model.CancellationReason.ShouldBe(SecretReason);
    }

    [Theory]
    [InlineData(AppointmentStatuses.Cancelled, null)]
    [InlineData(AppointmentStatuses.Cancelled, "")]
    [InlineData(AppointmentStatuses.Confirmed, "ignored")]
    public async Task Given_NoReasonToShow_When_Opened_Then_Nothing(string status, string? reason)
    {
        var model = await LoadedAsync(Appointment(status: status) with { CancellationReason = reason });

        model.CancellationReason.ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_ACancellationWithAReason_When_Confirmed_Then_TheDetailIsReadAgainAndNothingIsStored(bool readable)
    {
        var store = new InMemorySecureStore();
        var cache = new StoredAppointmentCache(store);
        var (session, _) = await SignedInAsync();
        var appointment = Appointment();
        _api.Appointment = ApiResult<AppointmentModel>.Success(appointment);
        _api.Cancelled = ApiResult<AppointmentModel>.Success(appointment with { Status = AppointmentStatuses.Cancelled });
        var model = new AppointmentDetailViewModel(_api, PatientApi(), session, cache, _calendar, _actions, new DirectoryOptions(), _payments, _clock);
        await model.LoadAsync(appointment.Id);
        await cache.SaveAsync(new CachedAppointments("sub-1", Now, [Cached(appointment.Id), Cached(Guid.NewGuid())]));
        _api.Appointment = readable
            ? ApiResult<AppointmentModel>.Success(appointment with { Status = AppointmentStatuses.Cancelled, CancellationReason = SecretReason })
            : ApiResult<AppointmentModel>.Failure(Offline);

        model.AskCancel();
        model.Reason = SecretReason;
        await model.ConfirmCancelAsync();

        model.CancellationReason.ShouldBe(readable ? SecretReason : null);
        model.CanChange.ShouldBeFalse();
        model.ErrorKey.ShouldBeNullOrEmpty();
        model.SuccessKey.ShouldBe("appointments.cancelled");
        store.Value.ShouldNotBeNull().ShouldNotContain("Voyage");
    }

    [Fact]
    public async Task Given_AConfirmedAppointmentCarryingAReason_When_Cached_Then_TheReasonNeverReachesTheOfflineCopy()
    {
        var store = new InMemorySecureStore();
        var (session, _) = await SignedInAsync();
        var appointment = Appointment() with { CancellationReason = SecretReason };

        await new StoredAppointmentCache(store).ApplyAsync("sub-1", session, appointment.Id, appointment, "Aya", Now);

        store.Value.ShouldNotBeNull().ShouldContain(appointment.Code);
        store.Value.ShouldNotContain("Voyage");
        store.Value.ShouldNotContain("Reason");
    }

    private static CachedAppointment Cached(Guid id) =>
        new(id, "RDV-9", "Dr Aya", "Niangon", Now.AddDays(2), Now.AddDays(2).AddMinutes(30), "confirmed", Me, "Aya");

    [Fact]
    public async Task Given_AnUpcomingAppointment_When_Loaded_Then_ItCanBeChanged()
    {
        var model = await LoadedAsync(Appointment(patient: Child));

        model.Card!.Appointment.Code.ShouldBe("RDV-1");
        model.Card.PersonName.ShouldBe("Awa");
        model.CanChange.ShouldBeTrue();
        model.IsLate.ShouldBeFalse();
        model.CanShare.ShouldBeTrue();
    }

    [Theory]
    [InlineData(AppointmentStatuses.Cancelled, 6)]
    [InlineData(AppointmentStatuses.Confirmed, -1)]
    public async Task Given_ACancelledOrPastAppointment_When_Loaded_Then_NoChangeIsOffered(string status, int days)
    {
        var model = await LoadedAsync(Appointment(status: status, days: days));

        model.CanChange.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_TheFreeDelayPassed_When_AskingToCancel_Then_TheWarningIsShownBeforeConfirming()
    {
        var model = await LoadedAsync(Appointment() with { CancellableFreeUntil = Now.AddHours(-1) });

        model.AskCancel();

        model.IsLate.ShouldBeTrue();
        model.IsConfirmingCancel.ShouldBeTrue();
        _api.Cancels.ShouldBeEmpty();
        model.Abandon();
        model.IsConfirmingCancel.ShouldBeFalse();
    }

    private static AppointmentModel PaidOnline(string kind = OnlineAmountKinds.FullFee, bool late = false) => Appointment() with
    {
        PaymentMode = PaymentModes.Online,
        OnlineAmountXof = 15000,
        OnlineAmountKind = kind,
        CancellableFreeUntil = Now.AddHours(late ? -1 : 24),
    };

    private static PaymentModel Collected(int reserved, string status = PaymentStatuses.Succeeded) =>
        new() { Status = status, AmountXof = 15000, ReservedRefundXof = reserved };

    [Theory]
    [InlineData(OnlineAmountKinds.FullFee, false, 0, "appointments.cancel_refunded", 15000)]
    [InlineData(OnlineAmountKinds.FullFee, false, 5000, "appointments.cancel_refunded_remaining", 10000)]
    [InlineData(OnlineAmountKinds.FullFee, true, 5000, "appointments.cancel_refunded_remaining", 10000)]
    [InlineData(OnlineAmountKinds.Deposit, true, 0, "appointments.cancel_retained", 15000)]
    [InlineData(OnlineAmountKinds.Deposit, true, 5000, "appointments.cancel_retained_remaining", 10000)]
    [InlineData(OnlineAmountKinds.Deposit, true, 15000, "appointments.cancel_nothing_left", null)]
    public async Task Given_AnEarlierRefund_When_AskingToCancel_Then_OnlyTheRestIsAnnounced(string kind, bool late, int reserved, string key, int? amount)
    {
        _payments.Payments = [Collected(reserved)];
        var model = await LoadedAsync(PaidOnline(kind, late));

        model.AskCancel();

        model.CancellationNoticeKey.ShouldBe(key);
        model.CancellationNoticeAmount.ShouldBe(amount);
    }

    [Fact]
    public async Task Given_AFullyRefundedPayment_When_AskingToCancel_Then_NoFurtherRefundIsAnnounced()
    {
        _payments.Payments = [Collected(15000, PaymentStatuses.Refunded)];
        var model = await LoadedAsync(PaidOnline());

        model.CancellationNoticeKey.ShouldBe("appointments.cancel_nothing_left");
    }

    [Theory]
    [InlineData(false, true, "appointments.cancel_refunded_unknown")]
    [InlineData(true, true, "appointments.cancel_retained_unknown")]
    [InlineData(false, false, "appointments.cancel_refunded_unknown")]
    public async Task Given_UnreadablePayments_When_AskingToCancel_Then_NoAmountIsAnnounced(bool late, bool failure, string key)
    {
        if (failure)
        {
            _payments.Listing = ApiResult<PaymentListing>.Failure(Offline);
        }
        else
        {
            _payments.Payments = [Collected(0, PaymentStatuses.Failed)];
        }

        var model = await LoadedAsync(PaidOnline(OnlineAmountKinds.Deposit, late));

        model.CancellationNoticeKey.ShouldBe(key);
        model.CancellationNoticeAmount.ShouldBeNull();
    }

    [Fact]
    public async Task Given_PaymentOnSite_When_Loaded_Then_NoPaymentIsRead()
    {
        await LoadedAsync(Appointment());

        _payments.ListedFor.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AReason_When_Confirming_Then_ItIsSentOnceThenForgottenAndTheCacheDropsTheAppointment()
    {
        var appointment = Appointment();
        _api.Cancelled = ApiResult<AppointmentModel>.Success(appointment with { Status = AppointmentStatuses.Cancelled });
        var model = await LoadedAsync(appointment);
        await _cache.SaveAsync(new CachedAppointments("sub-1", Now, [Cached(appointment.Id)]));
        model.AskCancel();
        model.Reason = "Empêchement";

        await model.ConfirmCancelAsync();

        _api.Cancels.ShouldHaveSingleItem().Reason.ShouldBe("Empêchement");
        model.Reason.ShouldBeEmpty();
        model.SuccessKey.ShouldBe("appointments.cancelled");
        model.CanChange.ShouldBeFalse();
        model.IsConfirmingCancel.ShouldBeFalse();
        (await _cache.LoadAsync("sub-1"))!.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NoCancellationAsked_When_Confirming_Then_NothingIsSent()
    {
        var model = await LoadedAsync(Appointment());

        await model.ConfirmCancelAsync();

        _api.Cancels.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("appointment.invalid_transition", 409, "errors.appointment.invalid_transition")]
    [InlineData("gateway.upstream_unavailable", 502, "appointments.offline_cancel")]
    public async Task Given_ARefusedCancellation_When_Confirming_Then_TheMatchingMessage(string code, int status, string expected)
    {
        _api.Cancelled = ApiResult<AppointmentModel>.Failure(Problem(code, status));
        var model = await LoadedAsync(Appointment());
        model.AskCancel();

        await model.ConfirmCancelAsync();

        model.ErrorKey.ShouldBe(expected);
        model.CanChange.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_NoConnection_When_Opening_Then_TheCachedCopyAndNoCancelNorReschedule()
    {
        var id = Guid.NewGuid();
        _api.Appointment = ApiResult<AppointmentModel>.Failure(Offline);
        var model = await CreateAsync();
        await _cache.SaveAsync(new CachedAppointments("sub-1", Now.AddHours(-3), [Cached(id)]));

        await model.LoadAsync(id);

        model.IsOffline.ShouldBeTrue();
        model.CachedAt.ShouldBe(Now.AddHours(-3));
        model.Card!.Appointment.Code.ShouldBe("RDV-9");
        model.CanShare.ShouldBeFalse();
        model.AskCancel();
        model.ErrorKey.ShouldBe("appointments.offline_cancel");
        model.IsConfirmingCancel.ShouldBeFalse();
        model.AskReschedule().ShouldBeFalse();
        model.ErrorKey.ShouldBe("appointments.offline_reschedule");
        await model.AddToCalendarAsync("Rendez-vous Seneya");
        _calendar.Published.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData(502, "gateway.upstream_unavailable", "errors.gateway.upstream_unavailable")]
    [InlineData(404, "appointment.not_found", "errors.appointment.not_found")]
    public async Task Given_NoCopyToShow_When_Opening_Then_TheErrorAndNoAction(int status, string code, string expected)
    {
        _api.Appointment = ApiResult<AppointmentModel>.Failure(Problem(code, status));
        var model = await CreateAsync();

        await model.LoadAsync(Guid.NewGuid());

        model.Card.ShouldBeNull();
        model.ErrorKey.ShouldBe(expected);
        model.AskReschedule().ShouldBeFalse();
        await model.AddToCalendarAsync("t");
        await model.ShareAsync();
        _calendar.Published.ShouldBeEmpty();
        _actions.Shared.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnUpcomingAppointment_When_AskingToReschedule_Then_Allowed()
    {
        var model = await LoadedAsync(Appointment());

        model.AskReschedule().ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AnAppointment_When_AddedToTheCalendarAndShared_Then_NoActInTheFileAndThePublicPageShared()
    {
        var model = await LoadedAsync(Appointment());

        await model.AddToCalendarAsync("Rendez-vous Seneya");
        await model.ShareAsync();

        var (name, content) = _calendar.Published.Single();
        name.ShouldBe(ICalendarFile.FileName);
        content.ShouldContain("SUMMARY:Rendez-vous Seneya");
        content.ShouldContain("LOCATION:Niangon");
        content.ShouldNotContain("Consultation");
        _actions.Shared.ShouldHaveSingleItem().Url.ShouldContain(Professional.ToString());
    }
}
