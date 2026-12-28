using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>Cohérence du volet réservation du jeu de recette (itération 16, D18), sans pile : les scénarios ne se gênent pas entre eux ni ne gênent le volet agenda.</summary>
public sealed class BookingDataSetTests
{
    [Fact]
    public void Given_TheBookingDataSet_When_ResolvingItsActs_Then_TheyExistInThePracticesOfTheDataSet()
    {
        var practices = RecetteDataSet.Practices.Select(p => (p.ProfessionalIndex, p.EstablishmentIndex, p.ActLabel)).ToHashSet();

        practices.ShouldContain((BookingDataSet.Reference.ProfessionalIndex, BookingDataSet.Reference.EstablishmentIndex, BookingDataSet.Reference.ActLabel));
        practices.Select(p => (p.ProfessionalIndex, p.EstablishmentIndex))
            .ShouldContain((BookingDataSet.Past.ProfessionalIndex, BookingDataSet.Past.EstablishmentIndex));
        practices.ShouldContain((BookingDataSet.NoOnSitePaymentRule.ProfessionalIndex, BookingDataSet.NoOnSitePaymentRule.EstablishmentIndex, BookingDataSet.NoOnSitePaymentRule.ActLabels.Single()));
    }

    [Fact]
    public void Given_TheBookingDataSet_When_ComparingItWithTheAgendaScenarios_Then_TheyDoNotInterfere()
    {
        var agendaProfessionals = RecetteDataSet.Rules.Select(r => r.ProfessionalIndex)
            .Append(RecetteDataSet.ProfessionalWithoutRulesIndex).Append(RecetteDataSet.SuspendedProfessionalIndex).ToHashSet();

        agendaProfessionals.ShouldNotContain(BookingDataSet.Past.ProfessionalIndex, "the temporary rule of the past appointment must not touch an agenda scenario");
        agendaProfessionals.ShouldNotContain(BookingDataSet.NoOnSitePaymentRule.ProfessionalIndex);
        BookingDataSet.Past.EstablishmentIndex.ShouldNotBe(BookingDataSet.NoOnSitePaymentRule.EstablishmentIndex);
        RecetteDataSet.Professionals.Select(p => p.Index).ShouldNotContain(BookingDataSet.UnpublishedProfessional.Index, "the unpublished practitioner is outside the published dataset");
        RecetteDataSet.Establishments.Select(e => e.Name).ShouldNotContain(BookingDataSet.UnpublishedEstablishmentName);
    }

    [Fact]
    public void Given_TheBookingDataSet_When_ReadingThePatients_Then_TheyAreFictitiousAndDistinct()
    {
        BookingDataSet.Patient.Phone.ShouldStartWith("+22507000000");
        BookingDataSet.WaitlistPatient.Phone.ShouldStartWith("+22507000000");
        BookingDataSet.WaitlistPatient.Phone.ShouldNotBe(BookingDataSet.Patient.Phone);
        BookingDataSet.FutureAppointments.ShouldBe(3);
    }
}
