using System.Diagnostics.Metrics;
using Healthy.Payment.Application.Commands.InitiatePayment;
using Healthy.Payment.Application.Commands.ReceivePaymentNotification;
using Healthy.Payment.Application.IntegrationEvents;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Application.Services;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Shouldly;

namespace Healthy.Payment.Application.Tests;

/// <summary>Règles d'initiation et de vérification avec un agrégateur factice : réponses incohérentes, injoignable, succès tardif.</summary>
public sealed class PaymentFlowTests
{
    private sealed class FixedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 3, 10, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Outbox(List<string> published) : IOutboxWriter
    {
        public Task EnqueueAsync<TEvent>(string routingKey, TEvent integrationEvent, CancellationToken cancellationToken = default)
            where TEvent : IntegrationEvent
        {
            published.Add(routingKey);
            return Task.CompletedTask;
        }
    }

    private sealed class Runner : IPaymentTransactionRunner
    {
        public Task<T> RunAsync<T>(Guid appointmentId, Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default) =>
            cancellationToken.IsCancellationRequested ? Task.FromCanceled<T>(cancellationToken) : action(cancellationToken);
    }

    /// <summary>Horloge dont les minuteries ne partent que sur demande : le délai de soumission est déclenché par le test.</summary>
    private sealed class ManualTimers : TimeProvider
    {
        private readonly List<(TimerCallback Callback, object? State, TimeSpan Due)> _timers = [];

        public override DateTimeOffset GetUtcNow() => new(2026, 3, 10, 9, 0, 0, TimeSpan.Zero);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _timers.Add((callback, state, dueTime));
            return Mock.Of<ITimer>();
        }

        public void Elapse()
        {
            foreach (var timer in _timers.ToList())
                timer.Callback(timer.State);
        }

        public IReadOnlyList<TimeSpan> Delays => _timers.Select(t => t.Due).ToList();
    }

    private readonly FixedClock _clock = new();
    private readonly List<PaymentTransaction> _payments = [];
    private readonly List<Refund> _refunds = [];
    private readonly List<string> _published = [];
    private readonly Mock<IPaymentRepository> _paymentRepository = new();
    private readonly Mock<IRefundRepository> _refundRepository = new();
    private readonly Mock<IPayableAppointmentRepository> _appointments = new();
    private readonly Mock<IPaymentProvider> _provider = new();
    private readonly Outbox _outbox;
    private readonly PayableAppointment _appointment;

    public PaymentFlowTests()
    {
        _outbox = new Outbox(_published);
        _appointment = PayableAppointment.Create(Guid.NewGuid(), Guid.NewGuid(), "RDV-1", Guid.NewGuid(), Guid.NewGuid());
        _appointment.RequestPayment(10_000, _clock.Now.UtcDateTime.AddMinutes(15));

        _paymentRepository.Setup(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => _payments.SingleOrDefault(p => p.Id == id));
        _paymentRepository.Setup(r => r.ListByAppointmentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => _payments.ToList());
        _paymentRepository.Setup(r => r.Add(It.IsAny<PaymentTransaction>())).Callback<PaymentTransaction>(_payments.Add);
        _refundRepository.Setup(r => r.ListByPaymentsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => _refunds.ToList());
        _refundRepository.Setup(r => r.Add(It.IsAny<Refund>())).Callback<Refund>(_refunds.Add);
        _appointments.Setup(r => r.GetAsync(_appointment.AppointmentId, It.IsAny<CancellationToken>())).ReturnsAsync(_appointment);
        _provider.SetupGet(p => p.Code).Returns("simulator");
    }

    private PaymentSettlement Settlement() => new(
        _paymentRepository.Object, _refundRepository.Object, _appointments.Object, _provider.Object, new Runner(), Mock.Of<IEstablishmentContextAccessor>(),
        _outbox, new PaymentMetrics(), _clock, NullLogger<PaymentSettlement>.Instance);

    private PaymentTransaction NewPayment(bool accepted = true)
    {
        var payment = PaymentTransaction.Initiate(
            _appointment.AppointmentId, "RDV-1", _appointment.EstablishmentId, _appointment.PatientId, _appointment.BookedByPatientId, 10_000,
            PaymentChannel.Wave, null, "simulator", _clock.Now.UtcDateTime);
        if (accepted)
            payment.Accept("ref", null, TransitionSource.Request, _clock.Now.UtcDateTime);
        _payments.Add(payment);
        return payment;
    }

    private void ProviderAnswers(ProviderPaymentStatus status) =>
        _provider.Setup(p => p.GetStatusAsync(It.IsAny<ProviderPaymentLookup>(), It.IsAny<CancellationToken>())).ReturnsAsync(status);

    private Task CheckAsync(PaymentTransaction payment) => Settlement().CheckAsync(
        new PaymentKey(payment.Id, payment.EstablishmentId, payment.AppointmentId), TransitionSource.Webhook, null);

    [Theory]
    [InlineData(9_999, true, "ref")]
    [InlineData(10_000, false, "ref")]
    [InlineData(10_000, true, "another-ref")]
    public async Task Given_ProviderAnswerThatDoesNotMatch_When_Checked_Then_NeverConfirmed(int amount, bool sameMerchant, string reference)
    {
        var payment = NewPayment();
        ProviderAnswers(new ProviderPaymentStatus(ProviderState.Succeeded, reference, amount, sameMerchant ? payment.Id : Guid.NewGuid()));

        await CheckAsync(payment);

        payment.Status.ShouldBe(PaymentStatus.Pending);
        _published.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ProviderUnavailable_When_Checked_Then_StaysOpenAndIsRescheduled()
    {
        var payment = NewPayment();
        _provider.Setup(p => p.GetStatusAsync(It.IsAny<ProviderPaymentLookup>(), It.IsAny<CancellationToken>())).ThrowsAsync(new ProviderUnavailableException("down"));
        _clock.Now = _clock.Now.AddMinutes(5);

        await CheckAsync(payment);

        payment.Status.ShouldBe(PaymentStatus.Pending);
        payment.NextCheckAt.ShouldBe(_clock.Now.UtcDateTime.AddMinutes(2));
    }

    [Theory]
    [InlineData(119, PaymentStatus.Initiated)]
    [InlineData(120, PaymentStatus.Failed)]
    public async Task Given_ReferenceUnknownToTheProvider_When_Checked_Then_FailedOnlyAfterTwoMinutes(int ageSeconds, PaymentStatus expected)
    {
        var payment = NewPayment(accepted: false);
        ProviderAnswers(new ProviderPaymentStatus(ProviderState.Unknown));
        _clock.Now = _clock.Now.AddSeconds(ageSeconds);

        await CheckAsync(payment);

        payment.Status.ShouldBe(expected);
        _published.Count.ShouldBe(expected == PaymentStatus.Failed ? 1 : 0);
    }

    [Fact]
    public async Task Given_StillPendingAfterADay_When_Checked_Then_NeverFailedAutomatically()
    {
        var payment = NewPayment();
        ProviderAnswers(new ProviderPaymentStatus(ProviderState.Pending));
        _clock.Now = _clock.Now.AddHours(30);

        await CheckAsync(payment);

        payment.Status.ShouldBe(PaymentStatus.Pending);
        payment.NextCheckAt.ShouldBeNull();
    }

    [Fact]
    public async Task Given_FailedPayment_When_TheSuccessArrivesLateAndAgain_Then_StaysFailedWithOneFullRefundAndNoSuccessEvent()
    {
        var payment = NewPayment();
        payment.Fail(PaymentFailureReason.Timeout, TransitionSource.Polling, _clock.Now.UtcDateTime);
        ProviderAnswers(new ProviderPaymentStatus(ProviderState.Succeeded, "ref", 10_000, payment.Id));

        await CheckAsync(payment);
        await CheckAsync(payment);

        payment.Status.ShouldBe(PaymentStatus.Failed);
        _refunds.ShouldHaveSingleItem().AmountXof.ShouldBe(10_000);
        _published.ShouldBeEmpty();
    }

    private InitiatePaymentCommandHandler Initiation(params string[] allowedHosts) => Initiation(_clock, allowedHosts);

    private InitiatePaymentCommandHandler Initiation(TimeProvider clock, params string[] allowedHosts)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.PatientId).Returns(_appointment.PatientId);
        var guard = new Mock<IAccessGuard>();
        guard.Setup(g => g.IsSelfOrGuardianAsync(_appointment.PatientId, It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        return new InitiatePaymentCommandHandler(
            user.Object, guard.Object, _paymentRepository.Object, _refundRepository.Object, _appointments.Object, _provider.Object, new Runner(),
            Mock.Of<IPaymentSystemAccess>(), Mock.Of<IEstablishmentContextAccessor>(), _outbox,
            Options.Create(new PaymentOptions { AllowedRedirectHosts = allowedHosts }), new PaymentMetrics(), clock,
            NullLogger<InitiatePaymentCommandHandler>.Instance);
    }

    [Fact]
    public async Task Given_ProviderUnreachable_When_Initiating_Then_TheTransactionStaysInitiated()
    {
        _provider.Setup(p => p.InitiateAsync(It.IsAny<ProviderInitiationRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new ProviderUnavailableException("down"));

        var result = await Initiation("pay.example").HandleAsync(new InitiatePaymentCommand(_appointment.AppointmentId, "card", null), CancellationToken.None);

        result.Value.Status.ShouldBe("initiated");
    }

    [Theory]
    [InlineData("https://pay.example/x", "pending")]
    [InlineData("https://evil.example/x", "failed")]
    [InlineData("http://pay.example/x", "failed")]
    public async Task Given_RedirectUrl_When_Initiating_Then_OnlyAllowedHttpsHostsAreReturned(string url, string status)
    {
        _provider.Setup(p => p.InitiateAsync(It.IsAny<ProviderInitiationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProviderInitiation(true, "ref", url));

        var result = await Initiation("pay.example").HandleAsync(new InitiatePaymentCommand(_appointment.AppointmentId, "card", null), CancellationToken.None);

        result.Value.Status.ShouldBe(status);
        result.Value.RedirectUrl.ShouldBe(status == "pending" ? url : null);
    }

    [Fact]
    public async Task Given_RequestAbortedRightAfterTheProviderAccepted_When_Initiating_Then_ReferenceAndRedirectUrlAreRecorded()
    {
        using var request = new CancellationTokenSource();
        _provider.Setup(p => p.InitiateAsync(It.IsAny<ProviderInitiationRequest>(), It.IsAny<CancellationToken>()))
            .Callback(request.Cancel)
            .ReturnsAsync(new ProviderInitiation(true, "ref", "https://pay.example/x"));

        await Initiation("pay.example").HandleAsync(new InitiatePaymentCommand(_appointment.AppointmentId, "card", null), request.Token);

        var payment = _payments.ShouldHaveSingleItem();
        payment.Status.ShouldBe(PaymentStatus.Pending);
        payment.ProviderReference.ShouldBe("ref");
        payment.RedirectUrl.ShouldBe("https://pay.example/x");
    }

    [Fact]
    public async Task Given_AProviderThatNeverAnswers_When_TheSubmissionDeadlineElapses_Then_TheTransactionStaysInitiated()
    {
        var timers = new ManualTimers();
        _provider.Setup(p => p.InitiateAsync(It.IsAny<ProviderInitiationRequest>(), It.IsAny<CancellationToken>()))
            .Returns(async (ProviderInitiationRequest _, CancellationToken token) =>
            {
                var pending = Task.Delay(Timeout.InfiniteTimeSpan, token);
                timers.Elapse();
                await pending.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
                return new ProviderInitiation(true, "ref", null);
            });

        var result = await Initiation(timers, "pay.example")
            .HandleAsync(new InitiatePaymentCommand(_appointment.AppointmentId, "card", null), CancellationToken.None);

        result.Value.Status.ShouldBe("initiated");
        timers.Delays.ShouldContain(TimeSpan.FromSeconds(30));
    }

    private Task<Result> NotifyAsync(PaymentTransaction payment)
    {
        var body = new byte[] { 1 };
        _provider.Setup(p => p.VerifyWebhook("signature", "timestamp", It.IsAny<ReadOnlyMemory<byte>>()))
            .Returns(new WebhookVerification(WebhookOutcome.Valid, "ref", payment.Id));
        _paymentRepository.Setup(r => r.FindKeyAsync("ref", payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PaymentKey(payment.Id, payment.EstablishmentId, payment.AppointmentId));
        var handler = new ReceivePaymentNotificationCommandHandler(
            _provider.Object, _paymentRepository.Object, Settlement(), Mock.Of<IPaymentSystemAccess>(), new PaymentMetrics());
        return handler.HandleAsync(new ReceivePaymentNotificationCommand("simulator", "signature", "timestamp", body), CancellationToken.None);
    }

    private void ProviderKnowsTheReferenceOnly(ProviderPaymentStatus answer) =>
        _provider.Setup(p => p.GetStatusAsync(It.IsAny<ProviderPaymentLookup>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProviderPaymentLookup lookup, CancellationToken _) =>
                lookup.ProviderReference == "ref" ? answer : new ProviderPaymentStatus(ProviderState.Unknown));

    [Fact]
    public async Task Given_ATransactionWithoutReference_When_ASignedNotificationArrives_Then_SucceededAndPublished()
    {
        var payment = NewPayment(accepted: false);
        ProviderKnowsTheReferenceOnly(new ProviderPaymentStatus(ProviderState.Succeeded, "ref", 10_000, payment.Id));

        await NotifyAsync(payment);

        payment.Status.ShouldBe(PaymentStatus.Succeeded);
        payment.ProviderReference.ShouldBe("ref");
        _published.ShouldBe(["payment.succeeded"]);
    }

    [Fact]
    public async Task Given_AFailedTransactionWithoutReference_When_ASignedNotificationArrives_Then_TheLateSuccessIsRefunded()
    {
        var payment = NewPayment(accepted: false);
        payment.Fail(PaymentFailureReason.ProviderError, TransitionSource.Polling, _clock.Now.UtcDateTime);
        ProviderKnowsTheReferenceOnly(new ProviderPaymentStatus(ProviderState.Succeeded, "ref", 10_000, payment.Id));

        await NotifyAsync(payment);

        payment.Status.ShouldBe(PaymentStatus.Failed);
        payment.ProviderReference.ShouldBe("ref");
        _refunds.ShouldHaveSingleItem().AmountXof.ShouldBe(10_000);
        _published.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(9_999, true)]
    [InlineData(10_000, false)]
    public async Task Given_ANotifiedReferenceWhoseAnswerDoesNotMatch_When_Notified_Then_NeverConfirmed(int amount, bool sameMerchant)
    {
        var payment = NewPayment(accepted: false);
        ProviderKnowsTheReferenceOnly(new ProviderPaymentStatus(ProviderState.Succeeded, "ref", amount, sameMerchant ? payment.Id : Guid.NewGuid()));

        await NotifyAsync(payment);

        payment.Status.ShouldBe(PaymentStatus.Initiated);
        _published.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ProviderState.Pending)]
    [InlineData(ProviderState.Failed)]
    public async Task Given_ANotifiedReferenceOfAnotherTransaction_When_Notified_Then_NeitherAttachedNorFailed(ProviderState state)
    {
        var payment = NewPayment(accepted: false);
        ProviderKnowsTheReferenceOnly(new ProviderPaymentStatus(state, "ref", 10_000, Guid.NewGuid()));

        await NotifyAsync(payment);

        payment.Status.ShouldBe(PaymentStatus.Initiated);
        payment.ProviderReference.ShouldBeNull();
        _published.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ATimeoutOnOnePayment_When_Reconciling_Then_TheNextOnesAreStillChecked()
    {
        var first = new PaymentKey(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var second = new PaymentKey(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        _paymentRepository.Setup(r => r.ListDueChecksAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([first, second]);
        var settlement = new Mock<IPaymentSettlement>();
        settlement.SetReturnsDefault(Task.CompletedTask);
        settlement.Setup(s => s.CheckAsync(first, It.IsAny<TransitionSource>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("HTTP timeout"));
        var reconciliation = new PaymentReconciliation(
            _paymentRepository.Object, settlement.Object, Mock.Of<IPaymentSystemAccess>(), new PaymentMetrics(), _clock, NullLogger<PaymentReconciliation>.Instance);

        await reconciliation.RunAsync();

        settlement.Verify(s => s.CheckAsync(second, TransitionSource.Polling, null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_ATimeoutOnOneRefund_When_FollowingUp_Then_TheNextOnesAreStillSent()
    {
        var keys = new List<RefundKey>();
        for (var i = 0; i < 2; i++)
        {
            var payment = NewPayment();
            payment.Succeed("ref", TransitionSource.Webhook, _clock.Now.UtcDateTime);
            var refund = Refund.Request(payment, 10_000, RefundCause.UnappliedPayment, null, _clock.Now.UtcDateTime);
            _refunds.Add(refund);
            keys.Add(new RefundKey(refund.Id, payment.Id, payment.EstablishmentId, payment.AppointmentId));
        }

        _refundRepository.Setup(r => r.ListDueAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(keys);
        _refundRepository.Setup(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => _refunds.SingleOrDefault(r => r.Id == id));
        _provider.SetupSequence(p => p.RefundAsync(It.IsAny<ProviderRefundRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("HTTP timeout"))
            .ReturnsAsync(new ProviderRefundSubmission(true, "refund-ref"));
        var followUp = new RefundFollowUp(
            _paymentRepository.Object, _refundRepository.Object, _provider.Object, new Runner(), Mock.Of<IPaymentSystemAccess>(),
            Mock.Of<IEstablishmentContextAccessor>(), _outbox, new PaymentMetrics(), _clock, NullLogger<RefundFollowUp>.Instance);

        await followUp.RunAsync();

        _refunds[1].Status.ShouldBe(RefundStatus.Pending);
    }

    private AppointmentBookedIntegrationEvent Booked(string paymentMode) => new()
    {
        EstablishmentId = _appointment.EstablishmentId,
        AppointmentId = _appointment.AppointmentId,
        Code = "RDV-1",
        PatientId = _appointment.PatientId,
        BookedByPatientId = _appointment.BookedByPatientId,
        PaymentMode = paymentMode,
        AmountXof = 10_000
    };

    private AppointmentBookedIntegrationEventHandler BookedHandler() =>
        new(_paymentRepository.Object, new Runner(), Mock.Of<IEstablishmentContextAccessor>(), _clock);

    [Fact]
    public async Task Given_ASucceededPayment_When_TheOnlineBookingIsAnnouncedTwice_Then_AppliedOnceAtTheFirstInstant()
    {
        var payment = NewPayment();
        payment.Succeed("ref", TransitionSource.Webhook, _clock.Now.UtcDateTime);
        var first = _clock.Now.UtcDateTime;

        await BookedHandler().HandleAsync(Booked("online"));
        _clock.Now = _clock.Now.AddHours(1);
        await BookedHandler().HandleAsync(Booked("online"));

        payment.AppliedAt.ShouldBe(first);
        payment.Status.ShouldBe(PaymentStatus.Succeeded);
        _published.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnOnSiteBooking_When_Announced_Then_Ignored()
    {
        await BookedHandler().HandleAsync(Booked("on_site"));

        _paymentRepository.Verify(r => r.ListByAppointmentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_NoSucceededPayment_When_AnOnlineBookingIsAnnounced_Then_ItFailsSoThatTheMessageIsRetried()
    {
        var payment = NewPayment();

        await Should.ThrowAsync<InvalidOperationException>(() => BookedHandler().HandleAsync(Booked("online")));

        payment.AppliedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Given_UnappliedSuccesses_When_Reconciling_Then_TheGaugeCountsThem()
    {
        _paymentRepository.Setup(r => r.ListDueChecksAsync(It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _paymentRepository.Setup(r => r.CountSuccessNotAppliedAsync(_clock.Now.UtcDateTime.AddMinutes(-15), It.IsAny<CancellationToken>())).ReturnsAsync(2);
        using var metrics = new PaymentMetrics();
        var measured = 0;
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, l) =>
            {
                if (ReferenceEquals(instrument.Meter, metrics.Meter) && instrument.Name == "healthy.payment.success_not_applied")
                    l.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<int>((_, value, _, _) => measured = value);
        listener.Start();

        await new PaymentReconciliation(
            _paymentRepository.Object, Mock.Of<IPaymentSettlement>(), Mock.Of<IPaymentSystemAccess>(), metrics, _clock, NullLogger<PaymentReconciliation>.Instance)
            .RunAsync();
        listener.RecordObservableInstruments();

        measured.ShouldBe(2);
    }
}
