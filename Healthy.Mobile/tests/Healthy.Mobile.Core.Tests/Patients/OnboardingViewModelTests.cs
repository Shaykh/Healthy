using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Patients;

public class OnboardingViewModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private sealed class Source : IAccessTokenSource
    {
        private readonly FixedTimeProvider _clock;

        public Source(FixedTimeProvider clock, int refreshesBeforeClaim)
        {
            _clock = clock;
            RefreshesBeforeClaim = refreshesBeforeClaim;
        }

        public int RefreshesBeforeClaim { get; }

        public int Refreshes { get; private set; }

        public string? AccessToken { get; private set; } = JwtClaimsTests.Token("{\"sub\":\"x\"}");

        public DateTimeOffset? AccessTokenExpiresAt => null;

        public Task<bool> RefreshAccessTokenAsync(string? staleAccessToken, CancellationToken cancellationToken = default)
        {
            Refreshes++;
            AccessToken = JwtClaimsTests.Token(Refreshes > RefreshesBeforeClaim ? "{\"patient_id\":\"p\"}" : "{\"sub\":\"x\"}");
            return Task.FromResult(true);
        }
    }

    private readonly FakePatientAccountApi _api = new();
    private readonly FixedTimeProvider _clock = new(Now);

    private (OnboardingViewModel Vm, Source Source) Create(int refreshesBeforeClaim)
    {
        var source = new Source(_clock, refreshesBeforeClaim);
        var waiter = new PatientIdClaimWaiter(source, _clock, (delay, _) =>
        {
            _clock.Advance(delay);
            return Task.CompletedTask;
        });
        var profile = new ProfileViewModel(_api, new InMemoryBannerStore())
        {
            FirstName = "Awa",
            LastName = "Kone",
            DateOfBirth = new DateTime(1990, 1, 1),
            Gender = "female",
        };
        return (new OnboardingViewModel(profile, new ConsentsViewModel(_api), waiter), source);
    }

    [Fact]
    public async Task Given_ProfileSaved_When_ClaimArrivesAfterRefreshes_Then_MovesToConsentsWithTexts()
    {
        var (vm, source) = Create(refreshesBeforeClaim: 2);

        await vm.SubmitProfileAsync();

        vm.Step.ShouldBe(OnboardingStep.Consents);
        vm.IsConsentsStep.ShouldBeTrue();
        vm.IsProfileStep.ShouldBeFalse();
        source.Refreshes.ShouldBe(3);
        vm.Consents.Requirements.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ClaimNeverArrives_When_Submitting_Then_TimeoutAfter30SecondsAndRetryDoesNotRecreateTheProfile()
    {
        var (vm, source) = Create(refreshesBeforeClaim: int.MaxValue);

        await vm.SubmitProfileAsync();

        vm.Step.ShouldBe(OnboardingStep.Profile);
        vm.ErrorKey.ShouldBe("onboarding.token_timeout");
        (_clock.GetUtcNow() - Now).ShouldBeLessThanOrEqualTo(PatientIdClaimWaiter.Timeout);
        source.Refreshes.ShouldBeGreaterThan(5);
        _api.SavedForm.ShouldNotBeNull();

        _api.SavedForm = null;
        await vm.SubmitProfileAsync();
        _api.SavedForm.ShouldBeNull();
    }

    [Fact]
    public async Task Given_Underage_When_Submitting_Then_StaysOnProfileWithMessage()
    {
        _api.SaveResult = ApiResult<PatientProfileModel>.Failure(FakePatientAccountApi.Problem("patient.underage"));
        var (vm, source) = Create(0);

        await vm.SubmitProfileAsync();

        vm.Step.ShouldBe(OnboardingStep.Profile);
        vm.ErrorKey.ShouldBe("errors.patient.underage");
        source.Refreshes.ShouldBe(0);
    }

    [Fact]
    public async Task Given_RequirementsUnavailable_When_Submitting_Then_StaysOnProfileWithError()
    {
        _api.Requirements = ApiResult<IReadOnlyList<ConsentRequirementModel>>.Failure(FakePatientAccountApi.Problem("gateway.upstream_unavailable", 502));
        var (vm, _) = Create(0);

        await vm.SubmitProfileAsync();

        vm.Step.ShouldBe(OnboardingStep.Profile);
        vm.ErrorKey.ShouldBe("errors.gateway.upstream_unavailable");
    }

    [Fact]
    public async Task Given_ConsentsStep_When_BothAccepted_Then_RegistrationDone()
    {
        var (vm, _) = Create(0);
        await vm.SubmitProfileAsync();
        foreach (var requirement in vm.Consents.Requirements)
        {
            requirement.IsAccepted = true;
        }

        await vm.SubmitConsentsAsync();

        vm.IsDone.ShouldBeTrue();
        _api.Granted.Select(g => g.Kind).ShouldBe(["terms_of_use", "data_processing"]);
    }

    [Fact]
    public async Task Given_ConsentsStep_When_NothingChecked_Then_StaysWithRefusal()
    {
        var (vm, _) = Create(0);
        await vm.SubmitProfileAsync();

        await vm.SubmitConsentsAsync();

        vm.Step.ShouldBe(OnboardingStep.Consents);
        vm.ErrorKey.ShouldBe("consents.accept_required");
    }

    [Fact]
    public async Task Given_Commands_When_Executed_Then_RunTheSteps()
    {
        var (vm, _) = Create(0);

        await vm.SubmitProfileCommand.ExecuteAsync(null);
        foreach (var requirement in vm.Consents.Requirements)
        {
            requirement.IsAccepted = true;
        }

        await vm.SubmitConsentsCommand.ExecuteAsync(null);

        vm.IsDone.ShouldBeTrue();
    }
}
