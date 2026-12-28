using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Healthy.E2E.Tests.Seed;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// CT-16-027 : réservation de bout en bout sur la pile complète, par la Gateway seule : recherche, fiche, conditions, réservation avec
/// <c>Idempotency-Key</c>, SMS et notification, Mes rendez-vous, agenda du professionnel, déplacement, annulation, offre à l'inscrit de la liste d'attente
/// puis réservation de l'offre. Praticien et patients neufs (aucune dépendance du jeu <c>Seed</c>). Exige le mode Keycloak.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed partial class BookingJourneyE2ETests
{
    private const string CancellationReason = "motif fictif a ne pas diffuser";

    private readonly GatewayE2EFixture _fixture;
    private readonly ProfessionalPublisher _publisher;

    public BookingJourneyE2ETests(GatewayE2EFixture fixture)
    {
        _fixture = fixture;
        _publisher = new ProfessionalPublisher(fixture);
    }

    [GeneratedRegex("/rendez-vous/offre/([0-9a-fA-F-]{36})")]
    private static partial Regex OfferLink();

    [Fact]
    public async Task Given_APublishedPractitioner_When_APatientBooksMovesAndCancels_Then_TheWaitlistedPatientIsOfferedTheFreedSlot()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The booking journey requires E2E:AuthMode=Keycloak.");

        // Recherche puis fiche.
        var practitioner = await _publisher.PublishPractitionerAsync();
        await SeedWait.UntilAsync(
            "the search finds the practitioner by name",
            async () =>
            {
                var response = await _publisher.GetAnonymousAsync($"/api/v1/directory/search?q={practitioner.LastName}");
                response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
                return (await ProfessionalPublisher.ReadAsync(response)).GetProperty("items").EnumerateArray()
                    .Any(i => i.GetProperty("id").GetGuid() == practitioner.ProfessionalId);
            },
            found => found,
            _ => "not found");
        var actId = await _publisher.WaitForPublishedActAsync(practitioner);
        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var rule = await _publisher.CreateRuleAsync(practitioner, actId, tomorrow);
        rule.StatusCode.ShouldBe(HttpStatusCode.Created, await rule.Content.ReadAsStringAsync());
        var from = new DateTimeOffset(tomorrow, TimeSpan.Zero);
        var slots = await _publisher.SlotsAsync(practitioner.ProfessionalId, actId, from, from.AddDays(1), untilNotEmpty: true);
        var (first, second) = (slots[0], slots[1]);
        var conditions = await ReadOkAsync(await _publisher.GetAnonymousAsync(
            $"/api/v1/booking-conditions?professionalId={practitioner.ProfessionalId}&siteId={practitioner.SiteId}&actId={actId}"));
        conditions.GetProperty("paymentModes").EnumerateArray().Select(m => m.GetString()).ShouldBe(["online", "on_site"]);

        // Réservation : la même clé rend le même rendez-vous (US-031 c4).
        var phone = PatientOtpLogin.NewPhoneNumber();
        var (_, patient) = await _publisher.RegisterPatientAsync(phone);
        var key = Guid.Empty;
        var booking = Booking(practitioner, actId, first);
        var booked = await ProfessionalPublisher.WhenEligibleAsync(() =>
        {
            // Clé neuve à chaque essai ; la dernière (celle du 201) sert au rejeu.
            key = Guid.NewGuid();
            return PostAsync(patient, "/api/v1/appointments", booking, key);
        });
        booked.StatusCode.ShouldBe(HttpStatusCode.Created, await booked.Content.ReadAsStringAsync());
        var appointment = await ProfessionalPublisher.ReadAsync(booked);
        var appointmentId = appointment.GetProperty("id").GetGuid();
        var code = appointment.GetProperty("code").GetString()!;
        var replayed = await PostAsync(patient, "/api/v1/appointments", booking, key);
        replayed.StatusCode.ShouldBe(HttpStatusCode.Created, await replayed.Content.ReadAsStringAsync());
        (await ProfessionalPublisher.ReadAsync(replayed)).GetProperty("id").GetGuid().ShouldBe(appointmentId);

        (await MailpitSms.WaitForAsync(phone, 1))[0].ShouldContain(code);
        await WaitForNotificationAsync(patient, "appointment_confirmed", appointmentId);
        (await MineAsync(patient, "upcoming")).Select(a => a.GetProperty("id").GetGuid()).ShouldBe([appointmentId]);

        // Agenda du professionnel : le code, jamais le nom du patient (D9).
        var agenda = await _publisher.SendAsync(practitioner.Token, HttpMethod.Get,
            $"/api/v1/agenda?from={Instant(from)}&to={Instant(from.AddDays(1))}&professionalIds={practitioner.ProfessionalId}", establishment: practitioner.EstablishmentId);
        var agendaBody = await agenda.Content.ReadAsStringAsync();
        agenda.StatusCode.ShouldBe(HttpStatusCode.OK, agendaBody);
        JsonSerializer.Deserialize<JsonElement>(agendaBody).GetProperty("appointments").EnumerateArray()
            .ShouldContain(a => a.GetProperty("id").GetGuid() == appointmentId && a.GetProperty("code").GetString() == code);
        agendaBody.ShouldNotContain("Aminata");
        agendaBody.ShouldNotContain("Traore");

        // Déplacement : même rendez-vous et même code, nouvelle heure.
        var moved = await PostAsync(patient, $"/api/v1/appointments/{appointmentId}/reschedule",
            new { newSlot = Slot(practitioner, actId, second) }, Guid.NewGuid());
        moved.StatusCode.ShouldBe(HttpStatusCode.OK, await moved.Content.ReadAsStringAsync());
        var movedAppointment = await ProfessionalPublisher.ReadAsync(moved);
        movedAppointment.GetProperty("code").GetString().ShouldBe(code);
        movedAppointment.GetProperty("start").GetDateTimeOffset().ShouldBe(second.Start);
        await WaitForNotificationAsync(patient, "appointment_rescheduled", appointmentId);

        // Un autre patient s'inscrit, puis l'annulation libère le créneau : il reçoit l'offre (US-037).
        var waitingPhone = PatientOtpLogin.NewPhoneNumber();
        var (_, waiting) = await _publisher.RegisterPatientAsync(waitingPhone);
        var joined = await ProfessionalPublisher.WhenEligibleAsync(() => PostAsync(waiting, "/api/v1/waitlist", new { professionalId = practitioner.ProfessionalId }, Guid.NewGuid()));
        joined.StatusCode.ShouldBe(HttpStatusCode.Created, await joined.Content.ReadAsStringAsync());
        var cancelled = await _publisher.SendAsync(patient, HttpMethod.Post, $"/api/v1/appointments/{appointmentId}/cancel", new { reason = CancellationReason });
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK, await cancelled.Content.ReadAsStringAsync());
        await WaitForNotificationAsync(patient, "appointment_cancelled", appointmentId);
        (await MineAsync(patient, "upcoming")).ShouldBeEmpty();
        (await MineAsync(patient, "past")).Single().GetProperty("status").GetString().ShouldBe("cancelled");

        var offerSms = (await MailpitSms.WaitForAsync(waitingPhone, 1))[0];
        var link = OfferLink().Match(offerSms);
        link.Success.ShouldBeTrue("the offer SMS carries the link to the offer");
        var offerId = Guid.Parse(link.Groups[1].Value);
        var offer = await ReadOkAsync(await _publisher.SendAsync(waiting, HttpMethod.Get, $"/api/v1/waitlist/offers/{offerId}"));
        offer.GetProperty("slot").GetProperty("start").GetDateTimeOffset().ShouldBe(second.Start);
        // L'offre n'est pas lisible par un autre patient.
        (await _publisher.SendAsync(patient, HttpMethod.Get, $"/api/v1/waitlist/offers/{offerId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var taken = await PostAsync(waiting, "/api/v1/appointments", Booking(practitioner, actId, second, offerId), Guid.NewGuid());
        taken.StatusCode.ShouldBe(HttpStatusCode.Created, await taken.Content.ReadAsStringAsync());

        // Les SMS de la patiente : confirmation, déplacement, annulation, sans acte, spécialité ni motif (RG-039).
        var messages = await MailpitSms.WaitForAsync(phone, 3);
        messages.Count.ShouldBe(3);
        foreach (var sms in messages.Append(offerSms))
        {
            sms.Length.ShouldBeLessThanOrEqualTo(160);
            sms.ShouldNotContain("Consultation", Case.Insensitive);
            sms.ShouldNotContain("medecine", Case.Insensitive);
            sms.ShouldNotContain(CancellationReason, Case.Insensitive);
        }
    }

    /// <summary>Itération 16 (US-005 c1) : consentement au traitement des données retiré, la réservation est refusée ; rétabli, elle est acceptée.</summary>
    [Fact]
    public async Task Given_APatientWhoRevokesDataProcessingConsent_When_Booking_Then_RefusedUntilItIsGrantedAgain()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The booking journey requires E2E:AuthMode=Keycloak.");

        var practitioner = await _publisher.PublishPractitionerAsync();
        var actId = await _publisher.WaitForPublishedActAsync(practitioner);
        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var rule = await _publisher.CreateRuleAsync(practitioner, actId, tomorrow);
        rule.StatusCode.ShouldBe(HttpStatusCode.Created, await rule.Content.ReadAsStringAsync());
        var from = new DateTimeOffset(tomorrow, TimeSpan.Zero);
        var slots = await _publisher.SlotsAsync(practitioner.ProfessionalId, actId, from, from.AddDays(1), untilNotEmpty: true);
        var (_, patient) = await _publisher.RegisterPatientAsync();

        // Une première réservation acceptée prouve que la projection connaît le patient.
        var first = await ProfessionalPublisher.WhenEligibleAsync(() => PostAsync(patient, "/api/v1/appointments", Booking(practitioner, actId, slots[0]), Guid.NewGuid()));
        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());

        var mine = await ReadOkAsync(await _publisher.SendAsync(patient, HttpMethod.Get, "/api/v1/consents/me"));
        var consentId = mine.GetProperty("items").EnumerateArray()
            .Single(c => c.GetProperty("kind").GetString() == "data_processing").GetProperty("id").GetGuid();
        var revoked = await _publisher.SendAsync(patient, HttpMethod.Post, $"/api/v1/consents/{consentId}/revoke");
        revoked.StatusCode.ShouldBe(HttpStatusCode.OK, await revoked.Content.ReadAsStringAsync());

        // Le retrait est attendu par la liste d'attente, qui ne prend aucun créneau ; une inscription acceptée avant la projection est aussitôt retirée.
        await SeedWait.UntilAsync(
            "Appointment refuses writes after the consent is revoked",
            async () =>
            {
                var joined = await PostAsync(patient, "/api/v1/waitlist", new { professionalId = practitioner.ProfessionalId }, Guid.NewGuid());
                if (joined.StatusCode != HttpStatusCode.Created)
                    return await joined.Content.ReadAsStringAsync();
                var entryId = (await ProfessionalPublisher.ReadAsync(joined)).GetProperty("id").GetGuid();
                (await _publisher.SendAsync(patient, HttpMethod.Delete, $"/api/v1/waitlist/{entryId}")).IsSuccessStatusCode.ShouldBeTrue();
                return "joined";
            },
            body => body.Contains("appointment.consent_required", StringComparison.Ordinal),
            body => body);
        var refused = await PostAsync(patient, "/api/v1/appointments", Booking(practitioner, actId, slots[1]), Guid.NewGuid());
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await refused.Content.ReadAsStringAsync()).ShouldContain("appointment.consent_required");

        await _publisher.GrantConsentAsync(patient, "data_processing");
        var accepted = await ProfessionalPublisher.WhenEligibleAsync(() => PostAsync(patient, "/api/v1/appointments", Booking(practitioner, actId, slots[1]), Guid.NewGuid()));
        accepted.StatusCode.ShouldBe(HttpStatusCode.Created, await accepted.Content.ReadAsStringAsync());
    }

    private static object Slot(ProfessionalPublisher.Practitioner practitioner, Guid actId, ProfessionalPublisher.SlotRow slot) => new
    {
        professionalId = practitioner.ProfessionalId,
        siteId = practitioner.SiteId,
        actId,
        start = slot.Start.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        slotId = slot.Id
    };

    private static object Booking(ProfessionalPublisher.Practitioner practitioner, Guid actId, ProfessionalPublisher.SlotRow slot, Guid? waitlistOfferId = null) => new
    {
        professionalId = practitioner.ProfessionalId,
        siteId = practitioner.SiteId,
        actId,
        start = slot.Start.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        slotId = slot.Id,
        paymentMode = "on_site",
        waitlistOfferId
    };

    private static string Instant(DateTimeOffset value) => Uri.EscapeDataString(value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));

    private async Task<HttpResponseMessage> PostAsync(string token, string path, object body, Guid idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = System.Net.Http.Json.JsonContent.Create(body, body.GetType(), options: new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.ToString());
        return await _fixture.HttpClient.SendAsync(request);
    }

    private async Task<List<JsonElement>> MineAsync(string token, string scope) =>
        (await ReadOkAsync(await _publisher.SendAsync(token, HttpMethod.Get, $"/api/v1/appointments/mine?scope={scope}"))).GetProperty("items").EnumerateArray().ToList();

    private Task WaitForNotificationAsync(string token, string kind, Guid appointmentId) =>
        SeedWait.UntilAsync(
            $"application notification '{kind}'",
            async () => (await ReadOkAsync(await _publisher.SendAsync(token, HttpMethod.Get, "/api/v1/notifications"))).GetProperty("items").EnumerateArray()
                .Count(n => n.GetProperty("kind").GetString() == kind && n.TryGetProperty("appointmentId", out var id) && id.ValueKind == JsonValueKind.String && id.GetGuid() == appointmentId),
            count => count == 1,
            count => $"{count} notification(s)");

    private static async Task<JsonElement> ReadOkAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ProfessionalPublisher.ReadAsync(response);
    }
}
