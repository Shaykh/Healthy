using System.Globalization;
using Healthy.Mobile.Core.Localization;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests;

public class SettingsViewModelTests
{
    private sealed class FakeStore : ILanguagePreferenceStore
    {
        public string? Saved { get; set; }

        public string? Load() => Saved;

        public void Save(string language) => Saved = language;
    }

    [Fact]
    public void Given_NoSavedLanguage_When_Created_Then_FrenchIsSelectedAndVersionExposed()
    {
        var viewModel = new SettingsViewModel(new FakeStore(), "1.2.3");

        viewModel.SelectedLanguage.ShouldBe("fr");
        viewModel.AppVersion.ShouldBe("1.2.3");
        viewModel.Languages.ShouldBe(["fr", "en"]);
    }

    [Fact]
    public void Given_SavedEnglish_When_Created_Then_EnglishIsSelected()
    {
        var viewModel = new SettingsViewModel(new FakeStore { Saved = "en" }, "1.0");

        viewModel.SelectedLanguage.ShouldBe("en");
    }

    [Fact]
    public void Given_NewLanguage_When_Selected_Then_CultureAppliedSavedAndEventRaised()
    {
        var store = new FakeStore();
        var viewModel = new SettingsViewModel(store, "1.0");
        string? raised = null;
        viewModel.LanguageChanged += (_, language) => raised = language;
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            viewModel.SelectedLanguage = "en";

            store.Saved.ShouldBe("en");
            raised.ShouldBe("en");
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ShouldBe("en");
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
            CultureInfo.DefaultThreadCurrentUICulture = null;
        }
    }

    [Fact]
    public void Given_UnsupportedLanguage_When_Selected_Then_NothingIsSaved()
    {
        var store = new FakeStore();
        var viewModel = new SettingsViewModel(store, "1.0");

        viewModel.SelectedLanguage = "de";

        store.Saved.ShouldBeNull();
        viewModel.SelectedLanguage.ShouldBe("fr");
    }
}
