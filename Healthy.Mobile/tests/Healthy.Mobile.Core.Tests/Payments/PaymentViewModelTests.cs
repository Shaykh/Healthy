using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Payments;
using Healthy.Mobile.Core.Tests.Appointments;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Payments;

/// <summary>Écran de paiement (US-060, US-063) : état rendu par le serveur, compte à rebours, clés d'idempotence, hors connexion, carte.</summary>
public class PaymentViewModelTests
{
    private const string Phone = "+2250700000000";
    private static readonly Guid Id = Guid.NewGuid();

    private readonly FakeAppointmentApi _appointments = new();
    private readonly FakePaymentApi _payments = new();
    private readonly FakeTokens _tokens = new();
    private readonly FakeBrowser _browser = new();
    private readonly MonotonicTime _clock = new();
    private readonly List<TimeSpan> _delays = [];

    public PaymentViewModelTests() => Server(Pending());

    private static AppointmentModel Pending(int seconds = 900) => Appointment(status: AppointmentStatuses.PendingPayment) with
    {
        Id = Id,
        PaymentMode = PaymentModes.Online,
        OnlineAmountXof = 5000,
        OnlineAmountKind = OnlineAmountKinds.Deposit,
        HoldRemainingSeconds = seconds,
    };

    private static PaymentModel Paid(string status, string channel = PaymentChannels.Orange, string? redirect = null, string? failure = null, int minute = 0) => new()
    {
        Id = Guid.NewGuid(),
        AppointmentId = Id,
        AmountXof = 5000,
        Channel = channel,
        Status = status,
        RedirectUrl = redirect,
        FailureReason = failure,
        PayerPhoneMasked = "+225******0000",
        CreatedAt = Now.AddMinutes(minute),
    };

    private void Server(AppointmentModel appointment) => _appointments.Appointment = ApiResult<AppointmentModel>.Success(appointment);

    private PaymentViewModel Create() => new(_appointments, _payments, _tokens, _browser, _clock, span =>
    {
        _delays.Add(span);
        return Task.CompletedTask;
    });

    private async Task<PaymentViewModel> ReadyAsync(string channel = PaymentChannels.Orange, string phone = Phone)
    {
        var model = Create();
        await model.LoadAsync(Id);
        model.SelectChannel(channel);
        model.PayerPhone = phone;
        return model;
    }

    private void Refuse(string code, int status = 409) => _payments.Initiate = _ => ApiResult<PaymentModel>.Failure(Problem(code, status));

    [Fact]
    public async Task Given_APendingAppointment_When_Loading_Then_ItCanBePaidWithTheServerDeadline()
    {
        var model = Create();

        await model.LoadAsync(Id);

        model.State.ShouldBe(PaymentScreenState.Ready);
        model.RemainingSeconds.ShouldBe(900);
        model.Appointment!.OnlineAmountXof.ShouldBe(5000);
        model.CanPay.ShouldBeFalse();
        model.Channels.ShouldBe(PaymentChannels.All);
        _payments.ListedFor.ShouldBe([Id]);
    }

    [Fact]
    public async Task Given_TimePassing_When_Ticking_Then_TheCountdownFollowsTheElapsedTimeAndTheDeadlineIsReadOnce()
    {
        var model = Create();
        await model.LoadAsync(Id);

        _clock.Advance(TimeSpan.FromSeconds(60));
        await model.TickAsync();
        model.RemainingSeconds.ShouldBe(840);
        _payments.ListedFor.Count.ShouldBe(1);

        Server(Appointment(status: AppointmentStatuses.Expired) with { Id = Id });
        _clock.Advance(TimeSpan.FromSeconds(900));
        await model.TickAsync();

        model.State.ShouldBe(PaymentScreenState.Expired);
        model.RemainingSeconds.ShouldBeNull();
        model.CanPay.ShouldBeFalse();
    }

    [Theory]
    [InlineData(AppointmentStatuses.PendingPayment, null, true)]
    [InlineData(AppointmentStatuses.PendingPayment, PaymentStatuses.Pending, true)]
    [InlineData(AppointmentStatuses.PendingPayment, PaymentStatuses.Succeeded, false)]
    [InlineData(AppointmentStatuses.Confirmed, PaymentStatuses.Succeeded, false)]
    [InlineData(AppointmentStatuses.Cancelled, null, false)]
    [InlineData(AppointmentStatuses.Expired, null, false)]
    public async Task Given_AStatusAndAPayment_When_Loading_Then_TheAmountIsDueOnlyWhileItCanBePaid(string appointment, string? payment, bool due)
    {
        Server(Pending() with { Status = appointment });
        _payments.Payments = payment is null ? [] : [Paid(payment)];
        var model = Create();

        await model.LoadAsync(Id);

        model.IsAmountDue.ShouldBe(due);
    }

    private static AppointmentModel Expired() => Appointment(status: AppointmentStatuses.Expired) with { Id = Id };

    [Theory]
    [InlineData(AppointmentStatuses.Confirmed, PaymentStatuses.Succeeded, PaymentScreenState.Confirmed)]
    [InlineData(AppointmentStatuses.Expired, PaymentStatuses.Refunded, PaymentScreenState.Expired)]
    public async Task Given_APaymentReceivedAfterTheDeadline_When_Ticking_Then_ItIsReadUntilConfirmedOrRefunded(string appointment, string payment, PaymentScreenState outcome)
    {
        Server(Expired());
        _payments.Payments = [Paid(PaymentStatuses.Succeeded)];
        var model = Create();
        await model.LoadAsync(Id);

        model.State.ShouldBe(PaymentScreenState.LatePaid);
        model.CanPay.ShouldBeFalse();

        Server(Expired() with { Status = appointment });
        _payments.Payments = [Paid(payment)];
        _clock.Advance(TimeSpan.FromSeconds(3));
        await model.TickAsync();

        model.State.ShouldBe(outcome);
        _clock.Advance(TimeSpan.FromSeconds(30));
        await model.TickAsync();
        _payments.ListedFor.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_AnExpiredAppointmentWithAnOpenPayment_When_Ticking_Then_ItIsStillRead()
    {
        Server(Expired());
        _payments.Payments = [Paid(PaymentStatuses.Pending)];
        var model = Create();
        await model.LoadAsync(Id);
        _payments.Payments = [Paid(PaymentStatuses.Succeeded)];

        _clock.Advance(TimeSpan.FromSeconds(3));
        await model.TickAsync();

        model.State.ShouldBe(PaymentScreenState.LatePaid);
    }

    [Fact]
    public async Task Given_AValidNumber_When_Paying_Then_TheNumberIsSentOnceAndForgotten()
    {
        var model = await ReadyAsync(phone: "+225 07 00 00 00 00");
        _payments.Initiate = _ =>
        {
            _payments.Payments = [Paid(PaymentStatuses.Pending)];
            return ApiResult<PaymentModel>.Success(_payments.Payments[0]);
        };

        await model.PayAsync();

        _payments.Initiations.ShouldHaveSingleItem().Phone.ShouldBe(Phone);
        model.State.ShouldBe(PaymentScreenState.Waiting);
        model.PayerPhone.ShouldBeEmpty();
        model.Payment!.PayerPhoneMasked.ShouldBe("+225******0000");
        model.CanPay.ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("0700000000")]
    [InlineData("+22507")]
    public async Task Given_AMalformedNumber_When_Paying_Then_NothingIsSent(string phone)
    {
        var model = await ReadyAsync(phone: phone);

        await model.PayAsync();

        model.ErrorKey.ShouldBe("payment.invalid_phone");
        _payments.Initiations.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AWaitingPayment_When_TheServerConfirms_Then_OnlyThenIsItShownAsConfirmed()
    {
        _payments.Payments = [Paid(PaymentStatuses.Pending)];
        var model = Create();
        await model.LoadAsync(Id);

        _clock.Advance(TimeSpan.FromSeconds(2));
        await model.TickAsync();
        model.State.ShouldBe(PaymentScreenState.Waiting);
        _payments.ListedFor.Count.ShouldBe(1);

        _payments.Payments = [Paid(PaymentStatuses.Succeeded)];
        _clock.Advance(TimeSpan.FromSeconds(2));
        await model.TickAsync();
        model.State.ShouldBe(PaymentScreenState.Received);

        Server(Appointment() with { Id = Id });
        _clock.Advance(TimeSpan.FromSeconds(3));
        await model.TickAsync();
        model.State.ShouldBe(PaymentScreenState.Confirmed);
    }

    [Fact]
    public async Task Given_AFailedPayment_When_Reopening_Then_TheReasonIsShownAndAnotherTryIsOffered()
    {
        _payments.Payments = [Paid(PaymentStatuses.Failed, failure: "declined")];
        var model = Create();

        await model.LoadAsync(Id);

        model.State.ShouldBe(PaymentScreenState.Ready);
        model.FailureKey.ShouldBe("payment.failure.declined");
    }

    [Fact]
    public async Task Given_ACancelledAppointment_When_Loading_Then_NothingIsLeftToPay()
    {
        Server(Appointment(status: AppointmentStatuses.Cancelled) with { Id = Id });
        var model = Create();

        await model.LoadAsync(Id);

        model.State.ShouldBe(PaymentScreenState.Closed);
    }

    [Fact]
    public async Task Given_ARefusalProcessedByTheServer_When_PayingAgain_Then_ANewKeyIsUsed()
    {
        var model = await ReadyAsync();
        Refuse("payment.already_in_progress");

        await model.PayAsync();
        await model.PayAsync();

        model.ErrorKey.ShouldNotBeEmpty();
        _payments.Initiations.Count.ShouldBe(2);
        _payments.Initiations[1].Key.ShouldNotBe(_payments.Initiations[0].Key);
    }

    [Theory]
    [InlineData("gateway.upstream_unavailable", 502)]
    [InlineData("common.unexpected", 500)]
    [InlineData("auth.unauthorized", 401)]
    [InlineData("rate_limit.exceeded", 429)]
    [InlineData("idempotency.in_progress", 409)]
    public async Task Given_AnUnknownOutcome_When_PayingAgain_Then_TheSameKeyAndBodyAreSent(string code, int status)
    {
        var model = await ReadyAsync();
        Refuse(code, status);

        await model.PayAsync();
        // Après une coupure, l'écran relit le serveur avant de laisser payer à nouveau.
        await model.LoadAsync(Id);
        model.SelectChannel(PaymentChannels.Orange);
        model.PayerPhone = Phone;
        await model.PayAsync();

        _payments.Initiations.Count.ShouldBe(2);
        _payments.Initiations[1].ShouldBe(_payments.Initiations[0]);
    }

    [Fact]
    public async Task Given_ANetworkFailure_When_Paying_Then_NothingIsAnnouncedAndTheScreenSaysOffline()
    {
        var model = await ReadyAsync();
        _payments.Initiate = _ => ApiResult<PaymentModel>.Failure(Offline);

        await model.PayAsync();

        model.ErrorKey.ShouldBe("payment.offline");
        model.IsOffline.ShouldBeTrue();
        model.CanPay.ShouldBeFalse();
        model.State.ShouldBe(PaymentScreenState.Ready);
    }

    [Fact]
    public async Task Given_ANetworkFailure_When_AnotherChannelIsTried_Then_ItIsANewAttempt()
    {
        var model = await ReadyAsync();
        _payments.Initiate = _ => ApiResult<PaymentModel>.Failure(Problem("common.unexpected", 500));
        await model.PayAsync();

        model.SelectChannel(PaymentChannels.Wave);
        await model.PayAsync();

        _payments.Initiations[1].Key.ShouldNotBe(_payments.Initiations[0].Key);
    }

    [Fact]
    public async Task Given_PaymentNotReady_When_Paying_Then_ItRetriesWithANewKeyUntilItPasses()
    {
        var model = await ReadyAsync();
        _payments.Initiate = count => count < 3
            ? ApiResult<PaymentModel>.Failure(Problem("payment.appointment_not_ready"))
            : ApiResult<PaymentModel>.Success(Paid(PaymentStatuses.Pending));

        await model.PayAsync();

        _payments.Initiations.Count.ShouldBe(3);
        _payments.Initiations.Select(i => i.Key).Distinct().Count().ShouldBe(3);
        _payments.Initiations.Select(i => i.Phone).Distinct().ShouldHaveSingleItem();
        _delays.Count.ShouldBe(2);
        model.ErrorKey.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_PaymentNeverReady_When_Paying_Then_TheRetriesAreBounded()
    {
        var model = await ReadyAsync();
        Refuse("payment.appointment_not_ready");

        await model.PayAsync();

        _payments.Initiations.Count.ShouldBe(PaymentViewModel.NotReadyAttempts);
        model.ErrorKey.ShouldNotBeEmpty();
        model.CanPay.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ALostConnection_When_Polling_Then_TheLastStateIsMarkedStaleUntilTheServerAnswers()
    {
        _payments.Payments = [Paid(PaymentStatuses.Pending)];
        var model = Create();
        await model.LoadAsync(Id);

        _appointments.Appointment = ApiResult<AppointmentModel>.Failure(Offline);
        _clock.Advance(TimeSpan.FromSeconds(3));
        await model.TickAsync();

        model.IsOffline.ShouldBeTrue();
        model.ErrorKey.ShouldBe("payment.offline");
        model.State.ShouldBe(PaymentScreenState.Waiting);
        model.CanOpenPaymentPage.ShouldBeFalse();

        Server(Pending(600));
        _clock.Advance(TimeSpan.FromSeconds(3));
        await model.TickAsync();

        model.IsOffline.ShouldBeFalse();
        model.ErrorKey.ShouldBeEmpty();
        model.RemainingSeconds.ShouldBe(600);
    }

    [Fact]
    public async Task Given_ACardPayment_When_Initiated_Then_ThePageOfTheProviderOpensInTheSystemBrowserWithoutAnyNumber()
    {
        var model = await ReadyAsync(PaymentChannels.Card);
        _payments.Initiate = _ =>
        {
            _payments.Payments = [Paid(PaymentStatuses.Pending, PaymentChannels.Card, "https://pay.example/checkout/1")];
            return ApiResult<PaymentModel>.Success(_payments.Payments[0]);
        };

        await model.PayAsync();

        _payments.Initiations.ShouldHaveSingleItem().Phone.ShouldBeNull();
        model.IsMobileMoney.ShouldBeFalse();
        _browser.Opened.ShouldHaveSingleItem().ToString().ShouldBe("https://pay.example/checkout/1");
        model.State.ShouldBe(PaymentScreenState.Waiting);
    }

    [Fact]
    public async Task Given_AnUnsafeAddress_When_Opening_Then_NothingIsOpened()
    {
        _payments.Payments = [Paid(PaymentStatuses.Pending, PaymentChannels.Card, "intent://steal")];
        var model = Create();
        await model.LoadAsync(Id);

        await model.OpenPaymentPageAsync();

        _browser.Opened.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NoSession_When_Loading_Then_SignInIsAsked()
    {
        _tokens.AccessToken = null;
        var model = Create();

        await model.LoadAsync(Id);

        model.ErrorKey.ShouldBe("payment.sign_in");
        model.State.ShouldBe(PaymentScreenState.Unknown);
    }

    /// <summary>ANO-17-012 : le compte à rebours ne se fige pas pendant un échange avec le serveur.</summary>
    [Fact]
    public async Task Given_ARequestInProgress_When_Ticking_Then_TheCountdownKeepsMoving()
    {
        var model = await ReadyAsync();
        int? during = null;
        _payments.Initiate = _ =>
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            model.TickAsync().GetAwaiter().GetResult();
            during = model.RemainingSeconds;
            return ApiResult<PaymentModel>.Failure(Problem("payment.already_pending"));
        };

        await model.PayAsync();

        during.ShouldBe(899);
    }

    /// <summary>ANO-17-012 : un petit écart (arrondi, trajet, horloge du serveur recalée) ne fait ni sauter ni reculer l'affichage, un écart réel est repris.</summary>
    [Theory]
    [InlineData(896, 897)]
    [InlineData(898, 897)]
    [InlineData(899, 897)]
    [InlineData(902, 897)]
    [InlineData(892, 897)]
    [InlineData(891, 891)]
    [InlineData(600, 600)]
    public async Task Given_ACountdown_When_TheServerIsReadAgain_Then_OnlyARealDifferenceMovesIt(int server, int expected)
    {
        _payments.Payments = [Paid(PaymentStatuses.Pending)];
        var model = Create();
        await model.LoadAsync(Id);

        Server(Pending(server));
        _clock.Advance(TimeSpan.FromSeconds(3));
        await model.TickAsync();

        _payments.ListedFor.Count.ShouldBe(2);
        model.RemainingSeconds.ShouldBe(expected);
    }

    [Fact]
    public async Task Given_AnotherPatientsAppointment_When_Loading_Then_TheRefusalIsShown()
    {
        _appointments.Appointment = ApiResult<AppointmentModel>.Failure(Problem("appointment.not_found", 404));
        var model = Create();

        await model.LoadAsync(Id);

        model.ErrorKey.ShouldBe("errors.appointment.not_found");
        _payments.ListedFor.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NothingLoadedOrNotReady_When_TickingOrPaying_Then_NothingHappens()
    {
        var model = Create();

        await model.TickAsync();
        await model.PayAsync();

        _payments.ListedFor.ShouldBeEmpty();
        _payments.Initiations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Given_AnotherAppointmentOpenedMeanwhile_When_AnAnswerArrives_Then_ItIsIgnored(int step)
    {
        var model = await ReadyAsync();
        var other = Guid.NewGuid();
        // La réponse (ou l'attente avant le nouvel essai) arrive après l'ouverture d'un autre rendez-vous.
        _payments.Initiate = _ =>
        {
            if (step == 1)
            {
                model.LoadAsync(other).GetAwaiter().GetResult();
            }

            return ApiResult<PaymentModel>.Failure(Problem("payment.appointment_not_ready"));
        };
        if (step == 2)
        {
            model = new PaymentViewModel(_appointments, _payments, _tokens, _browser, _clock, _ => model.LoadAsync(other));
            await model.LoadAsync(Id);
            model.SelectChannel(PaymentChannels.Orange);
            model.PayerPhone = Phone;
        }

        await model.PayAsync();

        _payments.Initiations.ShouldHaveSingleItem();
        model.ErrorKey.ShouldBeEmpty();
    }
}

/// <summary>Horloge à temps écoulé contrôlé.</summary>
internal sealed class MonotonicTime : TimeProvider
{
    private long _timestamp;

    public override long TimestampFrequency => 1000;

    public override long GetTimestamp() => _timestamp;

    public override DateTimeOffset GetUtcNow() => Now.AddMilliseconds(_timestamp);

    public void Advance(TimeSpan delta) => _timestamp += (long)delta.TotalMilliseconds;
}

internal sealed class FakePaymentApi : IPaymentApi
{
    public List<PaymentModel> Payments { get; set; } = [];

    public ApiResult<PaymentListing>? Listing { get; set; }

    public Func<int, ApiResult<PaymentModel>> Initiate { get; set; } = _ => ApiResult<PaymentModel>.Success(new PaymentModel { Status = PaymentStatuses.Pending });

    public List<(Guid AppointmentId, string Channel, string? Phone, Guid Key)> Initiations { get; } = [];

    public List<Guid?> ListedFor { get; } = [];

    public Task<ApiResult<PaymentModel>> InitiateAsync(Guid appointmentId, string channel, string? payerPhone, Guid idempotencyKey, CancellationToken cancellationToken = default)
    {
        Initiations.Add((appointmentId, channel, payerPhone, idempotencyKey));
        return Task.FromResult(Initiate(Initiations.Count));
    }

    public Task<ApiResult<PaymentListing>> ListMineAsync(Guid? appointmentId = null, int page = 1, CancellationToken cancellationToken = default)
    {
        ListedFor.Add(appointmentId);
        return Task.FromResult(Listing ?? ApiResult<PaymentListing>.Success(new PaymentListing(Payments, Payments.Count)));
    }
}

internal sealed class FakeBrowser : IExternalBrowser
{
    public List<Uri> Opened { get; } = [];

    public Task OpenAsync(Uri address)
    {
        Opened.Add(address);
        return Task.CompletedTask;
    }
}
