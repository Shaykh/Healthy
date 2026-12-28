using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

public class AccountViewModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private sealed class FakeHealth : IGatewayHealthChecker
    {
        public bool Result { get; set; } = true;

        public int Calls { get; private set; }

        public Task<bool> CheckAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Result);
        }
    }

    private readonly FixedTimeProvider _clock = new(Now);
    private readonly InMemoryTokenStore _store = new();
    private readonly FakeAuthenticationService _auth = new();
    private readonly FakeDeviceUnlock _unlock = new();
    private readonly FakeHealth _health = new();

    private AccountViewModel CreateViewModel() => new(new SessionService(_auth, _store, _unlock, _clock), _health);

    [Fact]
    public async Task Given_NoSession_When_Initialized_Then_SignedOutWithoutMessage()
    {
        var viewModel = CreateViewModel();

        await viewModel.InitializeAsync();

        viewModel.State.ShouldBe(AccountState.SignedOut);
        viewModel.Message.ShouldBe(AccountMessage.None);
    }

    [Fact]
    public async Task Given_ExpiredSession_When_Initialized_Then_SignedOutWithSessionExpiredMessage()
    {
        _store.Session = new StoredSession("old", Now.AddDays(-120));
        var viewModel = CreateViewModel();

        await viewModel.InitializeAsync();

        viewModel.State.ShouldBe(AccountState.SignedOut);
        viewModel.Message.ShouldBe(AccountMessage.SessionExpired);
    }

    [Fact]
    public async Task Given_RecentSession_When_Initialized_Then_LockedAndNothingContactedYet()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-10));
        var viewModel = CreateViewModel();

        await viewModel.InitializeAsync();

        viewModel.State.ShouldBe(AccountState.Locked);
        _unlock.Calls.ShouldBe(0);
        _health.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_SignedOut_When_SigningIn_Then_SignedInAndGatewayHealthChecked()
    {
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        await viewModel.SignInCommand.ExecuteAsync(null);

        viewModel.State.ShouldBe(AccountState.SignedIn);
        viewModel.GatewayReachable.ShouldBe(true);
        _health.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Given_GatewayDown_When_SigningIn_Then_SignedInButGatewayNotReachable()
    {
        _health.Result = false;
        var viewModel = CreateViewModel();

        await viewModel.SignInCommand.ExecuteAsync(null);

        viewModel.State.ShouldBe(AccountState.SignedIn);
        viewModel.GatewayReachable.ShouldBe(false);
    }

    [Theory]
    [InlineData(SignInStatus.Cancelled, AccountMessage.None)]
    [InlineData(SignInStatus.Failed, AccountMessage.SignInFailed)]
    public async Task Given_CancelledOrFailedSignIn_When_SigningIn_Then_StaysSignedOut(SignInStatus status, AccountMessage expected)
    {
        _auth.NextSignIn = new SignInResult(status);
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        await viewModel.SignInCommand.ExecuteAsync(null);

        viewModel.State.ShouldBe(AccountState.SignedOut);
        viewModel.Message.ShouldBe(expected);
        _health.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_Locked_When_Unlocking_Then_SignedInWithoutOtp()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-10));
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        await viewModel.UnlockCommand.ExecuteAsync(null);

        viewModel.State.ShouldBe(AccountState.SignedIn);
        _auth.SignInCalls.ShouldBe(0);
        _health.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Given_Locked_When_DeviceUnlockDenied_Then_StaysLockedWithMessage()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-10));
        _unlock.Next = UnlockOutcome.Denied;
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        await viewModel.UnlockCommand.ExecuteAsync(null);

        viewModel.State.ShouldBe(AccountState.Locked);
        viewModel.Message.ShouldBe(AccountMessage.UnlockDenied);
    }

    [Fact]
    public async Task Given_Locked_When_NoDeviceLock_Then_MessageAskingForAScreenLock()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-10));
        _unlock.Next = UnlockOutcome.NotAvailable;
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        await viewModel.UnlockCommand.ExecuteAsync(null);

        viewModel.State.ShouldBe(AccountState.Locked);
        viewModel.Message.ShouldBe(AccountMessage.NoDeviceLock);
    }

    [Fact]
    public async Task Given_Locked_When_SessionRevoked_Then_SignedOutAndOtpRequired()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-10));
        _auth.NextRefresh = new RefreshResult(RefreshStatus.Refused);
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        await viewModel.UnlockCommand.ExecuteAsync(null);

        viewModel.State.ShouldBe(AccountState.SignedOut);
        viewModel.Message.ShouldBe(AccountMessage.SessionExpired);
        _store.Session.ShouldBeNull();
    }

    [Fact]
    public async Task Given_Locked_When_NetworkUnavailable_Then_StaysLockedWithMessage()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-10));
        _auth.NextRefresh = new RefreshResult(RefreshStatus.Unavailable);
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        await viewModel.UnlockCommand.ExecuteAsync(null);

        viewModel.State.ShouldBe(AccountState.Locked);
        viewModel.Message.ShouldBe(AccountMessage.Unavailable);
    }

    [Fact]
    public async Task Given_SignedIn_When_SigningOut_Then_SignedOutAndStoreCleared()
    {
        var viewModel = CreateViewModel();
        await viewModel.SignInCommand.ExecuteAsync(null);

        await viewModel.SignOutCommand.ExecuteAsync(null);

        viewModel.State.ShouldBe(AccountState.SignedOut);
        _store.Session.ShouldBeNull();
        _auth.SignedOut.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_StateChanges_When_Observed_Then_VisibilityFlagsAndMessageKeysFollow()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-10));
        _unlock.Next = UnlockOutcome.Denied;
        var viewModel = CreateViewModel();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await viewModel.InitializeAsync();
        viewModel.IsLocked.ShouldBeTrue();
        viewModel.IsSignedOut.ShouldBeFalse();
        viewModel.HasMessage.ShouldBeFalse();
        viewModel.GatewayStatusKey.ShouldBe("account.gateway.pending");

        await viewModel.UnlockCommand.ExecuteAsync(null);
        viewModel.HasMessage.ShouldBeTrue();
        viewModel.MessageKey.ShouldBe("account.message.unlock_denied");
        changed.ShouldContain(nameof(AccountViewModel.IsLocked));
        changed.ShouldContain(nameof(AccountViewModel.MessageKey));

        _unlock.Next = UnlockOutcome.Succeeded;
        await viewModel.UnlockCommand.ExecuteAsync(null);
        viewModel.IsSignedIn.ShouldBeTrue();
        viewModel.GatewayStatusKey.ShouldBe("account.gateway.ok");
        _health.Result = false;
        await viewModel.SignOutCommand.ExecuteAsync(null);
        viewModel.IsSignedOut.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_SignedIn_When_InitializedAgainAfterAShellRebuild_Then_StaysSignedIn()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-10));
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();
        await viewModel.UnlockCommand.ExecuteAsync(null);

        await viewModel.InitializeAsync();

        viewModel.State.ShouldBe(AccountState.SignedIn);
    }


    [Theory]
    [InlineData(AccountMessage.None, "")]
    [InlineData(AccountMessage.SessionExpired, "account.message.session_expired")]
    [InlineData(AccountMessage.SignInFailed, "account.message.signin_failed")]
    [InlineData(AccountMessage.UnlockDenied, "account.message.unlock_denied")]
    [InlineData(AccountMessage.NoDeviceLock, "account.message.no_device_lock")]
    [InlineData(AccountMessage.Unavailable, "account.message.unavailable")]
    public void Given_Message_When_ReadingMessageKey_Then_ResourceKeyMatches(AccountMessage message, string expectedKey)
    {
        var viewModel = CreateViewModel();

        viewModel.Message = message;

        viewModel.MessageKey.ShouldBe(expectedKey);
        viewModel.HasMessage.ShouldBe(message != AccountMessage.None);
    }

    [Theory]
    [InlineData(true, "account.gateway.ok")]
    [InlineData(false, "account.gateway.ko")]
    [InlineData(null, "account.gateway.pending")]
    public void Given_GatewayState_When_ReadingStatusKey_Then_ResourceKeyMatches(bool? reachable, string expectedKey)
    {
        var viewModel = CreateViewModel();

        viewModel.GatewayReachable = reachable;

        viewModel.GatewayStatusKey.ShouldBe(expectedKey);
    }
    [Fact]
    public async Task Given_AnUnlockedDeviceWithoutNetwork_When_Unlocking_Then_TheCachedAppointmentsAreReachableUntilSignOut()
    {
        var authentication = new FakeAuthenticationService { NextRefresh = new RefreshResult(RefreshStatus.Unavailable) };
        var store = new InMemoryTokenStore { Session = new StoredSession("refresh", DateTimeOffset.UtcNow) };
        var model = new AccountViewModel(new SessionService(authentication, store, new FakeDeviceUnlock()), new ReachableGateway());
        await model.InitializeAsync();

        model.CanViewOffline.ShouldBeFalse();
        await model.UnlockCommand.ExecuteAsync(null);

        model.CanViewOffline.ShouldBeTrue();
        authentication.NextSignIn = new SignInResult(SignInStatus.Succeeded, new AuthTokens("access", "refresh"));
        await model.SignInCommand.ExecuteAsync(null);
        model.CanViewOffline.ShouldBeFalse("the account menu already offers the appointments");
        await model.SignOutCommand.ExecuteAsync(null);
        model.CanViewOffline.ShouldBeFalse();
    }

    private sealed class ReachableGateway : Healthy.Mobile.Core.Api.IGatewayHealthChecker
    {
        public Task<bool> CheckAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

}
