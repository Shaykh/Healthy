using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Patients;

public class ProfileViewModelTests
{
    private readonly FakePatientAccountApi _api = new();
    private readonly InMemoryBannerStore _banner = new();

    private ProfileViewModel Create() => new(_api, _banner);

    private static ProfileViewModel Filled(ProfileViewModel vm)
    {
        vm.FirstName = "Awa";
        vm.LastName = "Kone";
        vm.DateOfBirth = new DateTime(1990, 4, 2);
        vm.Gender = "female";
        return vm;
    }

    [Fact]
    public async Task Given_ProfileNotCreated_When_Loading_Then_NeedsRegistrationAndCommunesLoaded()
    {
        _api.Profile = ApiResult<PatientProfileModel>.Failure(FakePatientAccountApi.Problem("common.route_not_found", 404));
        var vm = Create();

        await vm.LoadAsync();

        vm.NeedsRegistration.ShouldBeTrue();
        vm.HasError.ShouldBeFalse();
        vm.Communes.Select(c => c.Code).ShouldBe(["ABJ"]);
        vm.IsLoading.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ServerError_When_Loading_Then_TranslatedErrorKey()
    {
        _api.Profile = ApiResult<PatientProfileModel>.Failure(FakePatientAccountApi.Problem("gateway.upstream_unavailable", 502));
        var vm = Create();

        await vm.LoadAsync();

        vm.ErrorKey.ShouldBe("errors.gateway.upstream_unavailable");
        vm.NeedsRegistration.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ProfileWithMissingFields_When_Loading_Then_IncompleteBannerListsThem()
    {
        _api.Profile = ApiResult<PatientProfileModel>.Success(new PatientProfileModel { FirstName = "Awa", MissingFields = ["dateOfBirth", "gender"] });
        var vm = Create();

        await vm.LoadAsync();

        vm.HasMissingFields.ShouldBeTrue();
        vm.MissingFieldKeys.ShouldBe(["profile.field.dateOfBirth", "profile.field.gender"]);
    }

    [Fact]
    public async Task Given_CompleteProfile_When_Loading_Then_NoIncompleteBanner()
    {
        var vm = Create();

        await vm.LoadAsync();

        vm.HasMissingFields.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_CommuneAndCoverage_When_Loading_Then_CoverageIsMarkedUnverified()
    {
        _api.Profile = ApiResult<PatientProfileModel>.Success(new PatientProfileModel
        {
            CommuneCode = "ABJ",
            Phone = "+2250700000001",
            DateOfBirth = new DateOnly(1990, 4, 2),
            EmergencyContact = new EmergencyContactModel("Moussa", "+2250700000002"),
            Coverages = [new CoverageModel("cmu", "123", null, null, false)],
        });
        var vm = Create();

        await vm.LoadAsync();

        vm.SelectedCommune!.Label.ShouldBe("Abidjan");
        vm.CoverageUnverifiedKey.ShouldBe("profile.coverage.unverified");
        vm.CoverageKind.ShouldBe("cmu");
        vm.EmergencyName.ShouldBe("Moussa");
        vm.AccountPhone.ShouldBe("+2250700000001");
        vm.DateOfBirthSet.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_NoCoverage_When_Loading_Then_NoUnverifiedMention()
    {
        var vm = Create();

        await vm.LoadAsync();

        vm.CoverageUnverifiedKey.ShouldBeEmpty();
        vm.CoverageNeedsNumber.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_CommunesUnavailable_When_Loading_Then_ProfileStillShown()
    {
        _api.Communes = ApiResult<IReadOnlyList<CommuneModel>>.Failure(FakePatientAccountApi.Problem("gateway.upstream_unavailable", 502));
        var vm = Create();

        await vm.LoadAsync();

        vm.Communes.ShouldBeEmpty();
        vm.HasError.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_CancelledDeletion_When_LoadingTwice_Then_BannerShownOncePerDate()
    {
        var cancelled = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
        _api.Profile = ApiResult<PatientProfileModel>.Success(new PatientProfileModel { DeletionCancelledAt = cancelled });
        var vm = Create();

        await vm.LoadAsync();
        vm.ShowDeletionCancelled.ShouldBeTrue();
        await vm.LoadAsync();
        vm.ShowDeletionCancelled.ShouldBeFalse();

        var next = cancelled.AddDays(3);
        _api.Profile = ApiResult<PatientProfileModel>.Success(new PatientProfileModel { DeletionCancelledAt = next });
        await vm.LoadAsync();
        vm.ShowDeletionCancelled.ShouldBeTrue();
        _banner.LastShownCancelledAt.ShouldBe(next);
    }

    [Fact]
    public async Task Given_DeletionPending_When_Loading_Then_PendingBannerWithDate()
    {
        var effective = new DateTimeOffset(2027, 1, 5, 0, 0, 0, TimeSpan.Zero);
        _api.Profile = ApiResult<PatientProfileModel>.Success(new PatientProfileModel { Status = PatientStatuses.DeletionPending, DeletionEffectiveAt = effective });
        var vm = Create();

        await vm.LoadAsync();

        vm.IsDeletionPending.ShouldBeTrue();
        vm.DeletionEffectiveAt.ShouldBe(effective);
    }

    [Fact]
    public async Task Given_MissingRequiredFields_When_Saving_Then_ValidationKeyAndNoCall()
    {
        var vm = Create();

        (await vm.SaveAsync()).ShouldBeFalse();
        vm.ErrorKey.ShouldBe("validation.name_required");

        vm.FirstName = "Awa";
        vm.LastName = "Kone";
        await vm.SaveAsync();
        vm.ErrorKey.ShouldBe("validation.birthdate_required");

        vm.DateOfBirth = new DateTime(1990, 1, 1);
        await vm.SaveAsync();
        vm.ErrorKey.ShouldBe("validation.gender_required");
        _api.SavedForm.ShouldBeNull();
    }

    [Fact]
    public async Task Given_InvalidEmergencyPhone_When_Saving_Then_PhoneFormatKey()
    {
        var vm = Filled(Create());
        vm.EmergencyPhone = "0700";

        (await vm.SaveAsync()).ShouldBeFalse();

        vm.ErrorKey.ShouldBe("validation.phone_format");
    }

    [Fact]
    public async Task Given_CoverageWithoutNumber_When_Saving_Then_CoverageNumberRequired()
    {
        var vm = Filled(Create());
        vm.CoverageKind = "cmu";

        (await vm.SaveAsync()).ShouldBeFalse();

        vm.ErrorKey.ShouldBe("validation.coverage_number_required");
    }

    [Fact]
    public async Task Given_ValidForm_When_Saving_Then_FormSentAndSuccessShown()
    {
        var vm = Create();
        await vm.LoadAsync();
        Filled(vm);
        vm.SelectedCommune = vm.Communes[0];
        vm.CoverageKind = "insurance";
        vm.CoverageNumber = " 987 ";
        vm.InsurerCode = "NSIA";
        vm.EmergencyName = "Moussa";
        vm.EmergencyPhone = "+2250700000002";
        vm.Email = "";

        (await vm.SaveAsync()).ShouldBeTrue();

        vm.SuccessKey.ShouldBe("profile.saved");
        vm.HasError.ShouldBeFalse();
        var form = _api.SavedForm!;
        form.DateOfBirth.ShouldBe(new DateOnly(1990, 4, 2));
        form.CommuneCode.ShouldBe("ABJ");
        form.Email.ShouldBeNull();
        form.Coverages.ShouldHaveSingleItem().ShouldBe(new CoverageModel("insurance", "987", "NSIA", null, false));
        form.EmergencyContact.ShouldBe(new EmergencyContactModel("Moussa", "+2250700000002"));
    }

    [Fact]
    public async Task Given_UnderageRefusal_When_Saving_Then_TranslatedUnderageMessage()
    {
        _api.SaveResult = ApiResult<PatientProfileModel>.Failure(FakePatientAccountApi.Problem("patient.underage"));
        var vm = Filled(Create());

        (await vm.SaveAsync()).ShouldBeFalse();

        vm.ErrorKey.ShouldBe("errors.patient.underage");
        vm.HasSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_UnknownCode_When_Failing_Then_GenericKeyOfTheStatus()
    {
        _api.SaveResult = ApiResult<PatientProfileModel>.Failure(FakePatientAccountApi.Problem("patient.something_new", 409));
        var vm = Filled(Create());

        await vm.SaveAsync();

        vm.ErrorKey.ShouldBe("errors.common.conflict");
    }

    [Fact]
    public async Task Given_ValidForm_When_ExecutingSaveCommand_Then_Saved()
    {
        var vm = Create();
        await vm.LoadAsync();
        Filled(vm);

        await vm.SaveCommand.ExecuteAsync(null);

        vm.SuccessKey.ShouldBe("profile.saved");
        vm.CoverageIsInsurance.ShouldBeFalse();
        vm.CoverageKind = "insurance";
        vm.CoverageIsInsurance.ShouldBeTrue();
        vm.HasAccountPhone.ShouldBeFalse();
    }
}
