using System.Text.RegularExpressions;
using Healthy.Notification.Application.Sms;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.Sms;

public sealed class SmsTemplatesTests
{
    public static TheoryData<string, string> AllTemplates => new()
    {
        { SmsTemplateCodes.PhoneChangedOld, SmsTemplates.PhoneChangedOld() },
        { SmsTemplateCodes.PhoneChangedNew, SmsTemplates.PhoneChangedNew() },
        { SmsTemplateCodes.DeletionRequested, SmsTemplates.DeletionRequested(new DateTime(2027, 1, 13, 10, 0, 0, DateTimeKind.Utc)) },
        { SmsTemplateCodes.AccountDeleted, SmsTemplates.AccountDeleted() }
    };

    [Theory]
    [MemberData(nameof(AllTemplates))]
    public void Given_Template_When_Rendered_Then_AsciiOnlyAndAtMost160Characters(string code, string text)
    {
        text.Length.ShouldBeLessThanOrEqualTo(SmsTemplates.MaxLength, code);
        text.ShouldAllBe(c => c >= ' ' && c <= '~', $"{code} must be ASCII (GSM 7 bits)");
    }

    [Theory]
    [MemberData(nameof(AllTemplates))]
    public void Given_Template_When_Rendered_Then_NoPhoneNumberNorHealthData(string code, string text)
    {
        Regex.IsMatch(text, @"\d{8,}").ShouldBeFalse($"{code} must not carry a phone number");
        string[] forbidden = ["rendez-vous", "consultation", "diagnostic", "ordonnance", "medecin", "patient", "maladie", "traitement"];
        forbidden.ShouldAllBe(word => !text.Contains(word, StringComparison.OrdinalIgnoreCase), code);
    }

    [Fact]
    public void Given_EffectiveDate_When_RenderingDeletionRequested_Then_TextCarriesTheDateAndTheWayToCancel()
    {
        var text = SmsTemplates.DeletionRequested(new DateTime(2027, 1, 13, 10, 0, 0, DateTimeKind.Utc));

        text.ShouldContain("13/01/2027");
        text.ShouldContain("reconnectez-vous");
    }

    [Fact]
    public void Given_Templates_When_Listing_Then_NoWelcomeTemplateExists() =>
        typeof(SmsTemplateCodes).GetFields().Select(f => f.Name).ShouldAllBe(n => !n.Contains("Welcome", StringComparison.OrdinalIgnoreCase));

    [Theory]
    [InlineData("+2250700000089", "+***89")]
    [InlineData("+225 07 00 00 00 01", "+***01")]
    [InlineData("12", "***")]
    [InlineData("", "***")]
    public void Given_Phone_When_Masking_Then_OnlyTheLastTwoDigitsRemain(string phone, string expected) =>
        MaskedPhone.Mask(phone).ShouldBe(expected);
}
