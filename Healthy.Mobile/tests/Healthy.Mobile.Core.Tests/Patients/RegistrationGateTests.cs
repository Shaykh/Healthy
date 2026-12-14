using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Tests.Authentication;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Patients;

public class RegistrationGateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private readonly FakePatientAccountApi _api = new();

    private static ApiResult<ConsentsModel> History(params (string Kind, bool Revoked)[] items) =>
        ApiResult<ConsentsModel>.Success(new ConsentsModel(
            null,
            false,
            [.. items.Select(i => new ConsentModel(Guid.NewGuid(), i.Kind, "2026-12", Now, i.Revoked ? Now : null))]));

    [Fact]
    public async Task Given_ProfileMissing_When_Evaluating_Then_NeedsProfile()
    {
        _api.Profile = ApiResult<PatientProfileModel>.Failure(FakePatientAccountApi.Problem("patient.not_found", 404));

        (await new RegistrationGate(_api).EvaluateAsync()).ShouldBe(RegistrationStage.NeedsProfile);
    }

    [Fact]
    public async Task Given_ProfileButNoConsentEver_When_Evaluating_Then_NeedsConsents()
    {
        _api.Consents = History();

        (await new RegistrationGate(_api).EvaluateAsync()).ShouldBe(RegistrationStage.NeedsConsents);
    }

    [Fact]
    public async Task Given_OtherKindsOnly_When_Evaluating_Then_NeedsConsents()
    {
        _api.Consents = History(("research", false));

        (await new RegistrationGate(_api).EvaluateAsync()).ShouldBe(RegistrationStage.NeedsConsents);
    }

    [Fact]
    public async Task Given_ConsentsGranted_When_Evaluating_Then_Complete()
    {
        _api.Consents = History(("terms_of_use", false), ("data_processing", false));

        (await new RegistrationGate(_api).EvaluateAsync()).ShouldBe(RegistrationStage.Complete);
    }

    [Fact]
    public async Task Given_ConsentsRevokedAfterRegistration_When_Evaluating_Then_CompleteAndNoRedirect()
    {
        _api.Consents = History(("terms_of_use", true), ("data_processing", true));

        (await new RegistrationGate(_api).EvaluateAsync()).ShouldBe(RegistrationStage.Complete);
    }

    [Fact]
    public async Task Given_ServerError_When_Evaluating_Then_UnknownAndNoRedirect()
    {
        _api.Consents = ApiResult<ConsentsModel>.Failure(FakePatientAccountApi.Problem("x", 500));

        (await new RegistrationGate(_api).EvaluateAsync()).ShouldBe(RegistrationStage.Unknown);
    }

    [Fact]
    public async Task Given_ConsentsStageResumed_When_Onboarding_Then_StartsAtConsentsWithTexts()
    {
        var clock = new FixedTimeProvider(Now);
        var waiter = new PatientIdClaimWaiter(new NoSource(), clock, (_, _) => Task.CompletedTask);
        var vm = new OnboardingViewModel(new ProfileViewModel(_api, new InMemoryBannerStore()), new ConsentsViewModel(_api), waiter);

        await vm.ResumeAtConsentsAsync();

        vm.Step.ShouldBe(OnboardingStep.Consents);
        vm.Consents.Requirements.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ProfileServerError_When_Evaluating_Then_UnknownAndNoRedirect()
    {
        _api.Profile = ApiResult<PatientProfileModel>.Failure(FakePatientAccountApi.Problem("x", 500));

        (await new RegistrationGate(_api).EvaluateAsync()).ShouldBe(RegistrationStage.Unknown);
    }

    [Fact]
    public async Task Given_RequirementsUnavailable_When_ResumingAtConsents_Then_ErrorAndStepUnchanged()
    {
        _api.Requirements = ApiResult<IReadOnlyList<ConsentRequirementModel>>.Failure(FakePatientAccountApi.Problem("gateway.upstream_unavailable", 502));
        var clock = new FixedTimeProvider(Now);
        var waiter = new PatientIdClaimWaiter(new NoSource(), clock, (_, _) => Task.CompletedTask);
        var vm = new OnboardingViewModel(new ProfileViewModel(_api, new InMemoryBannerStore()), new ConsentsViewModel(_api), waiter);

        await vm.ResumeAtConsentsAsync();

        vm.Step.ShouldNotBe(OnboardingStep.Consents);
        vm.ErrorKey.ShouldNotBeNull();
        vm.IsBusy.ShouldBeFalse();
    }

    private sealed class NoSource : IAccessTokenSource
    {
        public string? AccessToken => null;

        public DateTimeOffset? AccessTokenExpiresAt => null;

        public Task<bool> RefreshAccessTokenAsync(string? staleAccessToken, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }
}
