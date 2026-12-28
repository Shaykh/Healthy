using Healthy.Notification.Application.Sms;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.Sms;

/// <summary>Gabarits de SMS des rendez-vous (CT-16-011, RG-039, RG-048) : sans accents, 160 caractères au plus, sans motif, spécialité ni acte.</summary>
public sealed class AppointmentSmsTemplatesTests
{
    private static readonly DateTime Start = new(2027, 1, 7, 9, 30, 0);
    private const string Practitioner = "Dr Aïcha Koné";
    private const string Site = "Clinique Cocody";
    private const string OfferUrl = "https://patient.recette.seneya.local/rendez-vous/offre/3f2504e0-4f89-11d3-9a0c-0305e82c3301";
    private static readonly string LongName = new('é', 200);

    public static TheoryData<string> Kinds => ["confirmed", "reminder", "cancelled", "rescheduled", "offer"];

    private static string Render(string kind, string practitioner, string site) => kind switch
    {
        "confirmed" => SmsTemplates.AppointmentConfirmed("RDV-ABC123", practitioner, site, Start),
        "reminder" => SmsTemplates.AppointmentReminder("RDV-ABC123", practitioner, site, Start),
        "cancelled" => SmsTemplates.AppointmentCancelled("RDV-ABC123", practitioner, site, Start),
        "rescheduled" => SmsTemplates.AppointmentRescheduled("RDV-ABC123", practitioner, site, Start),
        _ => SmsTemplates.WaitlistOffer(practitioner, site, Start, OfferUrl)
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Given_Template_When_Rendered_Then_AsciiAtMost160AndCarriesNamesDateAndTime(string kind)
    {
        var text = Render(kind, Practitioner, Site);

        text.Length.ShouldBeLessThanOrEqualTo(SmsTemplates.MaxLength, text);
        text.ShouldAllBe(c => c >= ' ' && c <= '~', text);
        text.ShouldContain("Aicha Kone");
        text.ShouldContain("07/01");
        text.ShouldContain("09:30");
        if (kind == "offer")
            text.ShouldContain(OfferUrl);
        else
            text.ShouldContain("RDV-ABC123");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Given_VeryLongNames_When_Rendered_Then_TruncatedToOneSmsWithoutCuttingCodeDateNorLink(string kind)
    {
        var text = Render(kind, LongName, LongName);

        text.Length.ShouldBeLessThanOrEqualTo(SmsTemplates.MaxLength, text);
        text.ShouldAllBe(c => c >= ' ' && c <= '~', text);
        text.ShouldContain("09:30");
        if (kind == "offer")
            text.ShouldContain(OfferUrl);
        else
            text.ShouldContain("RDV-ABC123");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Given_Template_When_Rendered_Then_NoActNorReasonNorSpecialtyWords(string kind)
    {
        var text = Render(kind, Practitioner, Site).ToLowerInvariant();

        string[] forbidden = ["consultation", "cardiolog", "motif", "specialite", "acte", "diagnostic", "ordonnance", "maladie", "traitement"];
        forbidden.ShouldAllBe(word => !text.Contains(word), text);
    }

    [Fact]
    public void Given_Offer_When_Rendered_Then_ItStatesTheThirtyMinutes() =>
        SmsTemplates.WaitlistOffer(Practitioner, Site, Start, OfferUrl).ShouldContain("30 min");

    [Fact]
    public void Given_NameWithQuotesAndSymbols_When_Rendered_Then_PrintableAsciiOnly() =>
        SmsTemplates.AppointmentConfirmed("RDV-1", "Dr N’Guessan œuvre €", "Site « A »", Start)
            .ShouldAllBe(c => c >= ' ' && c <= '~');
}
