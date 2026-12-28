using Healthy.Payment.Application.Commands.InitiatePayment;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Application.Services;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents;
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
            action(cancellationToken);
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

    private InitiatePaymentCommandHandler Initiation(params string[] allowedHosts)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.PatientId).Returns(_appointment.PatientId);
        var guard = new Mock<IAccessGuard>();
        guard.Setup(g => g.IsSelfOrGuardianAsync(_appointment.PatientId, It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        return new InitiatePaymentCommandHandler(
            user.Object, guard.Object, _paymentRepository.Object, _refundRepository.Object, _appointments.Object, _provider.Object, new Runner(),
            Mock.Of<IPaymentSystemAccess>(), Mock.Of<IEstablishmentContextAccessor>(), _outbox,
            Options.Create(new PaymentOptions { AllowedRedirectHosts = allowedHosts }), new PaymentMetrics(), _clock,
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
}
