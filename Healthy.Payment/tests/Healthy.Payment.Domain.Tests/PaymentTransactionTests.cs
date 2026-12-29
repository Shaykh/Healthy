using Healthy.Payment.Domain;
using Shouldly;

namespace Healthy.Payment.Domain.Tests;

public class PaymentTransactionTests
{
    private static readonly DateTime Now = new(2026, 3, 10, 9, 0, 0, DateTimeKind.Utc);

    private static PaymentTransaction NewPayment() => PaymentTransaction.Initiate(
        Guid.NewGuid(), "RDV-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10_000, PaymentChannel.Orange, "+225*******10", "simulator", Now);

    private static PaymentTransaction Succeeded()
    {
        var payment = NewPayment();
        payment.Succeed("ref", TransitionSource.Webhook, Now);
        return payment;
    }

    [Fact]
    public void Given_NewPayment_When_Initiated_Then_InitiatedWithFirstCheckAndOneEvent()
    {
        var payment = NewPayment();

        payment.Status.ShouldBe(PaymentStatus.Initiated);
        payment.NextCheckAt.ShouldBe(Now.AddMinutes(2));
        payment.Events.Single().ToStatus.ShouldBe(PaymentStatus.Initiated);
    }

    [Fact]
    public void Given_InitiatedPayment_When_Succeeding_Then_ItGoesThroughPending()
    {
        var payment = Succeeded();

        payment.Events.Select(e => e.ToStatus).ShouldBe([PaymentStatus.Initiated, PaymentStatus.Pending, PaymentStatus.Succeeded]);
        payment.NextCheckAt.ShouldBeNull();
        payment.RedirectUrl.ShouldBeNull();
    }

    [Fact]
    public void Given_SucceededPayment_When_FailingOrSucceedingAgain_Then_Refused()
    {
        var payment = Succeeded();

        Should.Throw<InvalidOperationException>(() => payment.Fail(PaymentFailureReason.Declined, TransitionSource.Webhook, Now));
        Should.Throw<InvalidOperationException>(() => payment.Succeed("ref", TransitionSource.Webhook, Now));
    }

    [Fact]
    public void Given_FailedPayment_When_LateSuccess_Then_StaysFailedAndIsRecordedOnce()
    {
        var payment = NewPayment();
        payment.Fail(PaymentFailureReason.ProviderError, TransitionSource.Polling, Now);

        payment.RecordLateSuccess("ref", TransitionSource.Webhook, Now.AddMinutes(1));

        payment.Status.ShouldBe(PaymentStatus.Failed);
        payment.UnappliedAt.ShouldNotBeNull();
        payment.Events.Last().Kind.ShouldBe(PaymentEventKind.LateSuccess);
        Should.Throw<InvalidOperationException>(() => payment.RecordLateSuccess("ref", TransitionSource.Webhook, Now));
    }

    [Fact]
    public void Given_LateSuccess_When_ItsRefundSucceeds_Then_AJournalEntryIsWrittenAndTheStatusStaysFailed()
    {
        var payment = NewPayment();
        payment.Fail(PaymentFailureReason.ProviderError, TransitionSource.Polling, Now);
        payment.RecordLateSuccess("ref", TransitionSource.Webhook, Now.AddMinutes(1));

        payment.ApplyRefund(10_000, TransitionSource.Event, Now.AddMinutes(2));

        payment.Status.ShouldBe(PaymentStatus.Failed);
        var entry = payment.Events.Last();
        entry.Kind.ShouldBe(PaymentEventKind.Transition);
        entry.FromStatus.ShouldBe(PaymentStatus.Failed);
        entry.ToStatus.ShouldBe(PaymentStatus.Failed);
        entry.Source.ShouldBe(TransitionSource.Event);
        entry.OccurredAt.ShouldBe(Now.AddMinutes(2));
    }

    [Fact]
    public void Given_SucceededPayment_When_RefundedPartlyThenFully_Then_RefundedOnlyAtTheTotal()
    {
        var payment = Succeeded();

        payment.ApplyRefund(4_000, TransitionSource.BackOffice, Now);
        payment.Status.ShouldBe(PaymentStatus.Succeeded);
        Should.Throw<InvalidOperationException>(() => payment.ApplyRefund(6_001, TransitionSource.BackOffice, Now));
        payment.ApplyRefund(6_000, TransitionSource.BackOffice, Now);

        payment.Status.ShouldBe(PaymentStatus.Refunded);
        payment.RefundedAmountXof.ShouldBe(10_000);
    }

    [Fact]
    public void Given_PendingPayment_When_Anonymised_Then_NoDirectDataRemains()
    {
        var payment = NewPayment();
        payment.Accept("ref", "https://pay.example/1", TransitionSource.Request, Now);

        payment.Anonymise();

        payment.PayerPhoneMasked.ShouldBeNull();
        payment.RedirectUrl.ShouldBeNull();
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(29, 2)]
    [InlineData(30, 60)]
    [InlineData(23 * 60, 60)]
    public void Given_AgeOfTheTransaction_When_SchedulingTheNextCheck_Then_TheCadenceOfTheRuleApplies(int ageMinutes, int delayMinutes) =>
        RetrySchedule.NextCheck(Now, Now.AddMinutes(ageMinutes)).ShouldBe(Now.AddMinutes(ageMinutes + delayMinutes));

    [Fact]
    public void Given_AgeOverTwentyFourHoursAndAHalf_When_Scheduling_Then_NoMoreCheckButTheStatusIsUntouched()
    {
        RetrySchedule.NextCheck(Now, Now.AddHours(24.5)).ShouldBeNull();
        var payment = NewPayment();

        payment.ScheduleNextCheck(Now.AddHours(30));

        payment.IsOpen.ShouldBeTrue();
        payment.NextCheckAt.ShouldBeNull();
    }

    [Fact]
    public void Given_Refund_When_ThreeAttemptsFail_Then_FailedAndTheReferenceChangesAtEachAttempt()
    {
        var refund = Refund.Request(Succeeded(), 1_000, RefundCause.Manual, "raison", Now);
        var references = new List<string>();
        for (var i = 0; i < Refund.MaxAttempts; i++)
        {
            references.Add(refund.MerchantReference);
            refund.Submitted("p", Now);
            refund.AttemptFailed(Now, Now.AddMinutes(5));
        }

        refund.Status.ShouldBe(RefundStatus.Failed);
        references.Distinct().Count().ShouldBe(3);
    }

    [Fact]
    public void Given_AutomaticRefund_When_Requested_Then_NoReasonIsKept() =>
        Refund.Request(Succeeded(), 1_000, RefundCause.Cancellation, "ignored", Now).Reason.ShouldBeNull();

    [Theory]
    [InlineData("+2250700000010", true)]
    [InlineData("0700000010", false)]
    [InlineData("+225 07 00", false)]
    [InlineData(null, false)]
    public void Given_Phone_When_Validating_Then_E164Only(string? phone, bool valid) => PhoneNumbers.IsValid(phone).ShouldBe(valid);

    [Fact]
    public void Given_Phone_When_Masked_Then_OnlyPrefixAndLastTwoDigitsRemain()
    {
        var masked = PhoneNumbers.Mask("+2250700000010");

        masked.ShouldStartWith("+225");
        masked.ShouldEndWith("10");
        masked.ShouldNotContain("07000000");
    }

    [Fact]
    public void Given_CancellationBeforeThePaymentRequest_When_TheRequestArrives_Then_TheAppointmentStaysNotPayable()
    {
        var appointment = PayableAppointment.Create(Guid.NewGuid(), Guid.NewGuid(), "RDV-1", Guid.NewGuid(), Guid.NewGuid());
        appointment.Cancel(Now);

        appointment.RequestPayment(10_000, Now.AddMinutes(15));

        appointment.IsPayableAt(Now).ShouldBeFalse();
    }
}
