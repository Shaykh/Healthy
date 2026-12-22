using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Localization;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Agenda;

/// <summary>Présentation des lignes de l'agenda : couleur, icône et mot pour chaque statut (jamais la couleur seule), blocage en pointillés.</summary>
public class AgendaItemStylesTests
{
    private static AgendaItem Appointment(string? status) =>
        new(AgendaItemKind.Appointment, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(30), null, false, status, null);

    [Theory]
    [InlineData("confirmed", AgendaRole.Success)]
    [InlineData("completed", AgendaRole.Success)]
    [InlineData("pending", AgendaRole.Warning)]
    [InlineData("pending_payment", AgendaRole.Warning)]
    [InlineData("arrived", AgendaRole.Info)]
    [InlineData("in_consultation", AgendaRole.Info)]
    [InlineData("cancelled", AgendaRole.Danger)]
    [InlineData("no_show", AgendaRole.Danger)]
    [InlineData("expired", AgendaRole.Neutral)]
    public void Given_AStatus_When_Styling_Then_RoleIconAndWordAreAllSet(string status, AgendaRole role)
    {
        var style = AgendaItemStyles.For(Appointment(status));

        style.Role.ShouldBe(role);
        style.Glyph.ShouldNotBeNullOrEmpty();
        style.LabelKey.ShouldBe($"agenda.status.{status}");
        style.Dashed.ShouldBeFalse();
        var localizer = Localizer.CreateDefault();
        foreach (var culture in new[] { "fr", "en" })
        {
            localizer.Get(style.LabelKey, new System.Globalization.CultureInfo(culture)).ShouldNotBe(style.LabelKey);
        }
    }

    [Fact]
    public void Given_EachStatus_When_Styling_Then_IconsAreDistinct()
    {
        var statuses = new[] { "confirmed", "completed", "pending", "pending_payment", "arrived", "in_consultation", "cancelled", "no_show", "expired" };

        statuses.Select(s => AgendaItemStyles.For(Appointment(s)).Glyph).Distinct().Count().ShouldBe(statuses.Length);
    }

    [Fact]
    public void Given_ABlock_When_Styling_Then_ItIsDashed()
    {
        var block = new AgendaItem(AgendaItemKind.Block, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1), null, false, null, "Formation");

        var style = AgendaItemStyles.For(block);

        style.Dashed.ShouldBeTrue();
        style.LabelKey.ShouldBe("agenda.block");
    }

    [Theory]
    [InlineData(true, "agenda.availability_online")]
    [InlineData(false, "agenda.availability_offline")]
    public void Given_AnAvailability_When_Styling_Then_TheOnlineBookingIsSaidInWords(bool online, string key)
    {
        var item = new AgendaItem(AgendaItemKind.Availability, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1), null, online, null, null);

        AgendaItemStyles.For(item).LabelKey.ShouldBe(key);
    }
}
