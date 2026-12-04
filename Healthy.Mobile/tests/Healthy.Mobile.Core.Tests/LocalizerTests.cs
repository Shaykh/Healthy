using System.Globalization;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Localization;
using Shouldly;

namespace Healthy.Mobile.Core.Tests;

public class LocalizerTests
{
    private static readonly CultureInfo French = new("fr");
    private static readonly CultureInfo English = new("en");

    [Theory]
    [InlineData("common.validation", "fr", "Les données envoyées sont invalides.")]
    [InlineData("common.validation", "en", "The submitted data is invalid.")]
    [InlineData("gateway.upstream_unavailable", "fr", "Un service est momentanément indisponible. Réessayez dans quelques instants.")]
    [InlineData("gateway.upstream_timeout", "en", "The service took too long to respond. Try again later.")]
    [InlineData("auth.unauthenticated", "en", "You are not signed in or your session has expired. Sign in again.")]
    public void Given_StableErrorCode_When_Translated_Then_MessageMatchesTheWebCatalog(string code, string language, string expected)
    {
        var localizer = Localizer.CreateDefault();

        localizer.Get($"errors.{code}", new CultureInfo(language)).ShouldBe(expected);
    }

    [Fact]
    public void Given_UnknownKey_When_Translated_Then_KeyIsReturned()
    {
        Localizer.CreateDefault().Get("errors.unknown.code", French).ShouldBe("errors.unknown.code");
    }

    [Fact]
    public void Given_UnsupportedCulture_When_Translated_Then_FallsBackToFrench()
    {
        Localizer.CreateDefault().Get("errors.common.internal", new CultureInfo("de")).ShouldStartWith("Une erreur inattendue");
    }

    [Fact]
    public void Given_ProblemWithKnownCode_When_MessageRequested_Then_TranslatedByCode()
    {
        var problem = new ApiProblem { Status = 502, Code = "gateway.upstream_unavailable" };

        Localizer.CreateDefault().ErrorMessage(problem, English).ShouldStartWith("A service is temporarily unavailable");
    }

    [Fact]
    public void Given_ProblemWithUnknownCode_When_MessageRequested_Then_FallsBackToTheStatusMessage()
    {
        var problem = new ApiProblem { Status = 504, Code = "billing.something_new" };

        Localizer.CreateDefault().ErrorMessage(problem, English).ShouldStartWith("The service took too long");
    }

    [Fact]
    public void Given_SeveralSources_When_KeyIsInTheSecond_Then_ItIsFound()
    {
        var localizer = new Localizer(LocalizerSources.Errors, LocalizerSources.Strings);

        localizer.Get("tab.settings", English).ShouldBe("Settings");
    }

    [Fact]
    public void Given_Language_Then_SupportedListAndDefaultAreFrenchFirst()
    {
        AppLanguage.Supported.ShouldBe(["fr", "en"]);
        AppLanguage.Default.ShouldBe("fr");
        AppLanguage.Normalize("EN-us").ShouldBe("en");
        AppLanguage.Normalize("de").ShouldBe("fr");
        AppLanguage.Normalize(null).ShouldBe("fr");
    }
}
