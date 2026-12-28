using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.Commands.AddSite;
using Healthy.Directory.Application.Commands.PublishSettings;
using Healthy.Directory.Application.Commands.PublishSites;
using Healthy.Directory.Application.Commands.UpdateEstablishmentSettings;
using Healthy.Directory.Application.Commands.UpsertReferential;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Tests.Helpers;
using Healthy.Directory.Domain;
using Healthy.Shared.IntegrationEvents.Directory;
using Moq;
using Shouldly;

namespace Healthy.Directory.Application.Tests.Commands;

/// <summary>Sites, paramètres versionnés et référentiels.</summary>
public sealed class SiteSettingsAndReferentialCommandTests
{
    private readonly Fakes _fakes = new();

    private static ReferentialEntry Entry(string kind, string code, string? parent = null, bool active = true) =>
        ReferentialEntry.Create(kind, code, code, parent, active, null).Value;

    private AddSiteCommandHandler AddSiteHandler() =>
        new(_fakes.Repository.Object, _fakes.Referentials.Object, _fakes.Guard.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Projector.Object);

    private UpdateEstablishmentSettingsCommandHandler SettingsHandler() =>
        new(_fakes.Repository.Object, _fakes.Guard.Object, _fakes.User.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Projector.Object, _fakes.Time);

    private UpsertReferentialCommandHandler UpsertHandler() =>
        new(_fakes.Referentials.Object, _fakes.User.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, _fakes.Time);

    private Establishment GivenADraft()
    {
        var establishment = Fakes.Draft();
        _fakes.Repository.Setup(r => r.GetAsync(establishment.Id, It.IsAny<CancellationToken>())).ReturnsAsync(establishment);
        return establishment;
    }

    [Fact]
    public async Task Given_UnknownCommune_When_AddingASite_Then_TheSiteIsRejected()
    {
        var establishment = GivenADraft();

        var result = await AddSiteHandler().HandleAsync(new AddSiteCommand(establishment.Id, "Site", "atlantis", null, null, "Repere", null, null, null), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.invalid_site");
        _fakes.Repository.Verify(r => r.AddSiteAsync(It.IsAny<Site>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_InactiveCommune_When_AddingASite_Then_TheSiteIsRejected()
    {
        var establishment = GivenADraft();
        _fakes.Referentials.Setup(r => r.GetAsync(ReferentialKinds.Communes, "cocody", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(ReferentialKinds.Communes, "cocody", active: false));

        var result = await AddSiteHandler().HandleAsync(new AddSiteCommand(establishment.Id, "Site", "cocody", null, null, "Repere", null, null, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_CommuneAndLandmarkWithoutPosition_When_AddingASite_Then_TheSiteIsSaved()
    {
        var establishment = GivenADraft();
        _fakes.Referentials.Setup(r => r.GetAsync(ReferentialKinds.Communes, "cocody", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(ReferentialKinds.Communes, "cocody"));

        var result = await AddSiteHandler().HandleAsync(new AddSiteCommand(establishment.Id, "Site", "cocody", null, null, "Face a la pharmacie", null, null, null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Location.ShouldBeNull();
        _fakes.Repository.Verify(r => r.AddSiteAsync(It.IsAny<Site>(), It.IsAny<CancellationToken>()), Times.Once);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_ValidSite_When_AddingASite_Then_SiteChangedIsEnqueuedInTheSameTransaction()
    {
        // Itération 15, D4 : directory.site-changed part par l'outbox, avant la validation unique de l'unité de travail.
        var establishment = GivenADraft();
        _fakes.Referentials.Setup(r => r.GetAsync(ReferentialKinds.Communes, "cocody", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(ReferentialKinds.Communes, "cocody"));

        var result = await AddSiteHandler().HandleAsync(new AddSiteCommand(establishment.Id, "Site principal", "cocody", null, null, "Repere", null, null, null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var enqueued = _fakes.Enqueued.ShouldHaveSingleItem();
        enqueued.RoutingKey.ShouldBe("directory.site-changed");
        var published = enqueued.Event.ShouldBeOfType<SiteChangedIntegrationEvent>();
        published.SiteId.ShouldBe(result.Value.Id);
        published.Name.ShouldBe("Site principal");
        published.Active.ShouldBeTrue();
        published.EstablishmentId.ShouldBe(establishment.Id);
    }

    [Fact]
    public async Task Given_RejectedSite_When_AddingASite_Then_NoSiteChangedIsEnqueued()
    {
        var establishment = GivenADraft();

        await AddSiteHandler().HandleAsync(new AddSiteCommand(establishment.Id, "Site", "atlantis", null, null, "Repere", null, null, null), CancellationToken.None);

        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_SitesInTwoEstablishments_When_PublishingSites_Then_OneEventPerSiteIsEnqueuedUnderItsEstablishment()
    {
        var first = Fakes.Draft();
        var second = Fakes.Draft();
        var siteA = Site.Create(first.Id, "A", "cocody", null, null, "R", null, null, null).Value;
        var siteB = Site.Create(first.Id, "B", "cocody", null, null, "R", null, null, null).Value;
        var siteC = Site.Create(second.Id, "C", "cocody", null, null, "R", null, null, null).Value;
        _fakes.Repository.Setup(r => r.GetSitesAsync(first.Id, It.IsAny<CancellationToken>())).ReturnsAsync([siteA, siteB]);
        _fakes.Repository.Setup(r => r.GetSitesAsync(second.Id, It.IsAny<CancellationToken>())).ReturnsAsync([siteC]);
        var summaries = new Mock<IAdminEstablishmentSearchReader>();
        summaries.Setup(r => r.SearchAsync(string.Empty, int.MaxValue, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new EstablishmentSummaryResponse(first.Id, "E1", "clinic", "draft"), new EstablishmentSummaryResponse(second.Id, "E2", "clinic", "draft")]);
        var handler = new PublishSitesCommandHandler(summaries.Object, _fakes.Context.Object, _fakes.Repository.Object, _fakes.Outbox, _fakes.UnitOfWork.Object);

        var result = await handler.HandleAsync(new PublishSitesCommand(), CancellationToken.None);

        result.Value.ShouldBe(3);
        _fakes.Enqueued.Select(e => e.RoutingKey).Distinct().ShouldBe(["directory.site-changed"]);
        _fakes.Enqueued.Select(e => ((SiteChangedIntegrationEvent)e.Event).SiteId).ShouldBe([siteA.Id, siteB.Id, siteC.Id], ignoreOrder: true);
        _fakes.Enqueued.Select(e => ((SiteChangedIntegrationEvent)e.Event).EstablishmentId).ShouldBe([first.Id, first.Id, second.Id], ignoreOrder: true);
        _fakes.ContextsUsed.ShouldBe([first.Id, second.Id], ignoreOrder: true);
        _fakes.UnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_PublishingSettings_Then_TheCurrentVersionOfEachIsRepublishedUnchanged()
    {
        var first = Fakes.Draft();
        var second = Fakes.Draft();
        var current = EstablishmentSettings.CreateNext(EstablishmentSettings.CreateDefault(first.Id, Fakes.Now), 60, 2, 24, false, 30, ["PT2H"], null, Fakes.Now).Value;
        _fakes.Repository.Setup(r => r.GetCurrentSettingsAsync(first.Id, It.IsAny<CancellationToken>())).ReturnsAsync(current);
        var summaries = new Mock<IAdminEstablishmentSearchReader>();
        summaries.Setup(r => r.SearchAsync(string.Empty, int.MaxValue, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new EstablishmentSummaryResponse(first.Id, "E1", "clinic", "draft"), new EstablishmentSummaryResponse(second.Id, "E2", "clinic", "draft")]);
        var handler = new PublishSettingsCommandHandler(summaries.Object, _fakes.Context.Object, _fakes.Repository.Object, _fakes.Outbox, _fakes.UnitOfWork.Object, TimeProvider.System);

        var result = await handler.HandleAsync(new PublishSettingsCommand(), CancellationToken.None);

        result.Value.ShouldBe(1); // le second n'a pas de paramètres enregistrés
        var enqueued = _fakes.Enqueued.ShouldHaveSingleItem();
        enqueued.RoutingKey.ShouldBe("directory.establishment-settings-changed");
        var published = enqueued.Event.ShouldBeOfType<EstablishmentSettingsChangedIntegrationEvent>();
        published.EstablishmentId.ShouldBe(first.Id);
        published.Version.ShouldBe(2);
        published.Settings.DepositPercent.ShouldBe(30);
        published.Settings.OnSitePaymentAllowed.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ALandmarkAndOpeningHours_When_AddingASite_Then_TheResponseCarriesTheHoursAndTheSiteIsComplete()
    {
        // Recette it. 12 (RCT-12-09, RCT-12-10) : l'écran affiche les horaires saisis et signale un site incomplet (RG-012).
        var establishment = GivenADraft();
        _fakes.Referentials.Setup(r => r.GetAsync(ReferentialKinds.Communes, "cocody", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(ReferentialKinds.Communes, "cocody"));

        var result = await AddSiteHandler().HandleAsync(
            new AddSiteCommand(establishment.Id, "Site", "cocody", null, null, "Repere", null, null, """{"text":"Lun-Ven 8h-18h"}"""),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Complete.ShouldBeTrue();
        result.Value.OpeningHours.ShouldNotBeNull();
        result.Value.OpeningHours.Value.GetProperty("text").GetString().ShouldBe("Lun-Ven 8h-18h");
    }

    [Fact]
    public async Task Given_NoOpeningHours_When_AddingASite_Then_TheSiteIsAcceptedButIncomplete()
    {
        var establishment = GivenADraft();
        _fakes.Referentials.Setup(r => r.GetAsync(ReferentialKinds.Communes, "cocody", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(ReferentialKinds.Communes, "cocody"));

        var result = await AddSiteHandler().HandleAsync(new AddSiteCommand(establishment.Id, "Site", "cocody", null, null, "Repere", null, null, null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Complete.ShouldBeFalse();
        result.Value.OpeningHours.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NeighbourhoodOfAnotherCommune_When_AddingASite_Then_TheSiteIsRejected()
    {
        var establishment = GivenADraft();
        _fakes.Referentials.Setup(r => r.GetAsync(ReferentialKinds.Communes, "cocody", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(ReferentialKinds.Communes, "cocody"));
        _fakes.Referentials.Setup(r => r.GetAsync(ReferentialKinds.Neighbourhoods, "angre", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(ReferentialKinds.Neighbourhoods, "angre", "yopougon"));

        var result = await AddSiteHandler().HandleAsync(new AddSiteCommand(establishment.Id, "Site", "cocody", "angre", null, "Repere", null, null, null), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.invalid_site");
    }

    [Fact]
    public async Task Given_OutOfBoundsHorizon_When_UpdatingSettings_Then_NoVersionIsCreated()
    {
        var establishment = GivenADraft();
        _fakes.Repository.Setup(r => r.GetCurrentSettingsAsync(establishment.Id, It.IsAny<CancellationToken>())).ReturnsAsync(EstablishmentSettings.CreateDefault(establishment.Id, Fakes.Now));

        var result = await SettingsHandler().HandleAsync(new UpdateEstablishmentSettingsCommand(establishment.Id, 181, null, null, null, null, null), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.setting_out_of_bounds");
        _fakes.Repository.Verify(r => r.AddSettingsAsync(It.IsAny<EstablishmentSettings>(), It.IsAny<CancellationToken>()), Times.Never);
        _fakes.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_PartialChange_When_UpdatingSettings_Then_AbsentValuesKeepAndAVersionIsPublished()
    {
        var establishment = GivenADraft();
        _fakes.Repository.Setup(r => r.GetCurrentSettingsAsync(establishment.Id, It.IsAny<CancellationToken>())).ReturnsAsync(EstablishmentSettings.CreateDefault(establishment.Id, Fakes.Now));

        var result = await SettingsHandler().HandleAsync(new UpdateEstablishmentSettingsCommand(establishment.Id, null, null, null, null, 30, null), CancellationToken.None);

        result.Value.DepositPercent.ShouldBe(30);
        result.Value.BookingHorizonDays.ShouldBe(60);
        result.Value.Version.ShouldBe(2);
        var enqueued = _fakes.Enqueued.ShouldHaveSingleItem();
        enqueued.RoutingKey.ShouldBe("directory.establishment-settings-changed");
        var changed = enqueued.Event.ShouldBeOfType<EstablishmentSettingsChangedIntegrationEvent>();
        changed.Version.ShouldBe(2);
        changed.Settings.DepositPercent.ShouldBe(30);
    }

    [Fact]
    public async Task Given_NeighbourhoodWithoutParent_When_Upserting_Then_TheItemIsRejected()
    {
        var result = await UpsertHandler().HandleAsync(new UpsertReferentialCommand(ReferentialKinds.Neighbourhoods, "angre", "Angré", null, true, null), CancellationToken.None);

        result.Error.Code.ShouldBe("directory.invalid_referential_item");
    }

    [Fact]
    public async Task Given_NewSpecialty_When_Upserting_Then_ChangedAndAuditEventsAreEnqueued()
    {
        var result = await UpsertHandler().HandleAsync(new UpsertReferentialCommand(ReferentialKinds.Specialties, "allergologie", "Allergologie", null, true, null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _fakes.Referentials.Verify(r => r.AddAsync(It.Is<ReferentialEntry>(e => e.Code == "allergologie"), It.IsAny<CancellationToken>()), Times.Once);
        _fakes.Enqueued.Select(e => e.RoutingKey).ShouldBe(["directory.referential-changed", "directory.admin-action-recorded"]);
        _fakes.Enqueued[1].Event.ShouldBeOfType<DirectoryAdminActionRecordedIntegrationEvent>().Action.ShouldBe("upsert-referential");
    }

    [Fact]
    public async Task Given_ExistingEntry_When_Deactivating_Then_ItIsUpdatedNotAdded()
    {
        _fakes.Referentials.Setup(r => r.GetAsync(ReferentialKinds.Specialties, "pediatrie", It.IsAny<CancellationToken>())).ReturnsAsync(Entry(ReferentialKinds.Specialties, "pediatrie"));

        var result = await UpsertHandler().HandleAsync(new UpsertReferentialCommand(ReferentialKinds.Specialties, "pediatrie", "Pédiatrie", null, false, null), CancellationToken.None);

        result.Value.Active.ShouldBeFalse();
        _fakes.Referentials.Verify(r => r.AddAsync(It.IsAny<ReferentialEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_UnknownKind_When_Upserting_Then_NotFound()
    {
        var result = await UpsertHandler().HandleAsync(new UpsertReferentialCommand("colours", "red", "Rouge", null, true, null), CancellationToken.None);

        result.Error.Category.ShouldBe(Healthy.Shared.Domain.Common.ErrorCategory.NotFound);
    }
}
