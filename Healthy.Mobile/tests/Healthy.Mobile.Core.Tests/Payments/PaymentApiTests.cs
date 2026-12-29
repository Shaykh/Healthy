using System.Net;
using System.Text.Json;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Payments;
using Healthy.Mobile.Core.Tests.Appointments;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Payments;

/// <summary>Adaptateur du paiement sur le client généré : corps, clé d'idempotence, lecture des champs.</summary>
public class PaymentApiTests
{
    private static readonly Guid Appointment = Guid.NewGuid();

    private static string Json(string channel = "orange", string status = "pending") =>
        $$"""
        {"id":"{{Guid.NewGuid()}}","appointmentId":"{{Appointment}}","appointmentCode":"RDV-1","amountXof":5000,"channel":"{{channel}}","status":"{{status}}",
         "payerPhoneMasked":"+225******0000","createdAt":"2026-12-24T10:00:00Z","refundedAmountXof":0}
        """;

    [Theory]
    [InlineData("orange")]
    [InlineData("mtn")]
    [InlineData("moov")]
    [InlineData("wave")]
    [InlineData("card")]
    public async Task Given_AChannel_When_Initiating_Then_TheBodyAndTheKeyAreSent(string channel)
    {
        var key = Guid.NewGuid();
        var http = new RecordingHandler(_ => RecordingHandler.Json(Json(channel), HttpStatusCode.Created));

        var result = await new PaymentApi(http.Client()).InitiateAsync(Appointment, channel, "+2250700000000", key);

        result.Value!.Channel.ShouldBe(channel);
        result.Value.IsOpen.ShouldBeTrue();
        result.Value.AmountXof.ShouldBe(5000);
        var request = http.Requests.Single();
        request.RequestUri!.AbsolutePath.ShouldBe("/api/v1/payments");
        request.Headers.GetValues("Idempotency-Key").ShouldHaveSingleItem().ShouldBe(key.ToString());
        using var body = JsonDocument.Parse(http.Bodies.Single());
        body.RootElement.GetProperty("channel").GetString().ShouldBe(channel);
        body.RootElement.GetProperty("appointmentId").GetGuid().ShouldBe(Appointment);
    }

    [Fact]
    public async Task Given_AnAppointment_When_Listing_Then_ItIsFilteredAndTheFieldsAreRead()
    {
        var http = new RecordingHandler(_ => RecordingHandler.Json($$"""{"items":[{{Json(status: "failed")}}],"totalCount":1}"""));

        var result = await new PaymentApi(http.Client()).ListMineAsync(Appointment);

        var payment = result.Value!.Items.ShouldHaveSingleItem();
        payment.Status.ShouldBe(PaymentStatuses.Failed);
        payment.IsOpen.ShouldBeFalse();
        payment.PayerPhoneMasked.ShouldBe("+225******0000");
        http.Requests.Single().RequestUri!.AbsolutePath.ShouldBe("/api/v1/payments/mine");
        http.Requests.Single().RequestUri!.Query.ShouldContain($"appointmentId={Appointment}");
    }

    [Fact]
    public async Task Given_Refunds_When_Listing_Then_TheFailedOnesAreNotReserved()
    {
        var refunds = """[{"amountXof":1000,"status":"succeeded"},{"amountXof":500,"status":"pending"},{"amountXof":200,"status":"requested"},{"amountXof":3000,"status":"failed"}]""";
        var json = Json(status: "succeeded").TrimEnd('}') + $",\"refunds\":{refunds}}}";
        var http = new RecordingHandler(_ => RecordingHandler.Json($$"""{"items":[{{json}}],"totalCount":1}"""));

        var result = await new PaymentApi(http.Client()).ListMineAsync(Appointment);

        result.Value!.Items.ShouldHaveSingleItem().ReservedRefundXof.ShouldBe(1700);
    }

    [Fact]
    public async Task Given_ARefusal_When_Initiating_Then_TheStableCodeIsKept()
    {
        var http = new RecordingHandler(_ => RecordingHandler.Problem(HttpStatusCode.Conflict, "payment.already_paid"));

        var result = await new PaymentApi(http.Client()).InitiateAsync(Appointment, "wave", "+2250700000000", Guid.NewGuid());

        result.Problem!.Code.ShouldBe("payment.already_paid");
    }

    [Fact]
    public async Task Given_AnUnknownChannel_When_Initiating_Then_NothingIsSent()
    {
        var http = new RecordingHandler(_ => RecordingHandler.Json("{}"));

        var call = () => new PaymentApi(http.Client()).InitiateAsync(Appointment, "cash", null, Guid.NewGuid());

        await Should.ThrowAsync<ArgumentOutOfRangeException>(call);
        http.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("deposit", "retained", true)]
    [InlineData("full_fee", "refunded", false)]
    public async Task Given_OnlineConditions_When_Read_Then_TheAmountItsKindAndItsFateAreKept(string kind, string fate, bool retained)
    {
        var http = new RecordingHandler(_ => RecordingHandler.Json(
            $$"""{"actLabel":"Consultation","durationMinutes":30,"feeXof":15000,"freeCancellationHours":24,"paymentModes":["online","on_site"],"onlineAmountXof":5000,"onlineAmountKind":"{{kind}}","lateCancellationRefund":"{{fate}}"}"""));

        var result = await new AppointmentApi(http.Client()).GetConditionsAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        result.Value.ShouldBe(new BookingConditionsModel("Consultation", 30, 15000, 24, true, true, 5000, kind, retained));
    }

    [Theory]
    [InlineData("deposit")]
    [InlineData("full_fee")]
    public async Task Given_AHeldAppointment_When_BookedOnline_Then_TheModeIsSentAndTheDeadlineRead(string kind)
    {
        var http = new RecordingHandler(_ => RecordingHandler.Json(
            $$"""{"id":"{{Appointment}}","status":"pending_payment","paymentMode":"online","onlineAmountXof":5000,"onlineAmountKind":"{{kind}}","holdRemainingSeconds":900}""", HttpStatusCode.Created));
        var draft = new BookingDraft(new SlotSelectionModel(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UnixEpoch, Guid.NewGuid()), null, null, PaymentModes.Online);

        var outcome = await new AppointmentApi(http.Client()).BookAsync(draft, Guid.NewGuid());

        var appointment = outcome.Result.Value!;
        appointment.Status.ShouldBe(AppointmentStatuses.PendingPayment);
        appointment.PaymentMode.ShouldBe(PaymentModes.Online);
        appointment.OnlineAmountXof.ShouldBe(5000);
        appointment.OnlineAmountKind.ShouldBe(kind);
        appointment.HoldRemainingSeconds.ShouldBe(900);
        using var body = JsonDocument.Parse(http.Bodies.Single());
        body.RootElement.GetProperty("paymentMode").GetString().ShouldBe("online");
    }
}
