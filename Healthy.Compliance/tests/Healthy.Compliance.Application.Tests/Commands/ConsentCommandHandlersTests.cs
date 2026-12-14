using Healthy.Compliance.Application.Commands.GrantConsent;
using Healthy.Compliance.Application.Commands.RevokeConsent;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.Commands;

public sealed class ConsentCommandHandlersTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Child = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IAccessGuard> _guard = new();
    private readonly Mock<ICurrentUser> _user = new();
    private readonly Mock<IGuardianshipReader> _guardianships = new();
    private readonly Mock<IConsentRepository> _repository = new();
    private readonly Mock<IConsentCatalog> _catalog = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcher = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    public ConsentCommandHandlersTests()
    {
        _user.SetupGet(u => u.PatientId).Returns(Me);
        _guard.Setup(g => g.IsSelfOrGuardianAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => id == Me || id == Child ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope));
        _catalog.Setup(c => c.VersionOf(It.IsAny<string>())).Returns((string k) => k is "terms_of_use" or "data_processing" ? "2026-12" : null);
        _repository.Setup(r => r.GetActiveAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((Consent?)null);
    }

    private GrantConsentCommandHandler Grant() =>
        new(_guard.Object, _user.Object, _guardianships.Object, _repository.Object, _catalog.Object, new FixedTime(Now), _dispatcher.Object, _unitOfWork.Object,
            NullLogger<GrantConsentCommandHandler>.Instance);

    private RevokeConsentCommandHandler Revoke() =>
        new(_guard.Object, _user.Object, _guardianships.Object, _repository.Object, new FixedTime(Now), _dispatcher.Object, _unitOfWork.Object,
            NullLogger<RevokeConsentCommandHandler>.Instance);

    private sealed class FixedTime(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    [Fact]
    public async Task Given_CurrentVersion_When_GrantingForMyself_Then_ConsentRecordedAndEventDispatched()
    {
        var result = await Grant().HandleAsync(new GrantConsentCommand(null, "terms_of_use", "2026-12"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.PatientId.ShouldBe(Me);
        result.Value.GrantedByPatientId.ShouldBe(Me);
        _repository.Verify(r => r.AddAsync(It.Is<Consent>(c => c.PatientId == Me && c.Version == "2026-12"), It.IsAny<CancellationToken>()), Times.Once);
        _dispatcher.Verify(d => d.DispatchAsync(It.IsAny<IEnumerable<Healthy.Shared.Domain.Events.IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("terms_of_use", "2020-01")]
    [InlineData("marketing", "2026-12")]
    public async Task Given_VersionOtherThanInForce_When_Granting_Then_UnknownConsentVersion(string kind, string version)
    {
        var result = await Grant().HandleAsync(new GrantConsentCommand(null, kind, version), CancellationToken.None);

        result.Error.Code.ShouldBe("compliance.unknown_consent_version");
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_LegalRepresentative_When_GrantingForDependent_Then_GrantedByTheRepresentative()
    {
        _guardianships.Setup(g => g.IsLegalRepresentativeAsync(Me, Child, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await Grant().HandleAsync(new GrantConsentCommand(Child, "data_processing", "2026-12"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.PatientId.ShouldBe(Child);
        result.Value.GrantedByPatientId.ShouldBe(Me);
    }

    [Fact]
    public async Task Given_Caregiver_When_GrantingForDependent_Then_ForbiddenRequiresLegalRepresentative()
    {
        _guardianships.Setup(g => g.IsLegalRepresentativeAsync(Me, Child, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await Grant().HandleAsync(new GrantConsentCommand(Child, "data_processing", "2026-12"), CancellationToken.None);

        result.Error.Code.ShouldBe("compliance.consent_requires_legal_representative");
        result.Error.Category.ShouldBe(ErrorCategory.Forbidden);
    }

    [Fact]
    public async Task Given_PatientOutOfScope_When_Granting_Then_NotFound()
    {
        var result = await Grant().HandleAsync(new GrantConsentCommand(Guid.NewGuid(), "data_processing", "2026-12"), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
    }

    [Fact]
    public async Task Given_NoPatientClaim_When_Granting_Then_NotFound()
    {
        _user.SetupGet(u => u.PatientId).Returns((Guid?)null);

        var result = await Grant().HandleAsync(new GrantConsentCommand(null, "data_processing", "2026-12"), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
    }

    [Fact]
    public async Task Given_AlreadyActiveSameVersion_When_Granting_Then_ExistingReturnedWithoutEvent()
    {
        var existing = Consent.Grant(Me, "terms_of_use", "2026-12", Me, Now.AddDays(-1)).Value;
        _repository.Setup(r => r.GetActiveAsync(Me, "terms_of_use", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await Grant().HandleAsync(new GrantConsentCommand(null, "terms_of_use", "2026-12"), CancellationToken.None);

        result.Value.Id.ShouldBe(existing.Id);
        _repository.Verify(r => r.AddAsync(It.IsAny<Consent>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ActiveConsentOfAStaleVersion_When_Granting_Then_StaleOneRevokedAndReplaced()
    {
        var stale = Consent.Grant(Me, "terms_of_use", "2025-01", Me, Now.AddYears(-1)).Value;
        _repository.Setup(r => r.GetActiveAsync(Me, "terms_of_use", It.IsAny<CancellationToken>())).ReturnsAsync(stale);

        var result = await Grant().HandleAsync(new GrantConsentCommand(null, "terms_of_use", "2026-12"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        stale.IsActive.ShouldBeFalse();
        _dispatcher.Verify(d => d.DispatchAsync(It.IsAny<IEnumerable<Healthy.Shared.Domain.Events.IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Given_MyActiveConsent_When_Revoking_Then_RevokedAndKept()
    {
        var consent = Consent.Grant(Me, "terms_of_use", "2026-12", Me, Now.AddDays(-1)).Value;
        _repository.Setup(r => r.GetByIdAsync(consent.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(consent));

        var result = await Revoke().HandleAsync(new RevokeConsentCommand(consent.Id), CancellationToken.None);

        result.Value.RevokedAt.ShouldBe(Now);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_UnknownConsent_When_Revoking_Then_NotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure<Consent>(Error.NotFound("Consent", Guid.NewGuid())));

        var result = await Revoke().HandleAsync(new RevokeConsentCommand(Guid.NewGuid()), CancellationToken.None);

        result.Error.ShouldBe(AccessGuardErrors.OutOfScope);
    }

    [Fact]
    public async Task Given_CaregiverOfTheDependent_When_Revoking_Then_Forbidden()
    {
        var consent = Consent.Grant(Child, "terms_of_use", "2026-12", Guid.NewGuid(), Now.AddDays(-1)).Value;
        _repository.Setup(r => r.GetByIdAsync(consent.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(consent));
        _guardianships.Setup(g => g.IsLegalRepresentativeAsync(Me, Child, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await Revoke().HandleAsync(new RevokeConsentCommand(consent.Id), CancellationToken.None);

        result.Error.Code.ShouldBe("compliance.consent_requires_legal_representative");
        consent.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_LegalRepresentative_When_RevokingDependentConsent_Then_Revoked()
    {
        var consent = Consent.Grant(Child, "terms_of_use", "2026-12", Me, Now.AddDays(-1)).Value;
        _repository.Setup(r => r.GetByIdAsync(consent.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(consent));
        _guardianships.Setup(g => g.IsLegalRepresentativeAsync(Me, Child, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await Revoke().HandleAsync(new RevokeConsentCommand(consent.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        consent.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_AlreadyRevoked_When_Revoking_Then_SuccessWithoutNewEvent()
    {
        var consent = Consent.Grant(Me, "terms_of_use", "2026-12", Me, Now.AddDays(-2)).Value;
        consent.Revoke(Now.AddDays(-1));
        _repository.Setup(r => r.GetByIdAsync(consent.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(consent));

        var result = await Revoke().HandleAsync(new RevokeConsentCommand(consent.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
