using System.Globalization;
using System.Net;
using System.Text.Json;
using Healthy.E2E.Tests.Seed;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// CT-17-002, 007 et 024 : paiement en ligne de bout en bout par la Gateway, avec le simulateur : succès, échec puis nouvel essai, déplacement, annulation
/// remboursée et succès tardif (créneau encore libre : confirmé ; créneau repris : remboursé, RG-063). Les deux paiements tardifs sont lancés d'abord et les autres
/// parcours joués pendant leur attente. La pile doit tourner avec une retenue courte (<c>HEALTHY_PAYMENT_HOLD_MINUTES=2</c>) et un succès tardif de 210 s
/// (<c>HEALTHY_SIMULATOR_LATE_SUCCESS_SECONDS=210</c>) : avec les valeurs de recette (15 minutes, 960 s), le test échoue aussitôt. Exige le mode Keycloak.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed class PaymentJourneyE2ETests
{
    private const string StackHint = "Start the stack with HEALTHY_PAYMENT_HOLD_MINUTES=2 and HEALTHY_SIMULATOR_LATE_SUCCESS_SECONDS=210.";

    /// <summary>Retenue maximale acceptée par le test, en secondes.</summary>
    private const int MaxHoldSeconds = 180;

    private readonly GatewayE2EFixture _fixture;
    private readonly ProfessionalPublisher _publisher;
    private readonly OnlinePaymentClient _payments;

    public PaymentJourneyE2ETests(GatewayE2EFixture fixture)
    {
        _fixture = fixture;
        _publisher = new ProfessionalPublisher(fixture);
        _payments = new OnlinePaymentClient(fixture, _publisher);
    }

    [Fact]
    public async Task Given_OnlinePayments_When_SucceedingFailingLateAndCancelling_Then_AppointmentsAndRefundsFollowTheRules()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The payment journey requires E2E:AuthMode=Keycloak.");

        // Praticien neuf ; les créneaux sont à trois jours, donc dans le délai d'annulation gratuite.
        var practitioner = await _publisher.PublishPractitionerAsync();
        var actId = await _publisher.WaitForPublishedActAsync(practitioner);
        var day = DateTime.UtcNow.Date.AddDays(3);
        var rule = await _publisher.CreateRuleAsync(practitioner, actId, day);
        rule.StatusCode.ShouldBe(HttpStatusCode.Created, await rule.Content.ReadAsStringAsync());
        var from = new DateTimeOffset(day, TimeSpan.Zero);
        var slots = await _publisher.SlotsAsync(practitioner.ProfessionalId, actId, from, from.AddDays(1), untilNotEmpty: true);

        // Deux paiements à succès tardif, lancés d'abord : le créneau du premier restera libre, celui du second sera repris.
        var freePhone = PatientOtpLogin.NewPhoneNumber();
        var (_, freePatient) = await _publisher.RegisterPatientAsync(freePhone);
        var takenPhone = PatientOtpLogin.NewPhoneNumber();
        var (_, takenPatient) = await _publisher.RegisterPatientAsync(takenPhone);
        var lateFree = await BookAsync(freePatient, practitioner, actId, slots[0]);
        var lateFreePayment = await _payments.PayAsync(freePatient, lateFree, scenario: 3);
        var lateTaken = await BookAsync(takenPatient, practitioner, actId, slots[1]);
        var lateTakenPayment = await _payments.PayAsync(takenPatient, lateTaken, scenario: 3);

        await FailThenSucceedThenCancelAsync(practitioner, actId, slots[2], slots[3]);

        // Les deux retenues expirent avant le succès tardif : l'état « expiré » est lu auprès du serveur avant de l'attendre.
        await WaitForExpiryAsync(freePatient, lateFree);
        await WaitForExpiryAsync(takenPatient, lateTaken);
        (await _publisher.SlotsAsync(practitioner.ProfessionalId, actId, from, from.AddDays(1))).Select(s => s.Id).ShouldContain(slots[1].Id);
        var (_, taker) = await _publisher.RegisterPatientAsync();
        await BookOnSiteAsync(taker, practitioner, actId, slots[1]);

        // Créneau encore libre : le paiement tardif confirme le rendez-vous (D9).
        var lateTimeout = TimeSpan.FromSeconds(240);
        await SeedWait.UntilAsync(
            $"the late payment confirms the appointment whose slot is still free. {StackHint}",
            () => _payments.ReadAppointmentAsync(freePatient, lateFree),
            a => a.GetProperty("status").GetString() == "confirmed",
            a => a.GetProperty("status").GetString()!,
            lateTimeout);
        await _payments.WaitForPaymentAsync(freePatient, lateFreePayment.GetProperty("id").GetGuid(), "succeeded");
        (await MailpitSms.WaitForAsync(freePhone, 1)).Count.ShouldBe(1);

        // Créneau repris : le paiement est intégralement remboursé et le rendez-vous reste expiré.
        var refunded = await _payments.WaitForPaymentAsync(takenPatient, lateTakenPayment.GetProperty("id").GetGuid(), "refunded", lateTimeout);
        var refund = refunded.GetProperty("refunds").EnumerateArray().ShouldHaveSingleItem();
        refund.GetProperty("cause").GetString().ShouldBe("unapplied_payment");
        refunded.GetProperty("refundedAmountXof").GetInt32().ShouldBe(refunded.GetProperty("amountXof").GetInt32());
        (await _payments.ReadAppointmentAsync(takenPatient, lateTaken)).GetProperty("status").GetString().ShouldBe("expired");
        var refundSms = (await MailpitSms.WaitForAsync(takenPhone, 1)).ShouldHaveSingleItem();
        refundSms.ShouldContain("rembourses");
    }

    /// <summary>Échec puis nouvel essai avec un autre opérateur, confirmation, déplacement, annulation remboursée.</summary>
    private async Task FailThenSucceedThenCancelAsync(
        ProfessionalPublisher.Practitioner practitioner, Guid actId, ProfessionalPublisher.SlotRow first, ProfessionalPublisher.SlotRow second)
    {
        var phone = PatientOtpLogin.NewPhoneNumber();
        var (_, patient) = await _publisher.RegisterPatientAsync(phone);
        var appointmentId = await BookAsync(patient, practitioner, actId, first);
        (await _publisher.SlotsAsync(practitioner.ProfessionalId, actId, first.Start, first.End)).Select(s => s.Id).ShouldNotContain(first.Id);

        var refused = await _payments.PayAsync(patient, appointmentId, scenario: 1);
        var failed = await _payments.WaitForPaymentAsync(patient, refused.GetProperty("id").GetGuid(), "failed");
        failed.GetProperty("payerPhoneMasked").GetString().ShouldNotBe(OnlinePaymentClient.PayerPhone(1));
        (await _payments.ReadAppointmentAsync(patient, appointmentId)).GetProperty("status").GetString().ShouldBe("pending_payment");

        var retried = await _payments.PayAsync(patient, appointmentId, scenario: 0, channel: "mtn");
        var paymentId = retried.GetProperty("id").GetGuid();
        await _payments.WaitForPaymentAsync(patient, paymentId, "succeeded");
        var confirmed = await SeedWait.UntilAsync(
            "the paid appointment is confirmed",
            () => _payments.ReadAppointmentAsync(patient, appointmentId),
            a => a.GetProperty("status").GetString() == "confirmed",
            a => a.GetProperty("status").GetString()!);
        var code = confirmed.GetProperty("code").GetString()!;
        // Aucun SMS avant la confirmation, un seul ensuite (CT-17-002).
        (await MailpitSms.WaitForAsync(phone, 1)).ShouldHaveSingleItem().ShouldContain(code);

        // Déplacement : aucun nouveau paiement (RG-037).
        var moved = await _publisher.SendAsync(patient, HttpMethod.Post, $"/api/v1/appointments/{appointmentId}/reschedule", new
        {
            newSlot = new
            {
                professionalId = practitioner.ProfessionalId,
                siteId = practitioner.SiteId,
                actId,
                start = second.Start.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
                slotId = second.Id
            }
        }, idempotent: true);
        moved.StatusCode.ShouldBe(HttpStatusCode.OK, await moved.Content.ReadAsStringAsync());
        (await _payments.MyPaymentsAsync(patient)).Count(p => p.GetProperty("appointmentId").GetGuid() == appointmentId).ShouldBe(2);

        await _payments.CancelAsync(patient, appointmentId);
        var refunded = await _payments.WaitForPaymentAsync(patient, paymentId, "refunded");
        var refund = refunded.GetProperty("refunds").EnumerateArray().ShouldHaveSingleItem();
        refund.GetProperty("cause").GetString().ShouldBe("cancellation");
        refund.TryGetProperty("reason", out var reason).ShouldBeFalse($"the refund reason is never returned to the patient, got {reason}");
        // Confirmation, déplacement, annulation et remboursement.
        var messages = await MailpitSms.WaitForAsync(phone, 4);
        messages.Count.ShouldBe(4);
        messages.ShouldContain(m => m.Contains("remboursement", StringComparison.Ordinal) && m.Contains(code, StringComparison.Ordinal));
    }

    private async Task<Guid> BookAsync(string token, ProfessionalPublisher.Practitioner practitioner, Guid actId, ProfessionalPublisher.SlotRow slot)
    {
        var appointment = await _payments.BookOnlineAsync(token, practitioner.ProfessionalId, practitioner.SiteId, actId, slot);
        appointment.GetProperty("status").GetString().ShouldBe("pending_payment");
        appointment.GetProperty("holdRemainingSeconds").GetInt32().ShouldBeInRange(1, MaxHoldSeconds, StackHint);
        return appointment.GetProperty("id").GetGuid();
    }

    private async Task BookOnSiteAsync(string token, ProfessionalPublisher.Practitioner practitioner, Guid actId, ProfessionalPublisher.SlotRow slot)
    {
        var booked = await ProfessionalPublisher.WhenEligibleAsync(() => _publisher.SendAsync(token, HttpMethod.Post, "/api/v1/appointments", new
        {
            professionalId = practitioner.ProfessionalId,
            siteId = practitioner.SiteId,
            actId,
            start = slot.Start.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            slotId = slot.Id,
            paymentMode = "on_site"
        }, idempotent: true));
        booked.StatusCode.ShouldBe(HttpStatusCode.Created, await booked.Content.ReadAsStringAsync());
    }

    private async Task WaitForExpiryAsync(string token, Guid appointmentId)
    {
        var appointment = await SeedWait.UntilAsync(
            $"the unpaid hold of appointment {appointmentId} expires",
            () => _payments.ReadAppointmentAsync(token, appointmentId),
            a => a.GetProperty("status").GetString() != "pending_payment",
            a => a.GetProperty("status").GetString()!,
            TimeSpan.FromSeconds(MaxHoldSeconds + 30));
        appointment.GetProperty("status").GetString().ShouldBe("expired", "the expiry must be observed before the late success");
    }
}
