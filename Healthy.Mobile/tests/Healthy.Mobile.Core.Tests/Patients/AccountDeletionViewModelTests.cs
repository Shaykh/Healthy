using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Patients;

public class AccountDeletionViewModelTests
{
    private readonly FakePatientAccountApi _api = new();
    private readonly FakeAuthenticationService _auth = new();
    private readonly InMemoryTokenStore _store = new() { Session = new StoredSession("r", DateTimeOffset.UtcNow) };

    private AccountDeletionViewModel Create() => new(_api, new SessionService(_auth, _store, new FakeDeviceUnlock()));

    [Fact]
    public async Task Given_NoConfirmation_When_Confirming_Then_NothingSent()
    {
        var vm = Create();

        (await vm.ConfirmAsync()).ShouldBeFalse();

        _api.DeletionCalls.ShouldBe(0);
        vm.IsIdle.ShouldBeTrue();
    }

    [Fact]
    public void Given_Idle_When_AskingThenCancelling_Then_ConfirmationShownThenHidden()
    {
        var vm = Create();

        vm.AskConfirmationCommand.Execute(null);
        vm.IsConfirming.ShouldBeTrue();
        vm.IsIdle.ShouldBeFalse();
        vm.CancelCommand.Execute(null);

        vm.IsConfirming.ShouldBeFalse();
        vm.IsIdle.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_Confirmation_When_Confirming_Then_EffectiveDateShownAndLocalSessionClosed()
    {
        var effective = new DateTimeOffset(2027, 1, 13, 0, 0, 0, TimeSpan.Zero);
        _api.Deletion = ApiResult<DeletionRequestModel>.Success(new DeletionRequestModel(null, effective));
        var vm = Create();
        vm.AskConfirmationCommand.Execute(null);

        await vm.ConfirmCommand.ExecuteAsync(null);

        vm.IsDone.ShouldBeTrue();
        vm.IsRequested.ShouldBeTrue();
        vm.EffectiveAt.ShouldBe(effective);
        vm.SuccessKey.ShouldBe("deletion.requested");
        _store.Session.ShouldBeNull();
        _auth.SignedOut.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_SoleLegalRepresentative_When_Confirming_Then_MotivatedRefusalAndSessionKept()
    {
        _api.Deletion = ApiResult<DeletionRequestModel>.Failure(FakePatientAccountApi.Problem("patient.deletion_blocked_by_dependent", 409));
        var vm = Create();
        vm.AskConfirmationCommand.Execute(null);

        await vm.ConfirmCommand.ExecuteAsync(null);

        vm.ErrorKey.ShouldBe("errors.patient.deletion_blocked_by_dependent");
        vm.IsDone.ShouldBeFalse();
        vm.IsConfirming.ShouldBeFalse();
        _store.Session.ShouldNotBeNull();
    }

    [Fact]
    public async Task Given_AlreadyRequested_When_Confirming_Then_TranslatedRefusal()
    {
        _api.Deletion = ApiResult<DeletionRequestModel>.Failure(FakePatientAccountApi.Problem("patient.deletion_already_requested", 409));
        var vm = Create();
        vm.AskConfirmationCommand.Execute(null);

        await vm.ConfirmCommand.ExecuteAsync(null);

        vm.ErrorKey.ShouldBe("errors.patient.deletion_already_requested");
    }
}
