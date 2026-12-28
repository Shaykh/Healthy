using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Booking;

/// <summary>Montant à payer en ligne et modes proposés (RG-060, D5, D6, CT-17-008 et 009).</summary>
public sealed class PaymentModeRuleTests
{
    private static BookingSettings Settings(int percent, bool onSite = true) =>
        BookingSettings.Create(Guid.NewGuid(), 60, 2, 1, 24, onSite, percent);

    [Theory]
    [InlineData(10000, 3000, 50, 3000, "deposit")]     // l'acompte de l'acte l'emporte sur le pourcentage
    [InlineData(10000, 0, 30, 3000, "deposit")]
    [InlineData(10001, 0, 30, 3001, "deposit")]        // 3000,3 arrondi au franc supérieur
    [InlineData(1, 0, 1, 1, "full_fee")]              // l'arrondi atteint le tarif (R4)
    [InlineData(10000, 0, 0, 10000, "full_fee")]
    [InlineData(10000, 15000, 0, 10000, "full_fee")]   // jamais plus que le tarif ; plafonné au tarif : nature tarif entier (R4)
    [InlineData(10000, 10000, 0, 10000, "full_fee")]   // acompte de l'acte égal au tarif (R4)
    [InlineData(10000, 0, 100, 10000, "full_fee")]     // 100 % (R4)
    [InlineData(10000, 9999, 0, 9999, "deposit")]
    [InlineData(int.MaxValue, 0, 100, int.MaxValue, "full_fee")] // pas de débordement
    public void Given_TheFeeTheDepositAndThePercentage_When_Charging_Then_TheAmountFollowsTheRule(int fee, int deposit, int percent, int amount, string kind)
    {
        PaymentModeRule.Charge(fee, deposit, percent).ShouldBe(new OnlineCharge(amount, kind));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 2000, 50)]
    public void Given_AFreeAct_When_Charging_Then_NothingIsPayableOnline(int fee, int deposit, int percent)
    {
        PaymentModeRule.Charge(fee, deposit, percent).ShouldBeNull();
    }

    [Theory]
    [InlineData(true, true, 5000, "online,on_site")]
    [InlineData(true, false, 5000, "online")]
    [InlineData(true, false, 0, "")]
    [InlineData(true, true, 0, "on_site")]
    [InlineData(false, true, 5000, "on_site")]
    [InlineData(false, false, 5000, "")]
    public void Given_TheSwitchAndTheEstablishment_When_ListingTheModes_Then_OnlyTheOfferedOnesAreListed(bool enabled, bool onSite, int fee, string expected)
    {
        var offer = PaymentModeRule.For(fee, 1000, Settings(0, onSite), enabled);

        string.Join(",", offer.Modes).ShouldBe(expected);
        (offer.Online is not null).ShouldBe(offer.Modes.Contains("online"));
    }

    [Fact]
    public void Given_NoSettingsReceived_When_ListingTheModes_Then_OnSiteIsAllowedAndTheWholeFeeIsAskedOnline()
    {
        var offer = PaymentModeRule.For(5000, 0, null, true);

        offer.Modes.ShouldBe(["online", "on_site"]);
        offer.Online.ShouldBe(new OnlineCharge(5000, "full_fee"));
    }
}
