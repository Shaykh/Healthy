using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Shouldly;

namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Volet « paiement » du jeu de recette (itération 17, D19), <b>par l'API</b> de la Gateway et idempotent : établissement à pourcentage d'acompte, acte avec acompte,
/// compte de facturation, un paiement réussi (personne à charge), un remboursé et un en attente. Aucune écriture en base : le paiement en attente devient « ancien »
/// (signalé en supervision) 30 minutes après son premier chargement. S'exécute après <see cref="RunBookingAsync"/> et demande le paiement en ligne activé.
/// </summary>
public sealed partial class RecetteSeeder
{
    /// <summary>Résultat du volet paiement, pour les contrôles.</summary>
    public sealed record PaymentSeed(Guid PaidPaymentId, Guid RefundedPaymentId, Guid PendingPaymentId);

    /// <summary>Exécute le volet paiement.</summary>
    public async Task<PaymentSeed> RunPaymentAsync(BookingSeed booking)
    {
        var publisher = new ProfessionalPublisher(_fixture);
        var payments = new OnlinePaymentClient(_fixture, publisher);
        await UpdateSettingsAsync(PaymentDataSet.Percentage.EstablishmentIndex, settings => settings["depositPercent"] = PaymentDataSet.DepositPercent);
        var depositActId = await EnsureDepositActAsync();
        await EnsureStaffAccountAsync(PaymentDataSet.Billing);

        var mine = await payments.MyPaymentsAsync(booking.PatientToken);

        var paidTarget = PaymentDataSet.Paid;
        var paid = await EnsurePaymentAsync(payments, publisher, booking.PatientToken, mine,
            p => p.GetProperty("patientId").GetGuid() == booking.DependentId && p.GetProperty("status").GetString() == "succeeded" && p.GetProperty("refundedAmountXof").GetInt32() == 0,
            paidTarget.ProfessionalIndex, paidTarget.EstablishmentIndex, _actIds[(paidTarget.ProfessionalIndex, paidTarget.EstablishmentIndex, paidTarget.ActLabel)],
            booking.DependentId, PaymentDataSet.Success, "succeeded");

        var deposit = PaymentDataSet.DepositAct;
        var refunded = await EnsurePaymentAsync(payments, publisher, booking.PatientToken, mine,
            p => p.GetProperty("status").GetString() == "refunded" && p.GetProperty("amountXof").GetInt32() == deposit.DepositXof,
            deposit.ProfessionalIndex, deposit.EstablishmentIndex, depositActId, patientId: null, PaymentDataSet.Success, "succeeded",
            // Annulation à plus de 24 heures : l'acompte est remboursé.
            async payment =>
            {
                await payments.CancelAsync(booking.PatientToken, payment.GetProperty("appointmentId").GetGuid());
                await payments.WaitForPaymentAsync(booking.PatientToken, payment.GetProperty("id").GetGuid(), "refunded");
            });

        var onlineOnly = PaymentDataSet.OnlineOnly;
        var onlineOnlyActId = _actIds[(onlineOnly.ProfessionalIndex, onlineOnly.EstablishmentIndex, onlineOnly.ActLabel)];
        var pending = await EnsurePaymentAsync(payments, publisher, booking.PatientToken, mine,
            p => p.GetProperty("status").GetString() is "initiated" or "pending",
            onlineOnly.ProfessionalIndex, onlineOnly.EstablishmentIndex, onlineOnlyActId, patientId: null, PaymentDataSet.NoResponse, "pending");

        return new PaymentSeed(paid, refunded, pending);
    }

    /// <summary>
    /// Renvoie le paiement du jeu qui correspond à <paramref name="matches"/>, ou le crée : réservation en ligne du premier créneau acceptable à partir de trois jours,
    /// paiement, attente du statut, puis <paramref name="then"/>.
    /// </summary>
    private async Task<Guid> EnsurePaymentAsync(
        OnlinePaymentClient payments, ProfessionalPublisher publisher, string token, IReadOnlyList<JsonElement> mine, Func<JsonElement, bool> matches,
        int professionalIndex, int establishmentIndex, Guid actId, Guid? patientId, int scenario, string status, Func<JsonElement, Task>? then = null)
    {
        var existing = mine.FirstOrDefault(matches);
        if (existing.ValueKind == JsonValueKind.Object)
            return existing.GetProperty("id").GetGuid();

        var professionalId = _professionalIds[professionalIndex];
        var siteId = _siteIds[establishmentIndex];
        var now = DateTimeOffset.UtcNow;
        var slots = await publisher.SlotsAsync(professionalId, actId, now.AddDays(3), now.AddDays(31), untilNotEmpty: true);
        // Un essai par jour : un créneau peut chevaucher un autre rendez-vous du patient.
        foreach (var slot in slots.GroupBy(s => s.Start.UtcDateTime.Date).OrderBy(g => g.Key).Select(g => g.Last()))
        {
            JsonElement appointment;
            try
            {
                appointment = await payments.BookOnlineAsync(token, professionalId, siteId, actId, slot, patientId);
            }
            catch (ShouldAssertException ex) when (ex.Message.Contains("appointment.overlap", StringComparison.Ordinal) || ex.Message.Contains("appointment.slot_unavailable", StringComparison.Ordinal))
            {
                continue;
            }

            var payment = await payments.PayAsync(token, appointment.GetProperty("id").GetGuid(), scenario);
            var id = payment.GetProperty("id").GetGuid();
            var current = await payments.WaitForPaymentAsync(token, id, status);
            if (then is not null)
                await then(current);
            return id;
        }

        throw new InvalidOperationException("No bookable slot for the payment dataset in the next 31 days.");
    }

    private async Task<Guid> EnsureDepositActAsync()
    {
        var deposit = PaymentDataSet.DepositAct;
        var establishmentId = _establishmentIds[deposit.EstablishmentIndex];
        var professionalId = _professionalIds[deposit.ProfessionalIndex];
        var admin = await AdminTokenAsync(deposit.EstablishmentIndex);

        var existing = (await ListActsAsync(admin, establishmentId))
            .FirstOrDefault(a => a.GetProperty("professionalId").GetGuid() == professionalId && a.GetProperty("label").GetString() == deposit.Label);
        Guid actId;
        if (existing.ValueKind == JsonValueKind.Object)
        {
            actId = existing.GetProperty("id").GetGuid();
        }
        else
        {
            var created = await SendAsync(admin, HttpMethod.Post, "/api/v1/acts",
                new { professionalId, label = deposit.Label, durationMinutes = 30, feeXof = deposit.FeeXof, depositXof = deposit.DepositXof, cmuCovered = false, onlineBooking = true },
                idempotent: true, establishment: establishmentId);
            created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
            actId = (await ReadAsync(created)).GetProperty("id").GetGuid();
        }

        var siteId = _siteIds[deposit.EstablishmentIndex];
        for (var weekday = 1; weekday <= 7; weekday++)
            await EnsureRuleForAsync(admin, establishmentId, professionalId, siteId, actId, weekday, "08:00", "18:00");
        return actId;
    }
}
