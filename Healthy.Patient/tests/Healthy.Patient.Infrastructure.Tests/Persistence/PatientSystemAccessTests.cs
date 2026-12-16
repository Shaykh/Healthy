using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Infrastructure.Persistence;
using Shouldly;

namespace Healthy.Patient.Infrastructure.Tests.Persistence;

/// <summary>La portée système d'accès à <c>Patients</c> n'est jamais active par défaut, s'imbrique, se referme et reste isolée par flux d'exécution.</summary>
public sealed class PatientSystemAccessTests
{
    [Fact]
    public void Given_NewAccess_When_Reading_Then_NoScopeIsActiveByDefault()
    {
        var sut = new PatientSystemAccess();

        sut.IsActive.ShouldBeFalse();
        sut.Reason.ShouldBeNull();
    }

    [Fact]
    public void Given_OpenScope_When_Disposed_Then_ItIsClosedAndDisposingTwiceIsHarmless()
    {
        var sut = new PatientSystemAccess();

        var scope = sut.Begin(PatientSystemReason.SupportPhoneChange);
        sut.IsActive.ShouldBeTrue();
        sut.Reason.ShouldBe(PatientSystemReason.SupportPhoneChange);

        scope.Dispose();
        scope.Dispose();
        sut.IsActive.ShouldBeFalse();
    }

    [Fact]
    public void Given_NestedScopes_When_InnerIsDisposed_Then_TheOuterReasonIsRestored()
    {
        var sut = new PatientSystemAccess();

        using (sut.Begin(PatientSystemReason.AccountDeletionTask))
        {
            using (sut.Begin(PatientSystemReason.IdentitySynchronisation))
                sut.Reason.ShouldBe(PatientSystemReason.IdentitySynchronisation);

            sut.Reason.ShouldBe(PatientSystemReason.AccountDeletionTask);
        }

        sut.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_OpenScope_When_AnotherFlowRuns_Then_ItDoesNotSeeTheScope()
    {
        var sut = new PatientSystemAccess();

        using (sut.Begin(PatientSystemReason.LegacyStaffRoutes))
        {
            var other = await Task.Run(() => { sut.Begin(PatientSystemReason.SupportPhoneChange); return sut.Reason; });
            other.ShouldBe(PatientSystemReason.SupportPhoneChange);
            sut.Reason.ShouldBe(PatientSystemReason.LegacyStaffRoutes);
        }

        await Task.Run(() => sut.IsActive.ShouldBeFalse());
    }
}
