using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Healthy.E2E.Tests.Seed;
using Shouldly;

namespace Healthy.E2E.Tests;

/// <summary>
/// Gestes du paiement en ligne par la Gateway, communs au parcours de bout en bout et au jeu de recette : réservation en ligne, paiement (simulateur) et lectures.
/// Le résultat du simulateur dépend des deux derniers chiffres du numéro payeur (voir <see cref="PayerPhone"/>).
/// </summary>
public sealed class OnlinePaymentClient(GatewayE2EFixture fixture, ProfessionalPublisher publisher)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>Numéro payeur fictif dont les deux derniers chiffres choisissent le scénario du simulateur : 0 succès, 1 refus, 2 sans réponse, 3 succès tardif, 4 remboursement refusé, 5 notification perdue.</summary>
    public static string PayerPhone(int scenario) => $"+22507000010{scenario:00}";

    /// <summary>Réserve un créneau avec paiement en ligne ; les projections du consentement et du profil sont attendues.</summary>
    public async Task<JsonElement> BookOnlineAsync(string token, Guid professionalId, Guid siteId, Guid actId, ProfessionalPublisher.SlotRow slot, Guid? patientId = null)
    {
        var booked = await ProfessionalPublisher.WhenEligibleAsync(() => PostAsync(token, "/api/v1/appointments", new
        {
            professionalId,
            siteId,
            actId,
            start = slot.Start.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            slotId = slot.Id,
            patientId,
            paymentMode = "online"
        }));
        booked.StatusCode.ShouldBe(HttpStatusCode.Created, await booked.Content.ReadAsStringAsync());
        return await ProfessionalPublisher.ReadAsync(booked);
    }

    /// <summary>
    /// Demande le paiement et renvoie la transaction. Tant que Payment n'a pas reçu la demande du rendez-vous (<c>payment.appointment_not_ready</c>), la demande est
    /// reprise avec une <b>nouvelle</b> <c>Idempotency-Key</c> : le refus est mémorisé sous la précédente.
    /// </summary>
    public async Task<JsonElement> PayAsync(string token, Guid appointmentId, int scenario, string channel = "orange")
    {
        var response = await SeedWait.UntilAsync(
            "Payment knows the appointment to be paid",
            () => PostAsync(token, "/api/v1/payments", new { appointmentId, channel, payerPhone = PayerPhone(scenario) }),
            r => r.StatusCode != HttpStatusCode.Conflict || !r.Content.ReadAsStringAsync().GetAwaiter().GetResult().Contains("payment.appointment_not_ready", StringComparison.Ordinal),
            r => $"{(int)r.StatusCode}");
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ProfessionalPublisher.ReadAsync(response);
    }

    public Task<JsonElement> ReadPaymentAsync(string token, Guid paymentId) => ReadOkAsync(token, $"/api/v1/payments/{paymentId}");

    public Task<JsonElement> ReadAppointmentAsync(string token, Guid appointmentId) => ReadOkAsync(token, $"/api/v1/appointments/{appointmentId}");

    public async Task<List<JsonElement>> MyPaymentsAsync(string token) =>
        (await ReadOkAsync(token, "/api/v1/payments/mine?pageSize=100")).GetProperty("items").EnumerateArray().ToList();

    /// <summary>Attend, par sondage borné, que la transaction prenne le statut attendu.</summary>
    public Task<JsonElement> WaitForPaymentAsync(string token, Guid paymentId, string status, TimeSpan? timeout = null) =>
        SeedWait.UntilAsync(
            $"payment {paymentId} is '{status}'",
            () => ReadPaymentAsync(token, paymentId),
            p => p.GetProperty("status").GetString() == status,
            p => p.GetProperty("status").GetString()!,
            timeout);

    /// <summary>Annule un rendez-vous (motif fictif).</summary>
    public async Task CancelAsync(string token, Guid appointmentId)
    {
        var cancelled = await publisher.SendAsync(token, HttpMethod.Post, $"/api/v1/appointments/{appointmentId}/cancel", new { reason = "motif fictif" });
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK, await cancelled.Content.ReadAsStringAsync());
    }

    private async Task<JsonElement> ReadOkAsync(string token, string path)
    {
        var response = await publisher.SendAsync(token, HttpMethod.Get, path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ProfessionalPublisher.ReadAsync(response);
    }

    private async Task<HttpResponseMessage> PostAsync(string token, string path, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, body.GetType(), JsonOptions), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", await fixture.Tokens.CurrentAsync(token));
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return await fixture.HttpClient.SendAsync(request);
    }
}
