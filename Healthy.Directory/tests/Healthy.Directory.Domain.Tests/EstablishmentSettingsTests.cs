using Healthy.Directory.Domain;
using Shouldly;

namespace Healthy.Directory.Domain.Tests;

/// <summary>Paramètres versionnés d'un établissement : valeurs par défaut et bornes (D11, RG-082 et RG-083).</summary>
public sealed class EstablishmentSettingsTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid EstablishmentId = Guid.NewGuid();

    private static Healthy.Shared.Domain.Common.Result<EstablishmentSettings> Next(
        int horizon = 60, int notice = 2, int cancellation = 24, bool onSite = true, int deposit = 0, IReadOnlyList<string>? reminders = null) =>
        EstablishmentSettings.CreateNext(EstablishmentSettings.CreateDefault(EstablishmentId, Now), horizon, notice, cancellation, onSite, deposit, reminders ?? ["D-1@18:00", "PT2H"], "kc-user-1", Now);

    [Fact]
    public void Given_NoSettingsYet_When_CreatingDefaults_Then_TheDocumentedDefaultsApply()
    {
        var settings = EstablishmentSettings.CreateDefault(EstablishmentId, Now);

        settings.Version.ShouldBe(1);
        settings.BookingHorizonDays.ShouldBe(60);
        settings.MinimumNoticeHours.ShouldBe(2);
        settings.FreeCancellationHours.ShouldBe(24);
        settings.OnSitePaymentAllowed.ShouldBeTrue();
        settings.DepositPercent.ShouldBe(0);
        settings.Reminders.ShouldBe(["D-1@18:00", "PT2H"]);
    }

    [Fact]
    public void Given_ValidChange_When_CreatingNext_Then_TheVersionIncrements()
    {
        var result = Next(horizon: 90, deposit: 30);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Version.ShouldBe(2);
        result.Value.BookingHorizonDays.ShouldBe(90);
        result.Value.DepositPercent.ShouldBe(30);
        result.Value.ChangedBy.ShouldBe("kc-user-1");
    }

    [Theory]
    [InlineData(7)]
    [InlineData(180)]
    public void Given_HorizonAtTheBounds_When_CreatingNext_Then_ItIsAccepted(int horizon)
    {
        Next(horizon: horizon).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(6)]
    [InlineData(181)]
    public void Given_HorizonOutOfBounds_When_CreatingNext_Then_SettingOutOfBounds(int horizon)
    {
        Next(horizon: horizon).Error.Code.ShouldBe("directory.setting_out_of_bounds");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(73)]
    public void Given_NoticeOutOfBounds_When_CreatingNext_Then_SettingOutOfBounds(int notice)
    {
        Next(notice: notice).Error.Code.ShouldBe("directory.setting_out_of_bounds");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(73)]
    public void Given_FreeCancellationOutOfBounds_When_CreatingNext_Then_SettingOutOfBounds(int cancellation)
    {
        Next(cancellation: cancellation).Error.Code.ShouldBe("directory.setting_out_of_bounds");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Given_DepositOutOfBounds_When_CreatingNext_Then_SettingOutOfBounds(int deposit)
    {
        Next(deposit: deposit).Error.Code.ShouldBe("directory.setting_out_of_bounds");
    }

    [Theory]
    [InlineData("tomorrow")]
    [InlineData("PT0S")]
    [InlineData("PT0H")]
    [InlineData("PT1000M")]
    [InlineData("P1D")]
    [InlineData("D-1@24:00")]
    [InlineData("D-1@18:60")]
    [InlineData("D-2@18:00")]
    [InlineData("pt2h")]
    public void Given_InvalidReminder_When_CreatingNext_Then_SettingOutOfBounds(string reminder)
    {
        Next(reminders: [reminder]).Error.Code.ShouldBe("directory.setting_out_of_bounds");
    }

    [Theory]
    [InlineData("PT2H")]
    [InlineData("PT90M")]
    [InlineData("PT999H")]
    [InlineData("D-1@18:00")]
    [InlineData("D-1@00:00")]
    [InlineData("D-1@23:59")]
    public void Given_ValidReminder_When_CreatingNext_Then_Success(string reminder)
    {
        Next(reminders: [reminder]).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Given_TooManyReminders_When_CreatingNext_Then_SettingOutOfBounds()
    {
        Next(reminders: ["D-1@18:00", "PT1H", "PT2H", "PT3H", "PT4H", "PT5H"]).Error.Code.ShouldBe("directory.setting_out_of_bounds");
    }
}
