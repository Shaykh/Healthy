using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Payments;
using Healthy.Mobile.Core.Tests.Directory;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Payments;

/// <summary>Mes paiements (US-063) : ordre, numéro masqué, liste vide, hors connexion, déconnecté.</summary>
public class MyPaymentsViewModelTests
{
    private readonly FakePaymentApi _api = new();
    private readonly FakeTokens _tokens = new();

    private MyPaymentsViewModel Create() => new(_api, _tokens);

    [Fact]
    public async Task Given_Payments_When_Loading_Then_TheMostRecentComesFirstWithItsMaskedNumber()
    {
        _api.Payments =
        [
            new PaymentModel { AppointmentCode = "OLD", Channel = "mtn", Status = "refunded", CreatedAt = Now, RefundedAmountXof = 500 },
            new PaymentModel { AppointmentCode = "NEW", Channel = "card", Status = "succeeded", CreatedAt = Now.AddHours(1), PayerPhoneMasked = "+225******0000" },
        ];
        var model = Create();

        await model.LoadAsync();

        model.Items.Select(i => i.Payment.AppointmentCode).ShouldBe(["NEW", "OLD"]);
        model.Items[0].HasPhone.ShouldBeTrue();
        model.Items[0].ChannelKey.ShouldBe("payment.channel.card");
        model.Items[1].StatusKey.ShouldBe("payment.status.refunded");
        model.Items[1].HasRefund.ShouldBeTrue();
        model.Items[1].HasPhone.ShouldBeFalse();
        model.Items[1].DateLabel.ShouldNotBeEmpty();
        model.IsEmpty.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoPayment_When_Loading_Then_TheListIsEmpty()
    {
        var model = Create();

        await model.LoadAsync();

        model.IsEmpty.ShouldBeTrue();
    }

    [Theory]
    [InlineData("gateway.upstream_unavailable", 502, "payment.offline")]
    [InlineData("payment.invalid_query", 400, "errors.payment.invalid_query")]
    public async Task Given_AFailure_When_Loading_Then_NothingOldIsShownAsCurrent(string code, int status, string key)
    {
        var model = Create();
        _api.Payments = [new PaymentModel { CreatedAt = Now }];
        await model.LoadAsync();

        _api.Listing = ApiResult<PaymentListing>.Failure(Problem(code, status));
        await model.LoadAsync();

        model.Items.ShouldBeEmpty();
        model.IsEmpty.ShouldBeFalse();
        model.ErrorKey.ShouldBe(key);
    }

    [Fact]
    public async Task Given_NoSession_When_Loading_Then_NothingIsRead()
    {
        _tokens.AccessToken = null;
        var model = Create();

        await model.LoadAsync();

        model.IsSignedOut.ShouldBeTrue();
        _api.ListedFor.ShouldBeEmpty();
    }
}
