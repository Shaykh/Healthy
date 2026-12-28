using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Patients;

public class DependentsViewModelTests
{
    private static readonly Guid ChildId = Guid.NewGuid();
    private static readonly Guid ParentId = Guid.NewGuid();
    private readonly FakePatientAccountApi _api = new();

    public DependentsViewModelTests()
    {
        _api.Dependents = ApiResult<IReadOnlyList<PatientProfileModel>>.Success(
        [
            new PatientProfileModel { Id = ChildId, FirstName = "Lou", LastName = "Kone", Relationship = "child", LegalRepresentative = true, DateOfBirth = new DateOnly(2020, 5, 1) },
            new PatientProfileModel { Id = ParentId, FirstName = "Ama", LastName = "Kone", Relationship = "parent", LegalRepresentative = false },
        ]);
    }

    private static void FillValid(DependentsViewModel vm)
    {
        vm.FirstName = "Lou";
        vm.LastName = "Kone";
        vm.DateOfBirth = new DateTime(2020, 5, 1);
        vm.Relationship = "child";
    }

    private static PatientProfileModel WithGuardians(int count) => new()
    {
        Id = Guid.NewGuid(),
        FirstName = "Lou",
        LastName = "Kone",
        Relationship = "child",
        LegalRepresentative = true,
        DateOfBirth = new DateOnly(2020, 5, 1),
        Gender = "male",
        Guardians = new[]
        {
            new DependentGuardianModel("Awa", "Kone", true, true),
            new DependentGuardianModel("Issa", "Traore", false, false),
        }.Take(count).ToList(),
    };

    [Fact]
    public async Task Given_DependentWithTwoGuardians_When_ShowingGuardianForm_Then_CommandIsNotExecutableAndFormStaysClosed()
    {
        _api.Dependents = ApiResult<IReadOnlyList<PatientProfileModel>>.Success([WithGuardians(2)]);
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();
        var item = vm.Items[0];

        item.GuardianLimitReached.ShouldBeTrue();
        item.CanAddGuardian.ShouldBeFalse();
        vm.ShowGuardianFormCommand.CanExecute(item).ShouldBeFalse();
        vm.ShowGuardianFormCommand.Execute(item);

        vm.IsGuardianFormVisible.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_DependentWithOneGuardian_When_ShowingGuardianForm_Then_FormOpens()
    {
        _api.Dependents = ApiResult<IReadOnlyList<PatientProfileModel>>.Success([WithGuardians(1)]);
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();
        var item = vm.Items[0];

        item.CanAddGuardian.ShouldBeTrue();
        vm.ShowGuardianFormCommand.CanExecute(item).ShouldBeTrue();
        vm.ShowGuardianFormCommand.Execute(item);

        vm.IsGuardianFormVisible.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_Dependent_When_ShowingTheDetail_Then_IdentityRoleAndGuardiansAreExposedAndCloseHidesIt()
    {
        _api.Dependents = ApiResult<IReadOnlyList<PatientProfileModel>>.Success([WithGuardians(2)]);
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();
        vm.IsDetailVisible.ShouldBeFalse();

        vm.ShowDetailCommand.Execute(vm.Items[0]);

        vm.IsDetailVisible.ShouldBeTrue();
        var detail = vm.DetailTarget!;
        detail.DisplayName.ShouldBe("Lou Kone");
        detail.Relationship.ShouldBe("child");
        detail.RoleKey.ShouldBe("dependents.role.legal");
        detail.Profile.DateOfBirth.ShouldBe(new DateOnly(2020, 5, 1));
        detail.Profile.Gender.ShouldBe("male");
        detail.Guardians.Select(g => (g.DisplayName, g.IsSelf, g.RoleKey)).ShouldBe(
            [("Awa Kone", true, "dependents.role.legal"), ("Issa Traore", false, "dependents.role.caregiver")]);

        vm.CloseDetailCommand.Execute(null);

        vm.IsDetailVisible.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoDependent_When_Loading_Then_EmptyState()
    {
        _api.Dependents = ApiResult<IReadOnlyList<PatientProfileModel>>.Success([]);
        var vm = new DependentsViewModel(_api);

        await vm.LoadAsync();

        vm.IsEmpty.ShouldBeTrue();
        vm.IsFormVisible.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_Dependents_When_Loading_Then_ListedWithRelationAndRole()
    {
        var vm = new DependentsViewModel(_api);

        await vm.LoadAsync();

        vm.IsEmpty.ShouldBeFalse();
        vm.Items.Select(i => i.DisplayName).ShouldBe(["Lou Kone", "Ama Kone"]);
        vm.Items.Select(i => i.RoleKey).ShouldBe(["dependents.role.legal", "dependents.role.caregiver"]);
        vm.Items.Select(i => i.CanEdit).ShouldBe([true, false]);
        vm.Items[0].Relationship.ShouldBe("child");
    }

    [Fact]
    public async Task Given_ServerError_When_Loading_Then_ErrorAndNotEmptyState()
    {
        _api.Dependents = ApiResult<IReadOnlyList<PatientProfileModel>>.Failure(FakePatientAccountApi.Problem("common.internal", 500));
        var vm = new DependentsViewModel(_api);

        await vm.LoadAsync();

        vm.ErrorKey.ShouldBe("errors.common.internal");
        vm.IsEmpty.ShouldBeFalse();
    }

    [Fact]
    public void Given_List_When_ShowingAdd_Then_FormHiddenUntilRequested()
    {
        var vm = new DependentsViewModel(_api);
        vm.IsFormVisible.ShouldBeFalse();

        vm.ShowAddCommand.Execute(null);

        vm.IsFormVisible.ShouldBeTrue();
        vm.IsEditing.ShouldBeFalse();
        vm.DateOfBirthSet.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_IncompleteForm_When_Saving_Then_ValidationKeys()
    {
        var vm = new DependentsViewModel(_api);

        (await vm.SaveAsync()).ShouldBeFalse();
        vm.ErrorKey.ShouldBe("validation.name_required");

        vm.FirstName = "Lou";
        vm.LastName = "Kone";
        await vm.SaveAsync();
        vm.ErrorKey.ShouldBe("validation.birthdate_required");

        vm.DateOfBirth = new DateTime(2020, 1, 1);
        await vm.SaveAsync();
        vm.ErrorKey.ShouldBe("validation.relationship_required");
        _api.DependentForm.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ValidForm_When_Adding_Then_SentFormClosedAndListReloaded()
    {
        var vm = new DependentsViewModel(_api);
        vm.ShowAddCommand.Execute(null);
        FillValid(vm);

        (await vm.SaveAsync()).ShouldBeTrue();

        _api.DependentForm.ShouldBe(new DependentForm("Lou", "Kone", new DateOnly(2020, 5, 1), null, "child", true));
        vm.IsFormVisible.ShouldBeFalse();
        vm.SuccessKey.ShouldBe("dependents.added");
        vm.Items.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_GuardianLimit_When_Adding_Then_TranslatedRefusal()
    {
        _api.DependentResult = ApiResult<PatientProfileModel>.Failure(FakePatientAccountApi.Problem("patient.guardian_limit_reached", 409));
        var vm = new DependentsViewModel(_api);
        vm.ShowAddCommand.Execute(null);
        FillValid(vm);

        (await vm.SaveAsync()).ShouldBeFalse();

        vm.ErrorKey.ShouldBe("errors.patient.guardian_limit_reached");
        vm.IsFormVisible.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_LegalRepresentative_When_Editing_Then_FormPrefilledAndUpdateCalled()
    {
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();

        vm.EditCommand.Execute(vm.Items[0]);
        vm.IsEditing.ShouldBeTrue();
        vm.FirstName.ShouldBe("Lou");
        vm.DateOfBirthSet.ShouldBeTrue();
        vm.FirstName = "Louis";
        await vm.SaveAsync();

        _api.UpdatedDependent.ShouldBe(ChildId);
        _api.DependentForm!.FirstName.ShouldBe("Louis");
        vm.SuccessKey.ShouldBe("dependents.updated");
        vm.IsEditing.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_Caregiver_When_Editing_Then_FormStaysHidden()
    {
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();

        vm.EditCommand.Execute(vm.Items[1]);
        vm.ShowGuardianFormCommand.Execute(vm.Items[1]);
        vm.EditCommand.Execute(null);

        vm.IsFormVisible.ShouldBeFalse();
        vm.IsGuardianFormVisible.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_Removal_When_NotConfirmed_Then_NothingSentAndCancelClears()
    {
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();

        vm.RequestRemovalCommand.Execute(vm.Items[0]);
        vm.IsRemovalPending.ShouldBeTrue();
        vm.CancelRemovalCommand.Execute(null);

        vm.IsRemovalPending.ShouldBeFalse();
        _api.RemovedDependent.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ConfirmedRemoval_When_Confirming_Then_LinkRemovedAndListReloaded()
    {
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();
        vm.RequestRemovalCommand.Execute(vm.Items[0]);

        await vm.ConfirmRemovalCommand.ExecuteAsync(null);

        _api.RemovedDependent.ShouldBe(ChildId);
        vm.SuccessKey.ShouldBe("dependents.removed");
        vm.IsRemovalPending.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_LastLegalRepresentative_When_Removing_Then_TranslatedRefusal()
    {
        _api.RemoveResult = ApiResult.Failure(FakePatientAccountApi.Problem("patient.last_legal_representative", 409));
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();
        vm.RequestRemovalCommand.Execute(vm.Items[0]);

        await vm.ConfirmRemovalCommand.ExecuteAsync(null);

        vm.ErrorKey.ShouldBe("errors.patient.last_legal_representative");
        vm.HasSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoPendingRemoval_When_Confirming_Then_Nothing()
    {
        var vm = new DependentsViewModel(_api);

        await vm.ConfirmRemovalCommand.ExecuteAsync(null);

        _api.RemovedDependent.ShouldBeNull();
    }

    [Fact]
    public async Task Given_BadPhone_When_AddingGuardian_Then_PhoneFormatKey()
    {
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();
        vm.ShowGuardianFormCommand.Execute(vm.Items[0]);
        vm.GuardianPhone = "0700000000";

        await vm.SaveGuardianCommand.ExecuteAsync(null);

        vm.ErrorKey.ShouldBe("validation.phone_format");
        _api.Guardian.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ValidPhone_When_AddingGuardian_Then_SentAndFormClosed()
    {
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();
        vm.ShowGuardianFormCommand.Execute(vm.Items[0]);
        vm.GuardianPhone = "+2250700000009";
        vm.GuardianIsLegalRepresentative = false;

        await vm.SaveGuardianCommand.ExecuteAsync(null);

        _api.Guardian.ShouldBe((ChildId, "+2250700000009", false));
        vm.IsGuardianFormVisible.ShouldBeFalse();
        vm.SuccessKey.ShouldBe("dependents.guardian_added");
    }

    [Fact]
    public async Task Given_UnknownNumber_When_AddingGuardian_Then_TranslatedNotFound()
    {
        _api.DependentResult = ApiResult<PatientProfileModel>.Failure(FakePatientAccountApi.Problem("common.route_not_found", 404));
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();
        vm.ShowGuardianFormCommand.Execute(vm.Items[0]);
        vm.GuardianPhone = "+2250700000009";

        await vm.SaveGuardianCommand.ExecuteAsync(null);

        vm.ErrorKey.ShouldBe("errors.common.route_not_found");
        vm.IsGuardianFormVisible.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_OpenForms_When_Cancelling_Then_AllClosed()
    {
        var vm = new DependentsViewModel(_api);
        await vm.LoadAsync();
        vm.ShowAddCommand.Execute(null);
        vm.ShowGuardianFormCommand.Execute(vm.Items[0]);
        vm.RequestRemovalCommand.Execute(vm.Items[0]);

        vm.CancelFormCommand.Execute(null);

        vm.IsFormVisible.ShouldBeFalse();
        vm.IsGuardianFormVisible.ShouldBeFalse();
        vm.IsRemovalPending.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_NoGuardianTarget_When_SavingGuardian_Then_Nothing()
    {
        var vm = new DependentsViewModel(_api);

        await vm.SaveGuardianCommand.ExecuteAsync(null);
        await vm.SaveCommand.ExecuteAsync(null);

        _api.Guardian.ShouldBeNull();
        vm.ErrorKey.ShouldBe("validation.name_required");
        DependentsViewModel.Relationships.ShouldContain("child");
    }

    [Fact]
    public async Task Given_ARequestedDependentICanEdit_When_Loading_Then_TheirFormOpensOnce()
    {
        var vm = new DependentsViewModel(_api) { RequestedDependentId = ChildId };

        await vm.LoadAsync();

        vm.IsFormVisible.ShouldBeTrue();
        vm.IsEditing.ShouldBeTrue();
        vm.FirstName.ShouldBe("Lou");
        vm.RequestedDependentId.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ARequestedDependentICareFor_When_Loading_Then_TheirDetailOnly()
    {
        var vm = new DependentsViewModel(_api) { RequestedDependentId = ParentId };

        await vm.LoadAsync();

        vm.IsFormVisible.ShouldBeFalse();
        vm.DetailTarget.ShouldNotBeNull().Id.ShouldBe(ParentId);
    }
}
