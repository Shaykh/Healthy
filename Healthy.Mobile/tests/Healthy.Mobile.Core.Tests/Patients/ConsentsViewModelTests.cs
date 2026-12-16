using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Patients;

public class ConsentsViewModelTests
{
    private static readonly Guid Terms = Guid.NewGuid();
    private static readonly Guid Marketing = Guid.NewGuid();
    private readonly FakePatientAccountApi _api = new();

    public ConsentsViewModelTests()
    {
        _api.Consents = ApiResult<ConsentsModel>.Success(new ConsentsModel(Guid.NewGuid(), true,
        [
            new ConsentModel(Terms, "terms_of_use", "2026-12", DateTimeOffset.UtcNow, null),
            new ConsentModel(Marketing, "marketing", "2026-01", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow),
        ]));
    }

    [Fact]
    public async Task Given_Consents_When_Loading_Then_ListedWithActionsAndComplete()
    {
        var vm = new ConsentsViewModel(_api);

        await vm.LoadAsync();

        vm.ConsentsComplete.ShouldBeTrue();
        vm.Items.Select(i => i.ActionKey).ShouldBe(["consents.revoke", "consents.restore"]);
        vm.Items.Select(i => i.StatusKey).ShouldBe(["consents.status.active", "consents.status.revoked"]);
        vm.Items[0].KindKey.ShouldBe("consent.kind.terms_of_use");
        vm.Items.ShouldAllBe(i => i.CanChange);
    }

    [Fact]
    public async Task Given_AHistoryWithSeveralRecordsOfTheSameKind_When_Loading_Then_OneItemPerKindShowingTheCurrentState()
    {
        // ANO-13-007 : chaque retrait puis rétablissement ajoutait une carte « Traitement des données ».
        var now = DateTimeOffset.UtcNow;
        var activeProcessing = Guid.NewGuid();
        var latestRevokedMarketing = Guid.NewGuid();
        _api.Consents = ApiResult<ConsentsModel>.Success(new ConsentsModel(Guid.NewGuid(), true,
        [
            new ConsentModel(Guid.NewGuid(), "data_processing", "2026-12", now.AddMinutes(-20), now.AddMinutes(-15)),
            new ConsentModel(activeProcessing, "data_processing", "2026-12", now.AddMinutes(-5), null),
            new ConsentModel(Guid.NewGuid(), "data_processing", "2026-12", now.AddMinutes(-10), now.AddMinutes(-8)),
            new ConsentModel(Guid.NewGuid(), "marketing", "2026-01", now.AddMinutes(-30), now.AddMinutes(-25)),
            new ConsentModel(latestRevokedMarketing, "marketing", "2026-01", now.AddMinutes(-12), now.AddMinutes(-3)),
        ]));
        var vm = new ConsentsViewModel(_api);

        await vm.LoadAsync();

        vm.Items.Select(i => i.Kind).ShouldBe(["data_processing", "marketing"]);
        vm.Items.Select(i => i.Id).ShouldBe([activeProcessing, latestRevokedMarketing]);
        vm.Items.Select(i => i.IsActive).ShouldBe([true, false]);
    }

    [Fact]
    public async Task Given_ARestoredConsent_When_TheListIsReloaded_Then_NoDuplicateItemAppears()
    {
        _api.Requirements = ApiResult<IReadOnlyList<ConsentRequirementModel>>.Success([new ConsentRequirementModel("marketing", "2026-01", false, "Marketing text")]);
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync();
        var now = DateTimeOffset.UtcNow;
        _api.Consents = ApiResult<ConsentsModel>.Success(new ConsentsModel(Guid.NewGuid(), true,
        [
            new ConsentModel(Terms, "terms_of_use", "2026-12", now, null),
            new ConsentModel(Marketing, "marketing", "2026-01", now.AddMinutes(-10), now.AddMinutes(-5)),
            new ConsentModel(Guid.NewGuid(), "marketing", "2026-01", now, null),
        ]));

        await vm.ToggleCommand.ExecuteAsync(vm.Items[1]);
        await vm.AcceptShownCommand.ExecuteAsync(null);

        vm.Items.Count(i => i.Kind == "marketing").ShouldBe(1);
        vm.Items.Single(i => i.Kind == "marketing").IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_ServerError_When_Loading_Then_ErrorKeyAndEmptyList()
    {
        _api.Consents = ApiResult<ConsentsModel>.Failure(FakePatientAccountApi.Problem("common.route_not_found", 404));
        var vm = new ConsentsViewModel(_api);

        await vm.LoadAsync();

        vm.ErrorKey.ShouldBe("errors.common.route_not_found");
        vm.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_Caregiver_When_Loading_Then_ReadOnlyAndToggleIgnored()
    {
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync(Guid.NewGuid(), readOnly: true);

        vm.IsReadOnly.ShouldBeTrue();
        vm.Items.ShouldAllBe(i => !i.CanChange);
        await vm.ToggleCommand.ExecuteAsync(vm.Items[0]);

        _api.Revoked.ShouldBeEmpty();
        _api.Granted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ActiveConsent_When_Toggling_Then_RevokedAndListReloaded()
    {
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync();

        await vm.ToggleCommand.ExecuteAsync(vm.Items[0]);

        _api.Revoked.ShouldBe([Terms]);
        vm.SuccessKey.ShouldBe("consents.revoked");
    }

    private static readonly ApiResult<IReadOnlyList<ConsentRequirementModel>> MarketingText =
        ApiResult<IReadOnlyList<ConsentRequirementModel>>.Success([new ConsentRequirementModel("marketing", "2027-01", false, "Marketing text"), new ConsentRequirementModel("terms_of_use", "2026-12", true, "Terms text")]);

    [Fact]
    public async Task Given_ARevokedConsent_When_Restoring_Then_TheCurrentTextIsShownAndNothingIsSentBeforeAcceptance()
    {
        _api.Requirements = MarketingText;
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync();

        await vm.ToggleCommand.ExecuteAsync(vm.Items[1]);

        vm.IsTextShown.ShouldBeTrue();
        vm.IsAcceptingShown.ShouldBeTrue();
        vm.ShownText.ShouldBe("Marketing text");
        vm.ShownVersion.ShouldBe("2027-01");
        vm.ShownKindKey.ShouldBe("consent.kind.marketing");
        _api.Granted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TheTextShown_When_Accepting_Then_TheConsentIsGrantedForTheDisplayedVersion()
    {
        var dependent = Guid.NewGuid();
        _api.Requirements = MarketingText;
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync(dependent);
        await vm.ToggleCommand.ExecuteAsync(vm.Items[1]);

        await vm.AcceptShownCommand.ExecuteAsync(null);

        _api.Granted.ShouldBe([("marketing", "2027-01", (Guid?)dependent)]);
        vm.SuccessKey.ShouldBe("consents.restored");
        vm.IsTextShown.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_TheTextShown_When_Cancelling_Then_NoCall()
    {
        _api.Requirements = MarketingText;
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync();
        await vm.ToggleCommand.ExecuteAsync(vm.Items[1]);

        vm.CancelShownCommand.Execute(null);
        await vm.AcceptShownCommand.ExecuteAsync(null);

        vm.IsTextShown.ShouldBeFalse();
        _api.Granted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AGrantedConsent_When_ReadingTheText_Then_TheTextAndVersionAreShown()
    {
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync();

        vm.ReadTextCommand.Execute(vm.Items[0]);

        vm.IsTextShown.ShouldBeTrue();
        vm.IsAcceptingShown.ShouldBeFalse();
        vm.IsReadingShown.ShouldBeTrue();
        vm.ShownText.ShouldBe("CGU");
        vm.ShownVersion.ShouldBe("2026-12");

        vm.ReadTextCommand.Execute(vm.Items[0]);

        vm.IsTextShown.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ACarer_When_ReadingTheText_Then_TextShownAndNoWriteAction()
    {
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync(Guid.NewGuid(), readOnly: true);

        vm.ReadTextCommand.Execute(vm.Items[0]);
        await vm.AcceptShownCommand.ExecuteAsync(null);

        vm.ShownText.ShouldBe("CGU");
        vm.IsAcceptingShown.ShouldBeFalse();
        _api.Granted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NoTextForTheKind_When_RestoringOrReading_Then_NothingIsShownNorSent()
    {
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync();

        await vm.ToggleCommand.ExecuteAsync(vm.Items[1]);

        vm.IsTextShown.ShouldBeFalse();
        vm.ErrorKey.ShouldBe("consents.text_unavailable");
        _api.Granted.ShouldBeEmpty();

        vm.ReadTextCommand.Execute(vm.Items[1]);

        vm.IsTextShown.ShouldBeFalse();
        vm.ReadTextCommand.Execute(null);
        vm.IsTextShown.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NonLegalRepresentative_When_Toggling_Then_TranslatedRefusal()
    {
        _api.ConsentResult = ApiResult<ConsentModel>.Failure(FakePatientAccountApi.Problem("compliance.consent_requires_legal_representative", 403));
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync();

        await vm.ToggleCommand.ExecuteAsync(vm.Items[0]);

        vm.ErrorKey.ShouldBe("errors.compliance.consent_requires_legal_representative");
        vm.HasSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NullItem_When_Toggling_Then_Nothing()
    {
        var vm = new ConsentsViewModel(_api);

        await vm.ToggleCommand.ExecuteAsync(null);

        _api.Revoked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_Requirements_When_NotAllRequiredChecked_Then_AcceptRefused()
    {
        var vm = new ConsentsViewModel(_api);
        await vm.LoadRequirementsAsync();
        vm.Requirements[0].IsAccepted = true;

        vm.AllRequiredAccepted.ShouldBeFalse();
        (await vm.AcceptRequirementsAsync()).ShouldBeFalse();

        vm.ErrorKey.ShouldBe("consents.accept_required");
        _api.Granted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AllRequiredChecked_When_Accepting_Then_EachKindGranted()
    {
        var vm = new ConsentsViewModel(_api);
        await vm.LoadRequirementsAsync();
        foreach (var requirement in vm.Requirements)
        {
            requirement.IsAccepted = true;
        }

        (await vm.AcceptRequirementsAsync()).ShouldBeTrue();

        vm.AllRequiredAccepted.ShouldBeTrue();
        _api.Granted.ShouldBe([("terms_of_use", "2026-12", (Guid?)null), ("data_processing", "2026-12", (Guid?)null)]);
        vm.ConsentsComplete.ShouldBeTrue();
        vm.Requirements[0].KindKey.ShouldBe("consent.kind.terms_of_use");
    }

    [Fact]
    public async Task Given_StaleVersion_When_Accepting_Then_TranslatedErrorAndFalse()
    {
        _api.ConsentResult = ApiResult<ConsentModel>.Failure(FakePatientAccountApi.Problem("compliance.unknown_consent_version"));
        var vm = new ConsentsViewModel(_api);
        await vm.LoadRequirementsAsync();
        foreach (var requirement in vm.Requirements)
        {
            requirement.IsAccepted = true;
        }

        (await vm.AcceptRequirementsAsync()).ShouldBeFalse();

        vm.ErrorKey.ShouldBe("errors.compliance.unknown_consent_version");
    }

    [Fact]
    public async Task Given_RequirementsUnavailable_When_Loading_Then_ErrorKey()
    {
        _api.Requirements = ApiResult<IReadOnlyList<ConsentRequirementModel>>.Failure(FakePatientAccountApi.Problem("gateway.upstream_unavailable", 502));
        var vm = new ConsentsViewModel(_api);

        await vm.LoadRequirementsAsync();

        vm.ErrorKey.ShouldBe("errors.gateway.upstream_unavailable");
        vm.Requirements.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_RequirementsLoadedTwice_When_Reloading_Then_ListReplaced()
    {
        var vm = new ConsentsViewModel(_api);

        await vm.LoadRequirementsAsync();
        await vm.LoadRequirementsAsync();

        vm.Requirements.Count.ShouldBe(2);
        vm.IsIncomplete.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AcceptCommand_When_Executed_Then_SameAsMethod()
    {
        var vm = new ConsentsViewModel(_api);
        await vm.LoadRequirementsAsync();
        foreach (var requirement in vm.Requirements)
        {
            requirement.IsAccepted = true;
        }

        await vm.AcceptRequirementsCommand.ExecuteAsync(null);

        _api.Granted.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ReloadFailsAfterToggle_When_Toggling_Then_SuccessStillShown()
    {
        var vm = new ConsentsViewModel(_api);
        await vm.LoadAsync();
        _api.Consents = ApiResult<ConsentsModel>.Failure(FakePatientAccountApi.Problem("common.internal", 500));

        await vm.ToggleCommand.ExecuteAsync(vm.Items[0]);

        vm.SuccessKey.ShouldBe("consents.revoked");
        vm.Items.Count.ShouldBe(2);
    }
}
