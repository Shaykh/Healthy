using System.Text.RegularExpressions;
using System.Xml.Linq;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Écrans de la réservation de l'application Patient (US-031 à US-038, US-045, US-046). Les projets MAUI ne sont pas chargeables par un projet
/// <c>net10.0</c> : les règles lisent les sources.
/// </summary>
public class BookingScreensTests
{
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";

    private static string Source(params string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return Path.Combine([root, "Healthy.Mobile", "src", .. parts]);
    }

    private static string Patient(params string[] parts) => Source(["Healthy.Mobile.Patient", .. parts]);

    private static XDocument Page(string name)
    {
        File.Exists(Patient("Pages", name + ".xaml")).ShouldBeTrue($"{name}.xaml is missing");
        return XDocument.Load(Patient("Pages", name + ".xaml"));
    }

    private static XElement ById(XDocument page, string id) =>
        page.Descendants().SingleOrDefault(e => (string?)e.Attribute("AutomationId") == id).ShouldNotBeNull($"no element {id}");

    private static HashSet<string> Keys(string file) =>
        XDocument.Load(file).Root!.Elements("data").Select(d => (string)d.Attribute("name")!).ToHashSet();

    [Theory]
    [InlineData("booking", "BookingPage")]
    [InlineData("appointments", "MyAppointmentsPage")]
    [InlineData("appointment", "AppointmentPage")]
    [InlineData("reschedule", "ReschedulePage")]
    [InlineData("waitlist", "WaitlistPage")]
    [InlineData("waitlist-join", "WaitlistJoinPage")]
    [InlineData("offer", "OfferPage")]
    [InlineData("notifications", "NotificationsPage")]
    [InlineData("preferences", "PreferencesPage")]
    [InlineData("payment", "PaymentPage")]
    [InlineData("payments", "MyPaymentsPage")]
    public void Given_AScreen_When_Read_Then_ItExistsItsRouteAndServicesAreRegistered(string route, string page)
    {
        Page(page);
        File.ReadAllText(Patient("AppShell.xaml.cs")).ShouldContain($"Routing.RegisterRoute(\"{route}\", typeof(Pages.{page}))");
        File.ReadAllText(Patient("MauiProgram.cs")).ShouldContain($"AddTransient<{page}>");
    }

    [Fact]
    public void Given_TheProfessionalPage_When_Read_Then_BookingIsOfferedAndTheWaitlistWhenNoSlotIsFree()
    {
        var page = Page("ProfessionalPage");

        page.Descendants().ShouldNotContain(e => (string?)e.Attribute("AutomationId") == "BookingComingSoon");
        ((string?)ById(page, "JoinWaitlistButton").Attribute("IsVisible")).ShouldBe("{Binding HasNoSlots}");
        File.ReadAllText(Patient("Pages", "ProfessionalPage.xaml.cs")).ShouldContain("\"booking\"");
    }

    [Fact]
    public void Given_TheCancellation_When_Read_Then_TheReasonIsBoundedAndNoMedicalInformationIsAsked()
    {
        var page = Page("AppointmentPage");

        ((string?)ById(page, "CancelReason").Attribute("MaxLength")).ShouldBe("500");
        ((string?)ById(page, "CancelReasonHint").Attribute("Text")).ShouldBe("{loc:Translate appointments.reason_hint}");
        ById(page, "LateWarning");
    }

    [Fact]
    public void Given_ThePaymentScreens_When_Read_Then_NothingIsKeptNoCardIsTypedAndTheSystemBrowserIsUsed()
    {
        var sources = new[]
        {
            Patient("Pages", "PaymentPage.xaml.cs"),
            Source("Healthy.Mobile.Core", "ViewModels", "PaymentViewModel.cs"),
            Source("Healthy.Mobile.Core", "Payments", "PaymentApi.cs"),
        };
        foreach (var source in sources)
        {
            var text = File.ReadAllText(source);
            foreach (var forbidden in new[] { "Preferences.", "SecureStorage", "IKeyValueStore", "ISecureValueStore", "ILogger", "Console." })
            {
                text.ShouldNotContain(forbidden, customMessage: source);
            }
        }

        // Un seul champ de saisie : le numéro Mobile Money. La carte se saisit chez l'agrégateur, jamais dans une vue intégrée.
        var page = Page("PaymentPage");
        page.Descendants(Maui + "Entry").ShouldHaveSingleItem();
        page.Descendants(Maui + "WebView").ShouldBeEmpty();
        File.ReadAllText(Patient("Services", "DeviceServices.cs")).ShouldContain("BrowserLaunchMode.External");
    }

    [Fact]
    public void Given_TheCancellationReason_When_ReadingTheScreens_Then_OnlyTheDetailShowsItAsPlainText()
    {
        var reason = ById(Page("AppointmentPage"), "CancellationReason");

        ((string?)reason.Attribute("Text")).ShouldBe("{Binding CancellationReason}");
        reason.Attribute("TextType").ShouldBeNull();

        var others = Directory.EnumerateFiles(Source(), "*.xaml", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith("AppointmentPage.xaml", StringComparison.Ordinal))
            .Where(path => File.ReadAllText(path).Contains("CancellationReason", StringComparison.Ordinal));
        others.ShouldBeEmpty();
    }

    [Fact]
    public void Given_ThePreferences_When_Read_Then_OnlyRemindersCanBeSwitchedAndMandatorySmsAreExplained()
    {
        var page = Page("PreferencesPage");

        page.Descendants(Maui + "Switch").ShouldHaveSingleItem();
        ((string?)ById(page, "MandatorySms").Attribute("Text")).ShouldBe("{loc:Translate preferences.mandatory_sms}");
    }

    /// <summary>La préférence « e-mail » n'a pas d'effet : elle n'est pas montrée (décision du 24/12/2026).</summary>
    [Fact]
    public void Given_ThePreferences_When_Read_Then_EmailIsNotMentioned()
    {
        File.ReadAllText(Patient("Pages", "PreferencesPage.xaml")).ShouldNotContain("mail", Case.Insensitive);
        foreach (var language in new[] { "", ".en" })
        {
            Keys(Patient("Resources", "Strings", $"AppStrings{language}.resx")).ShouldNotContain("preferences.email_not_yet");
        }
    }

    [Theory]
    [InlineData("MenuAppointmentsButton")]
    [InlineData("MenuWaitlistButton")]
    [InlineData("MenuNotificationsButton")]
    [InlineData("MenuPreferencesButton")]
    [InlineData("OfflineAppointmentsButton")]
    public void Given_TheAccountPage_When_Read_Then_TheBookingEntriesAreThere(string id) => ById(Page("AccountPage"), id);

    [Theory]
    [InlineData("MyAppointmentsPage")]
    [InlineData("AppointmentPage")]
    public void Given_AppointmentScreens_When_Read_Then_TheSharedCardIsUsed(string name) =>
        Page(name).Descendants().ShouldContain(e => e.Name.LocalName == "AppointmentCardView");

    [Fact]
    public void Given_ThePatientApplication_When_Composed_Then_LocalAppointmentDataFollowsTheSession() =>
        File.ReadAllText(Patient("MauiProgram.cs")).ShouldContain("AppointmentSessionCleanup.Attach(");

    [Fact]
    public void Given_TheProApplication_When_Composed_Then_TheLocalAgendaFollowsTheSession() =>
        File.ReadAllText(Source("Healthy.Mobile.Pro", "MauiProgram.cs")).ShouldContain("AgendaSessionCleanup.Attach(");

    [Fact]
    public void Given_TheAppointmentCache_When_Read_Then_ItIsEncryptedByTheDeviceAndNeverKeptInClear()
    {
        var cache = File.ReadAllText(Source("Healthy.Mobile.Core", "Appointments", "AppointmentCache.cs"));
        cache.ShouldNotContain("IKeyValueStore");
        cache.ShouldNotContain("Preferences");

        File.ReadAllText(Patient("MauiProgram.cs")).ShouldContain("AddSingleton<ISecureValueStore>(_ => new SecureStorageValueStore(");
        // Dans la bibliothèque d'interface commune : les applications n'appellent pas SecureStorage elles-mêmes (règle d'authentification).
        var path = Source("Healthy.Mobile.UI", "Storage", "SecureStorageValueStore.cs");
        File.Exists(path).ShouldBeTrue("the encrypted store is missing");
        var store = File.ReadAllText(path);
        store.ShouldContain("SecureStorage.Default");
        store.ShouldNotContain("Preferences");
    }

    [Theory]
    [InlineData("BookingPage")]
    [InlineData("WaitlistJoinPage")]
    [InlineData("ReschedulePage")]
    public void Given_ABookingScreen_When_Read_Then_ARefusalIsExplainedAboveTheScroll(string name)
    {
        var view = Page(name).Descendants().SingleOrDefault(e => e.Name.LocalName == "BookingRefusalView").ShouldNotBeNull();

        ((string?)view.Attribute("Refusal")).ShouldBe("{Binding Refusal}");
        view.Ancestors().ShouldNotContain(e => e.Name.LocalName == "ScrollView");
    }

    [Fact]
    public void Given_TheRefusalView_When_Read_Then_ItIsAnnouncedAndOpensTheScreensWithoutAnIdentifierInTheRoute()
    {
        var code = File.ReadAllText(Patient("Controls", "BookingRefusalView.xaml.cs"));

        code.ShouldContain("SemanticScreenReader.Announce");
        code.ShouldContain("SetSemanticFocus");
        foreach (var route in new[] { "\"consents\"", "\"profile\"", "\"dependents\"", "ShellNavigationQueryParameters" })
        {
            code.ShouldContain(route);
        }

        code.ShouldNotContain("dependentId=");
        File.ReadAllText(Patient("Pages", "DependentsPage.xaml.cs")).ShouldContain("IQueryAttributable");
        foreach (var language in new[] { "", ".en" })
        {
            var keys = Keys(Patient("Resources", "Strings", $"AppStrings{language}.resx"));
            Regex.Matches(code, "\"(refusal\\.\\w+)\"").Select(m => m.Groups[1].Value).Where(k => !keys.Contains(k)).ShouldBeEmpty();
        }
    }

    [Theory]
    [InlineData("DeletionAppointmentsEffect", "{loc:Translate deletion.appointments_effect}")]
    [InlineData("DeletionUpcomingUnknown", "{loc:Translate deletion.upcoming_unknown}")]
    [InlineData("DeletionUpcoming", null)]
    public void Given_TheDeletionScreen_When_Read_Then_UpcomingAppointmentsAreAnnounced(string id, string? text)
    {
        var element = ById(Page("AccountDeletionPage"), id);

        if (text is not null)
        {
            ((string?)element.Attribute("Text")).ShouldBe(text);
        }

        File.ReadAllText(Patient("Pages", "AccountDeletionPage.xaml.cs")).ShouldContain("LoadAsync");
    }

    [Theory]
    [InlineData("")]
    [InlineData(".en")]
    public void Given_EveryTextUsed_When_Read_Then_ItExistsInTheLanguage(string language)
    {
        var keys = Keys(Patient("Resources", "Strings", $"AppStrings{language}.resx"));
        keys.UnionWith(Keys(Source("Healthy.Mobile.Core", "Localization", $"CoreStrings{language}.resx")));
        keys.UnionWith(Keys(Source("Healthy.Mobile.Core", "Localization", $"ErrorMessages{language}.resx")));

        var fromXaml = Directory.EnumerateFiles(Patient("Pages"), "*.xaml")
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\{loc:Translate ([\w.]+)\}").Select(m => m.Groups[1].Value));
        var fromCode = Directory.EnumerateFiles(Source("Healthy.Mobile.Core", "ViewModels"), "*.cs")
            .Concat(Directory.EnumerateFiles(Patient("Pages"), "*.cs"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"""((?:booking|appointments|waitlist|offer|notifications|preferences|deletion|slots)\.[\w.]+)""").Select(m => m.Groups[1].Value))
            .Where(k => k != StoredKey);

        fromXaml.Concat(fromCode).Distinct().Where(k => !keys.Contains(k)).Order().ShouldBeEmpty();
    }

    /// <summary>Clé de stockage local, qui n'est pas un texte.</summary>
    private const string StoredKey = "appointments.cache";
}
