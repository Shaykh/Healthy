using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>Cohérence du volet paiement du jeu de recette (sans pile).</summary>
public sealed class PaymentDataSetTests
{
    [Fact]
    public void Given_ThePaymentDataSet_When_ComparedWithTheOtherVolets_Then_ItTargetsKnownPracticesAndKeepsTheReferencePractitionerFree()
    {
        var practices = RecetteDataSet.Practices.Select(p => (p.ProfessionalIndex, p.EstablishmentIndex)).ToList();
        foreach (var (professional, establishment) in new[]
                 {
                     (PaymentDataSet.DepositAct.ProfessionalIndex, PaymentDataSet.DepositAct.EstablishmentIndex),
                     (PaymentDataSet.Percentage.ProfessionalIndex, PaymentDataSet.Percentage.EstablishmentIndex),
                     (PaymentDataSet.OnlineOnly.ProfessionalIndex, PaymentDataSet.OnlineOnly.EstablishmentIndex),
                     (PaymentDataSet.Paid.ProfessionalIndex, PaymentDataSet.Paid.EstablishmentIndex)
                 })
            practices.ShouldContain((professional, establishment));

        PaymentDataSet.DepositAct.ProfessionalIndex.ShouldNotBe(BookingDataSet.Reference.ProfessionalIndex);
        PaymentDataSet.DepositAct.DepositXof.ShouldBeInRange(1, PaymentDataSet.DepositAct.FeeXof - 1);
        PaymentDataSet.OnlineOnly.EstablishmentIndex.ShouldBe(BookingDataSet.NoOnSitePaymentRule.EstablishmentIndex);
        // Le compte de facturation est dans l'établissement 1, comme les autres comptes non praticiens.
        PaymentDataSet.Paid.EstablishmentIndex.ShouldBe(1);
    }

    [Theory]
    [InlineData(PaymentDataSet.Success, "+2250700001000")]
    [InlineData(PaymentDataSet.Refused, "+2250700001001")]
    [InlineData(PaymentDataSet.NotificationLost, "+2250700001005")]
    public void Given_AScenario_When_BuildingThePayerPhone_Then_TheLastTwoDigitsSelectIt(int scenario, string expected) =>
        OnlinePaymentClient.PayerPhone(scenario).ShouldBe(expected);
}
