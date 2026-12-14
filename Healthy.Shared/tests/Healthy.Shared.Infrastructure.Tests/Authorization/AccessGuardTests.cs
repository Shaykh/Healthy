using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Authorization;

/// <summary>D9 (CT-11-012) : <c>IAccessGuard</c> : conditions <c>self</c>, <c>self-or-guardian</c> et <c>active-establishment</c> ; l'échec est une erreur <c>NotFound</c> (le handler répond 404).</summary>
public sealed class AccessGuardTests
{
    private static readonly Guid PatientId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    private static readonly Guid OtherPatientId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");
    private static readonly Guid ProfessionalId = Guid.Parse("cccccccc-0000-0000-0000-000000000001");
    private static readonly Guid EstablishmentA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid EstablishmentB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static AccessGuard Build(
        Guid? patientId = null,
        Guid? professionalId = null,
        Guid? activeEstablishment = null,
        bool authenticated = true,
        IGuardianshipReader? reader = null)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.IsAuthenticated).Returns(authenticated);
        user.SetupGet(u => u.PatientId).Returns(patientId);
        user.SetupGet(u => u.ProfessionalId).Returns(professionalId);
        var context = new Mock<IEstablishmentContext>();
        context.SetupGet(c => c.EstablishmentId).Returns(activeEstablishment);
        return new AccessGuard(user.Object, context.Object, reader ?? new NoGuardianshipReader());
    }

    private static void ShouldBeOutOfScope(Result result)
    {
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        result.Error.Code.ShouldBe(AccessGuardErrors.OutOfScope.Code);
    }

    [Fact]
    public void Given_OwnPatientId_When_IsSelf_Then_Success() =>
        Build(patientId: PatientId).IsSelf(PatientId).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Given_AnotherPatientId_When_IsSelf_Then_OutOfScope() =>
        ShouldBeOutOfScope(Build(patientId: PatientId).IsSelf(OtherPatientId));

    [Fact]
    public void Given_NoPatientClaim_When_IsSelf_Then_OutOfScope() =>
        ShouldBeOutOfScope(Build(patientId: null).IsSelf(PatientId));

    [Fact]
    public void Given_NoPatientClaimAndEmptyGuid_When_IsSelf_Then_OutOfScope() =>
        ShouldBeOutOfScope(Build(patientId: null).IsSelf(Guid.Empty));

    [Fact]
    public void Given_OwnProfessionalId_When_IsSelfProfessional_Then_Success() =>
        Build(professionalId: ProfessionalId).IsSelfProfessional(ProfessionalId).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Given_AnotherProfessionalIdOrNoClaim_When_IsSelfProfessional_Then_OutOfScope()
    {
        ShouldBeOutOfScope(Build(professionalId: ProfessionalId).IsSelfProfessional(Guid.NewGuid()));
        ShouldBeOutOfScope(Build(professionalId: null).IsSelfProfessional(ProfessionalId));
    }

    [Fact]
    public async Task Given_OwnPatientId_When_IsSelfOrGuardian_Then_SuccessWithoutAskingTheReader()
    {
        var reader = new Mock<IGuardianshipReader>(MockBehavior.Strict);

        (await Build(patientId: PatientId, reader: reader.Object).IsSelfOrGuardianAsync(PatientId)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_NoDelegationKnown_When_IsSelfOrGuardianOnAnotherPatient_Then_OutOfScope()
    {
        // Implémentation par défaut (jusqu'à l'itération 13) : aucune délégation connue.
        ShouldBeOutOfScope(await Build(patientId: PatientId).IsSelfOrGuardianAsync(OtherPatientId));
    }

    [Fact]
    public async Task Given_GuardianDelegation_When_IsSelfOrGuardianOnTheDependent_Then_Success()
    {
        var reader = new Mock<IGuardianshipReader>();
        reader.Setup(r => r.IsGuardianAsync(PatientId, OtherPatientId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        (await Build(patientId: PatientId, reader: reader.Object).IsSelfOrGuardianAsync(OtherPatientId)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_DelegationOfAnotherPatient_When_IsSelfOrGuardian_Then_OutOfScope()
    {
        var reader = new Mock<IGuardianshipReader>();
        reader.Setup(r => r.IsGuardianAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        ShouldBeOutOfScope(await Build(patientId: PatientId, reader: reader.Object).IsSelfOrGuardianAsync(OtherPatientId));
    }

    [Fact]
    public async Task Given_NoPatientClaim_When_IsSelfOrGuardian_Then_OutOfScopeWithoutAskingTheReader()
    {
        var reader = new Mock<IGuardianshipReader>(MockBehavior.Strict);

        ShouldBeOutOfScope(await Build(patientId: null, reader: reader.Object).IsSelfOrGuardianAsync(PatientId));
    }

    [Fact]
    public void Given_ResourceOfTheActiveEstablishment_When_IsActiveEstablishment_Then_Success() =>
        Build(activeEstablishment: EstablishmentA).IsActiveEstablishment(EstablishmentA).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Given_ResourceOfAnotherEstablishment_When_IsActiveEstablishment_Then_OutOfScope() =>
        ShouldBeOutOfScope(Build(activeEstablishment: EstablishmentA).IsActiveEstablishment(EstablishmentB));

    [Fact]
    public void Given_NoActiveEstablishment_When_IsActiveEstablishment_Then_OutOfScope() =>
        ShouldBeOutOfScope(Build(activeEstablishment: null).IsActiveEstablishment(EstablishmentA));

    [Fact]
    public void Given_AnonymousUser_When_AnyCondition_Then_OutOfScope()
    {
        var guard = Build(patientId: PatientId, professionalId: ProfessionalId, activeEstablishment: EstablishmentA, authenticated: false);

        ShouldBeOutOfScope(guard.IsSelf(PatientId));
        ShouldBeOutOfScope(guard.IsSelfProfessional(ProfessionalId));
        ShouldBeOutOfScope(guard.IsActiveEstablishment(EstablishmentA));
    }

    [Fact]
    public async Task Given_NoGuardianshipReader_When_AskingLegalRepresentative_Then_False() =>
        (await new NoGuardianshipReader().IsLegalRepresentativeAsync(PatientId, OtherPatientId)).ShouldBeFalse();

    [Fact]
    public async Task Given_NoGuardianshipReader_When_Asking_Then_NoDelegation() =>
        (await new NoGuardianshipReader().IsGuardianAsync(PatientId, OtherPatientId)).ShouldBeFalse();

    private static AccessGuard BuildWithRoles(Guid? professionalId, params string[] activeRoles)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.IsAuthenticated).Returns(true);
        user.SetupGet(u => u.ProfessionalId).Returns(professionalId);
        user.SetupGet(u => u.ActiveEstablishmentRoles).Returns(activeRoles.ToHashSet());
        var context = new Mock<IEstablishmentContext>();
        context.SetupGet(c => c.EstablishmentId).Returns(EstablishmentA);
        return new AccessGuard(user.Object, context.Object, new NoGuardianshipReader());
    }

    [Fact]
    public void Given_EstablishmentAdmin_When_IsOwnAgendaOfAnotherProfessional_Then_Success() =>
        BuildWithRoles(ProfessionalId, "establishment_admin").IsOwnAgenda(Guid.NewGuid()).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Given_PractitionerOnHisOwnAgenda_When_IsOwnAgenda_Then_Success() =>
        BuildWithRoles(ProfessionalId, "practitioner").IsOwnAgenda(ProfessionalId).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Given_PractitionerOnAnotherAgenda_When_IsOwnAgenda_Then_OutOfScope() =>
        ShouldBeOutOfScope(BuildWithRoles(ProfessionalId, "practitioner").IsOwnAgenda(Guid.NewGuid()));

    [Fact]
    public void Given_SecretaryOnHerOwnProfessionalId_When_IsOwnAgenda_Then_OutOfScope() =>
        ShouldBeOutOfScope(BuildWithRoles(ProfessionalId, "secretary").IsOwnAgenda(ProfessionalId));

    [Fact]
    public void Given_NoActiveEstablishmentRole_When_IsOwnAgenda_Then_OutOfScope() =>
        ShouldBeOutOfScope(BuildWithRoles(ProfessionalId).IsOwnAgenda(ProfessionalId));

    [Fact]
    public void Given_AnonymousUser_When_IsOwnAgenda_Then_OutOfScope() =>
        ShouldBeOutOfScope(Build(authenticated: false, professionalId: ProfessionalId).IsOwnAgenda(ProfessionalId));
}
