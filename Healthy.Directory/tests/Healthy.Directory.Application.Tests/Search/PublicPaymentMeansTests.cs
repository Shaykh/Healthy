using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Application.Queries.GetEstablishmentPublicProfile;
using Healthy.Directory.Application.Queries.GetProfessionalPublicProfile;
using Healthy.Directory.Domain;
using Microsoft.Extensions.Options;
using Moq;
using Shouldly;

namespace Healthy.Directory.Application.Tests.Search;

/// <summary>ANO-17-001 : les moyens de paiement d'une fiche suivent la règle des conditions de réservation, et non le seul pourcentage d'acompte.</summary>
public sealed class PublicPaymentMeansTests
{
    private static readonly DateTime T0 = new(2026, 12, 29, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(true, true, 0, 15000, true, new[] { "on_site", "online" })]
    [InlineData(true, false, 0, 15000, true, new[] { "online" })]
    [InlineData(true, true, 30, 15000, true, new[] { "on_site", "online" })]
    [InlineData(false, true, 30, 15000, true, new[] { "on_site" })]
    [InlineData(false, false, 0, 15000, true, new string[0])]
    [InlineData(true, true, 0, 0, true, new[] { "on_site" })]
    [InlineData(true, true, 0, 15000, false, new[] { "on_site" })]
    public async Task Given_SettingsAndTheSwitch_When_ReadingTheProfiles_Then_ThePaymentMeansMatchTheBookingConditions(
        bool enabled, bool onSite, int depositPercent, int fee, bool onlineBooking, string[] expected)
    {
        var establishment = Establishment.Create("Clinique du Plateau", "clinic", null, null, "kc-owner").Value;
        establishment.Submit(true, true, T0);
        establishment.Verify(T0);
        establishment.RefreshPublication(1);
        var site = Site.Create(establishment.Id, "Site 1", "yopougon", null, "Rue 12", null, 5.33, -4.08, "{}").Value;
        var settings = EstablishmentSettings.CreateNext(
            EstablishmentSettings.CreateDefault(establishment.Id, T0), 60, 2, 24, onSite, depositPercent, ["PT2H"], "kc", T0).Value;
        var professionalId = Guid.NewGuid();
        var profile = PractitionerProfile.Create(professionalId, "Awa Konan", "female", "doctor", ["pediatrie"], null, T0);
        var act = PublicAct.Create(Guid.NewGuid(), professionalId, establishment.Id, "Consultation", 30, fee, 0, false, onlineBooking, false, T0);
        var entries = SearchProjectionBuilder.Build(
            new SearchProjectionInput(
                establishment, [site], settings, [EstablishmentPractitioner.Create(Guid.NewGuid(), establishment.Id, professionalId, ["practitioner"], "active", T0)],
                new Dictionary<Guid, ProfessionalState> { [professionalId] = ProfessionalState.Create(professionalId, ProfessionalState.VerifiedStatus, T0) },
                new Dictionary<Guid, PractitionerProfile> { [professionalId] = profile }, [act], [], false, new Dictionary<string, string>()),
            T0);
        var professionalEntries = entries.Where(e => e.Kind == SearchKinds.Professional).ToList();
        var reader = new Mock<IDirectorySearchReader>();
        reader.Setup(r => r.GetProfessionalAsync(professionalId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProfessionalPublicData(profile, professionalEntries, [act]));
        reader.Setup(r => r.GetEstablishmentAsync(establishment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EstablishmentPublicData(entries.Where(e => e.Kind == SearchKinds.Establishment).ToList(), professionalEntries));
        var options = Options.Create(new OnlinePaymentOptions { OnlinePaymentEnabled = enabled });

        var professional = await new GetProfessionalPublicProfileQueryHandler(reader.Object, options)
            .HandleAsync(new GetProfessionalPublicProfileQuery(professionalId), CancellationToken.None);
        professional.Value.AcceptedPaymentMeans.ShouldBe(expected);

        // La fiche d'établissement ne lit pas les actes : elle annonce le paiement en ligne dès qu'un praticien publié a un tarif.
        if (onlineBooking)
        {
            var clinic = await new GetEstablishmentPublicProfileQueryHandler(reader.Object, options)
                .HandleAsync(new GetEstablishmentPublicProfileQuery(establishment.Id), CancellationToken.None);
            clinic.Value.AcceptedPaymentMeans.ShouldBe(expected);
        }
    }
}
