using System.Net;
using System.Text.Json;
using Healthy.Mobile.Core.Appointments;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Adaptateur de la réservation et de la liste d'attente sur le client généré : chemins, corps, en-tête d'idempotence, erreurs, alternatives.</summary>
public class AppointmentApiTests
{
    private static readonly Guid Professional = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid Act = Guid.NewGuid();
    private static readonly Guid SlotId = Guid.NewGuid();
    private static readonly DateTimeOffset Start = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly SlotSelectionModel Slot = new(Professional, Site, Act, Start, SlotId);

    private static string AppointmentJson(Guid id, string status = "confirmed") =>
        $$"""
        {"id":"{{id}}","code":"RDV-1","establishmentId":"{{Guid.NewGuid()}}","professionalId":"{{Professional}}","siteId":"{{Site}}","actId":"{{Act}}","patientId":"{{Guid.NewGuid()}}",
         "start":"2026-12-30T09:00:00Z","end":"2026-12-30T09:30:00Z","status":"{{status}}","actLabel":"Consultation","professionalDisplayName":"Dr Aya","siteName":"Niangon",
         "cancellableFreeUntil":"2026-12-29T09:00:00Z","amountXof":15000}
        """;

    private static (AppointmentApi Api, RecordingHandler Http) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var http = new RecordingHandler(respond);
        return (new AppointmentApi(http.Client()), http);
    }

    [Fact]
    public async Task Given_Conditions_When_Read_Then_TheQueryCarriesTheCriteriaAndTheModesAreInterpreted()
    {
        var (api, http) = Create(_ => RecordingHandler.Json("""{"actLabel":"Consultation","durationMinutes":30,"feeXof":15000,"freeCancellationHours":24,"paymentModes":["on_site"]}"""));

        var result = await api.GetConditionsAsync(Professional, Site, Act);

        result.Value.ShouldBe(new BookingConditionsModel("Consultation", 30, 15000, 24, true));
        var uri = http.Requests.Single().RequestUri!;
        uri.AbsolutePath.ShouldBe("/api/v1/booking-conditions");
        uri.Query.ShouldContain($"actId={Act}");
        uri.Query.ShouldContain($"siteId={Site}");
        uri.Query.ShouldContain($"professionalId={Professional}");
    }

    [Fact]
    public async Task Given_EmptyConditions_When_Read_Then_DefaultsAndOnSiteNotAllowed()
    {
        var (api, _) = Create(_ => RecordingHandler.Json("{}"));

        (await api.GetConditionsAsync(Professional, Site, Act)).Value.ShouldBe(new BookingConditionsModel(string.Empty, 0, 0, 0, false));
    }

    [Fact]
    public async Task Given_ADraft_When_Booking_Then_TheBodyIsOnSiteAndTheIdempotencyKeyIsSent()
    {
        var id = Guid.NewGuid();
        var dependent = Guid.NewGuid();
        var offer = Guid.NewGuid();
        var key = Guid.NewGuid();
        var (api, http) = Create(_ => RecordingHandler.Json(AppointmentJson(id), HttpStatusCode.Created));

        var outcome = await api.BookAsync(new BookingDraft(Slot, dependent, offer), key);

        outcome.Result.Value!.Id.ShouldBe(id);
        outcome.Result.Value!.Status.ShouldBe(AppointmentStatuses.Confirmed);
        outcome.Result.Value!.ActLabel.ShouldBe("Consultation");
        outcome.Result.Value!.ProfessionalName.ShouldBe("Dr Aya");
        outcome.Result.Value!.AmountXof.ShouldBe(15000);
        outcome.Alternatives.ShouldBeEmpty();
        var request = http.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Post);
        request.RequestUri!.AbsolutePath.ShouldBe("/api/v1/appointments");
        request.Headers.GetValues("Idempotency-Key").ShouldHaveSingleItem().ShouldBe(key.ToString());
        using var body = JsonDocument.Parse(http.Bodies.Single());
        body.RootElement.GetProperty("paymentMode").GetString().ShouldBe("on_site");
        body.RootElement.GetProperty("patientId").GetGuid().ShouldBe(dependent);
        body.RootElement.GetProperty("waitlistOfferId").GetGuid().ShouldBe(offer);
        body.RootElement.GetProperty("slotId").GetGuid().ShouldBe(SlotId);
    }

    [Fact]
    public async Task Given_ASlotTaken_When_Booking_Then_TheAlternativesAreReturned()
    {
        var alternative = Guid.NewGuid();
        var extra = $$""","alternatives":[{"id":"{{alternative}}","actId":"{{Act}}","siteId":"{{Site}}","start":"2026-12-30T10:00:00Z","end":"2026-12-30T10:30:00Z"},{"actId":"{{Act}}"}]""";
        var (api, _) = Create(_ => RecordingHandler.Problem(HttpStatusCode.Conflict, "appointment.slot_unavailable", extra));

        var outcome = await api.BookAsync(new BookingDraft(Slot, null, null), Guid.NewGuid());

        outcome.Result.Problem!.Code.ShouldBe("appointment.slot_unavailable");
        outcome.Alternatives.ShouldHaveSingleItem().Id.ShouldBe(alternative);
    }

    [Fact]
    public async Task Given_ANetworkFailure_When_Booking_Then_AConnectivityProblem()
    {
        var (api, _) = Create(_ => throw new HttpRequestException("down"));

        var outcome = await api.BookAsync(new BookingDraft(Slot, null, null), Guid.NewGuid());

        outcome.Result.Problem!.Status.ShouldBe(502);
    }

    [Fact]
    public async Task Given_ACancelledAppointment_When_Read_Then_ItsReasonIsMapped()
    {
        var id = Guid.NewGuid();
        var json = AppointmentJson(id, "cancelled").Replace("\"code\"", "\"cancellationReason\":\"Voyage\",\"code\"", StringComparison.Ordinal);
        var (api, _) = Create(_ => RecordingHandler.Json(json));

        (await api.GetAsync(id)).Value!.CancellationReason.ShouldBe("Voyage");
    }

    [Fact]
    public async Task Given_AnUnreadableError_When_Reading_Then_TheGenericCodeOfTheStatus()
    {
        var (api, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        (await api.GetAsync(Guid.NewGuid())).Problem!.Code.ShouldBe("common.internal");
    }

    [Theory]
    [InlineData(true, "scope=upcoming")]
    [InlineData(false, "scope=past")]
    public async Task Given_AScope_When_Listing_Then_ThePageIsRequestedAndRead(bool upcoming, string expected)
    {
        var id = Guid.NewGuid();
        var (api, http) = Create(_ => RecordingHandler.Json($$"""{"items":[{{AppointmentJson(id, "no_show")}}],"page":1,"pageSize":100,"totalCount":7}"""));

        var result = await api.ListMineAsync(upcoming);

        result.Value!.TotalCount.ShouldBe(7);
        result.Value.Items.ShouldHaveSingleItem().Status.ShouldBe("no_show");
        http.Requests.Single().RequestUri!.Query.ShouldContain(expected);
        http.Requests.Single().RequestUri!.Query.ShouldContain("pageSize=100");
    }

    [Theory]
    [InlineData("  Empêchement  ", "Empêchement")]
    [InlineData("   ", null)]
    public async Task Given_AReason_When_Cancelling_Then_ItIsTrimmedOrOmitted(string reason, string? sent)
    {
        var id = Guid.NewGuid();
        var (api, http) = Create(_ => RecordingHandler.Json(AppointmentJson(id, "cancelled")));

        var result = await api.CancelAsync(id, reason);

        result.Value!.Status.ShouldBe(AppointmentStatuses.Cancelled);
        http.Requests.Single().RequestUri!.AbsolutePath.ShouldBe($"/api/v1/appointments/{id}/cancel");
        using var body = JsonDocument.Parse(http.Bodies.Single());
        (body.RootElement.TryGetProperty("reason", out var value) ? value.GetString() : null).ShouldBe(sent);
    }

    [Fact]
    public async Task Given_ANewSlot_When_Rescheduling_Then_TheBodyCarriesItWithTheKey()
    {
        var id = Guid.NewGuid();
        var key = Guid.NewGuid();
        var (api, http) = Create(_ => RecordingHandler.Json(AppointmentJson(id)));

        var outcome = await api.RescheduleAsync(id, Slot, key);

        outcome.Result.IsSuccess.ShouldBeTrue();
        http.Requests.Single().RequestUri!.AbsolutePath.ShouldBe($"/api/v1/appointments/{id}/reschedule");
        http.Requests.Single().Headers.GetValues("Idempotency-Key").ShouldHaveSingleItem().ShouldBe(key.ToString());
        using var body = JsonDocument.Parse(http.Bodies.Single());
        body.RootElement.GetProperty("newSlot").GetProperty("slotId").GetGuid().ShouldBe(SlotId);
    }

    [Fact]
    public async Task Given_TheWaitlist_When_JoiningListingAndLeaving_Then_TheRoutesAndValuesMatch()
    {
        var entry = Guid.NewGuid();
        var patient = Guid.NewGuid();
        var json = $$"""{"id":"{{entry}}","professionalId":"{{Professional}}","patientId":"{{patient}}","professionalDisplayName":"Dr Aya","wantedTo":"2027-01-31T23:59:00Z"}""";
        var (api, http) = Create(request => request.Method == HttpMethod.Get
            ? RecordingHandler.Json($"[{json}]")
            : request.Method == HttpMethod.Delete ? new HttpResponseMessage(HttpStatusCode.NoContent) : RecordingHandler.Json(json, HttpStatusCode.Created));

        var joined = await api.JoinWaitlistAsync(Professional, patient, Start, Guid.NewGuid());
        var listed = await api.ListWaitlistAsync();
        var left = await api.LeaveWaitlistAsync(entry);

        joined.Value!.ProfessionalName.ShouldBe("Dr Aya");
        listed.Value!.ShouldHaveSingleItem().Id.ShouldBe(entry);
        left.IsSuccess.ShouldBeTrue();
        http.Requests[0].Headers.Contains("Idempotency-Key").ShouldBeTrue();
        http.Requests[1].RequestUri!.AbsolutePath.ShouldBe("/api/v1/waitlist/mine");
        http.Requests[2].RequestUri!.AbsolutePath.ShouldBe($"/api/v1/waitlist/{entry}");
    }

    [Fact]
    public async Task Given_AnUnknownEntry_When_Leaving_Then_TheProblemIsReturned()
    {
        var (api, _) = Create(_ => RecordingHandler.Problem(HttpStatusCode.NotFound, "appointment.waitlist_entry_not_found"));

        (await api.LeaveWaitlistAsync(Guid.NewGuid())).Problem!.Code.ShouldBe("appointment.waitlist_entry_not_found");
    }

    [Fact]
    public async Task Given_AnOffer_When_Opened_Then_TheSlotAndDeadlineAreRead()
    {
        var offer = Guid.NewGuid();
        var (api, http) = Create(_ => RecordingHandler.Json($$"""
            {"id":"{{offer}}","slot":{"professionalId":"{{Professional}}","siteId":"{{Site}}","actId":"{{Act}}","start":"2026-12-30T09:00:00Z","slotId":"{{SlotId}}"},
             "end":"2026-12-30T09:30:00Z","expiresAt":"2026-12-24T12:30:00Z","professionalDisplayName":"Dr Aya","siteName":"Niangon","actLabel":"Consultation"}
            """));

        var result = await api.GetOfferAsync(offer);

        result.Value!.Slot.ShouldBe(Slot);
        result.Value.ExpiresAt.ShouldBe(new DateTimeOffset(2026, 12, 24, 12, 30, 0, TimeSpan.Zero));
        http.Requests.Single().RequestUri!.AbsolutePath.ShouldBe($"/api/v1/waitlist/offers/{offer}");
    }

    [Fact]
    public async Task Given_EmptyPayloads_When_Read_Then_NoCrash()
    {
        var (api, _) = Create(_ => RecordingHandler.Json("{}"));

        (await api.GetAsync(Guid.NewGuid())).Value!.Status.ShouldBeEmpty();
        (await api.GetOfferAsync(Guid.NewGuid())).Value!.Slot.SlotId.ShouldBe(Guid.Empty);
        (await api.ListMineAsync(true)).Value!.Items.ShouldBeEmpty();
    }
}
