using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Healthy.Mobile.Core.Localization;
using Shouldly;

namespace Healthy.Mobile.Core.Tests;

/// <summary>
/// Synchronisation du catalogue des messages d'erreur du mobile avec celui du web (D9, REV-10-005) : les ressources
/// <c>ErrorMessages*.resx</c> recopient le sous-arbre <c>errors</c> des JSON de <c>Healthy.Web/projects/shared/i18n/assets</c>.
/// </summary>
public class ErrorCatalogSyncTests
{
    /// <summary>Clé propre au mobile (repli d'un code et d'un statut inconnus), absente du catalogue web.</summary>
    private const string MobileOnlyKey = "errors.common.unknown";

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root (Healthy.Mobile/Healthy.Mobile.slnx) not found above the test assembly.");
    }

    /// <summary>Clés aplaties <c>errors.&lt;domaine&gt;.&lt;raison&gt;</c> et textes du sous-arbre <c>errors</c> d'un JSON du web.</summary>
    private static Dictionary<string, string> WebErrors(string language)
    {
        var path = Path.Combine(RepositoryRoot(), "Healthy.Web", "projects", "shared", "i18n", "assets", $"{language}.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var result = new Dictionary<string, string>();
        foreach (var domain in document.RootElement.GetProperty("errors").EnumerateObject())
        {
            foreach (var reason in domain.Value.EnumerateObject())
            {
                result[$"errors.{domain.Name}.{reason.Name}"] = reason.Value.GetString()!;
            }
        }

        return result;
    }

    /// <summary>Clés des ressources .resx de la langue (le français est la ressource neutre).</summary>
    private static HashSet<string> ResxKeys(string language)
    {
        var file = language == "fr" ? "ErrorMessages.resx" : $"ErrorMessages.{language}.resx";
        var path = Path.Combine(RepositoryRoot(), "Healthy.Mobile", "src", "Healthy.Mobile.Core", "Localization", file);
        return XDocument.Load(path).Descendants("data").Select(e => (string)e.Attribute("name")!).ToHashSet();
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("en")]
    public void Given_WebErrorCatalog_When_ComparedToResx_Then_SameKeysAndTexts(string language)
    {
        var web = WebErrors(language);
        var localizer = Localizer.CreateDefault();
        var culture = new CultureInfo(language);

        web.ShouldNotBeEmpty();
        foreach (var (key, text) in web)
        {
            localizer.Get(key, culture).ShouldBe(text, $"the text of '{key}' differs between the web catalog and the .resx ({language})");
        }

        ResxKeys(language).Except(web.Keys).ShouldBe([MobileOnlyKey], "the .resx files hold no key other than the documented mobile-only one");
    }
}
