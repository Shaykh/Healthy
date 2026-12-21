using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Commands.AddDependent;
using Healthy.Patient.Application.Commands.AddDependentGuardian;
using Healthy.Patient.Application.Commands.RemoveDependent;
using Healthy.Patient.Application.Commands.UpdateDependent;
using Healthy.Patient.Application.Commands.UpdateMyPatientProfile;
using Healthy.Patient.Application.Queries.GetMyPatientProfile;
using Healthy.Patient.Application.Queries.ListMyDependents;
using Healthy.Shared.IntegrationEvents.Patient;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Accounts;

/// <summary>Profil, couvertures et personnes à charge (itération 13, D3, D6, RG-001 à RG-006) : un test par règle, sur un dépôt mémoire.</summary>
public sealed class ProfileAndDependentsTests
{
    private readonly AccountWorld _w = new();

    private UpdateMyPatientProfileCommandHandler Profile() => new(_w.Repository, _w.User.Object, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

    private DependentAccess Access() => new(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context);

    private static UpdateMyPatientProfileCommand Command(DateOnly? birth = null, string? gender = "female", string? phone = AccountWorld.Phone, IReadOnlyList<CoverageDto>? coverages = null, string? address = null) =>
        new("Awa", "Kone", birth ?? new DateOnly(1990, 5, 12), gender, null, null, address, null, coverages, phone, "app");

    [Fact]
    public async Task Given_NoProfile_When_FirstUpdate_Then_PatientIsCreatedWithTokenPhoneAndRegisteredIsPublished()
    {
        _w.SignIn("kc-1");

        var result = await Profile().HandleAsync(Command(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Phone.ShouldBe(AccountWorld.Phone);
        result.Value.Status.ShouldBe("active");
        result.Value.MissingFields.ShouldBeEmpty();
        var registered = _w.Outbox.Single<PatientRegisteredIntegrationEvent>("patient.registered");
        registered.KeycloakUserId.ShouldBe("kc-1");
        registered.Phone.ShouldBe(AccountWorld.Phone);
        registered.Channel.ShouldBe("app");
        _w.Context.PatientContexts.ShouldContain(result.Value.Id);
    }

    [Fact]
    public async Task Given_Seventeen_When_FirstUpdate_Then_UnderageAndNothingIsStored()
    {
        _w.SignIn("kc-1");

        var result = await Profile().HandleAsync(Command(birth: new DateOnly(2009, 12, 15)), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.underage");
        _w.Repository.Patients.ShouldBeEmpty();
        _w.Outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_PhoneOfAnotherActiveAccount_When_FirstUpdate_Then_Conflict()
    {
        _w.AddAccount("kc-other", AccountWorld.Phone);
        _w.SignIn("kc-1");

        var result = await Profile().HandleAsync(Command(), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.phone_already_used");
    }

    [Fact]
    public async Task Given_NoPhoneInTheToken_When_FirstUpdate_Then_InvalidPhone()
    {
        _w.SignIn("kc-1");

        (await Profile().HandleAsync(Command(phone: null), CancellationToken.None)).Error.Code.ShouldBe("patient.invalid_phone");
    }

    [Fact]
    public async Task Given_ExistingProfile_When_UpdatingAddressAndGender_Then_ProfileUpdatedCarriesFieldNamesOnly()
    {
        _w.AddAccount("kc-1", AccountWorld.Phone, gender: null);
        _w.SignIn("kc-1");

        var result = await Profile().HandleAsync(Command(address: "Cocody"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var updated = _w.Outbox.Single<PatientProfileUpdatedIntegrationEvent>("patient.profile-updated");
        updated.ChangedFields.ShouldBe(["gender", "address"]);
        _w.Outbox.Keys.ShouldNotContain("patient.registered");
    }

    [Fact]
    public async Task Given_ProfileWithoutGender_When_Reading_Then_MissingFieldsListsGender()
    {
        _w.AddAccount("kc-1", AccountWorld.Phone, gender: null);
        _w.SignIn("kc-1");
        var handler = new GetMyPatientProfileQueryHandler(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context);

        var result = await handler.HandleAsync(new GetMyPatientProfileQuery(), CancellationToken.None);

        result.Value.MissingFields.ShouldBe(["gender"]);
    }

    [Fact]
    public async Task Given_NoProfile_When_Reading_Then_NotFound()
    {
        _w.SignIn("kc-1");
        var handler = new GetMyPatientProfileQueryHandler(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context);

        (await handler.HandleAsync(new GetMyPatientProfileQuery(), CancellationToken.None)).Error.Code.ShouldBe("patient.profile_not_found");
    }

    [Fact]
    public async Task Given_Coverages_When_Updating_Then_TheyAreDeclarativeAndNeverVerified()
    {
        _w.AddAccount("kc-1", AccountWorld.Phone);
        _w.SignIn("kc-1");

        var result = await Profile().HandleAsync(Command(coverages: [new CoverageDto("cmu", "123456", null, null, true)]), CancellationToken.None);

        result.Value.Coverages.ShouldHaveSingleItem().Verified.ShouldBeFalse();
        _w.Outbox.Single<PatientProfileUpdatedIntegrationEvent>("patient.profile-updated").ChangedFields.ShouldBe(["coverages"]);
    }

    [Fact]
    public async Task Given_UnknownCoverageKind_When_Updating_Then_Refused()
    {
        _w.AddAccount("kc-1", AccountWorld.Phone);
        _w.SignIn("kc-1");

        var result = await Profile().HandleAsync(Command(coverages: [new CoverageDto("mutuelle", "1", null, null)]), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.invalid_coverage");
    }

    // ---- Personnes à charge ----

    private (Domain.Aggregates.Patient Guardian, Guid DependentId) GuardianWithMinor(bool legalRepresentative = true)
    {
        var guardian = _w.AddAccount("kc-1", AccountWorld.Phone);
        _w.SignIn("kc-1", guardian.Id);
        var added = new AddDependentCommandHandler(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time)
            .HandleAsync(new AddDependentCommand("Moussa", "Kone", new DateOnly(2018, 3, 1), "male", "child", legalRepresentative), CancellationToken.None).Result;
        return (guardian, added.Value.Id);
    }

    [Fact]
    public async Task Given_Minor_When_AddingDependent_Then_NewPersonWithoutAccountAndDependentAddedIsPublished()
    {
        var (guardian, dependentId) = GuardianWithMinor();

        var dependent = _w.Repository.Patients.Single(p => p.Id == dependentId);
        dependent.KeycloakUserId.ShouldBeNull();
        var published = _w.Outbox.Single<DependentAddedIntegrationEvent>("patient.dependent-added");
        published.GuardianPatientId.ShouldBe(guardian.Id);
        published.GuardianKind.ShouldBe("legal_representative");
        published.LegalRepresentative.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_SameIdentityTwice_When_AddingDependent_Then_AlwaysANewPerson()
    {
        GuardianWithMinor();
        var handler = new AddDependentCommandHandler(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        await handler.HandleAsync(new AddDependentCommand("Moussa", "Kone", new DateOnly(2018, 3, 1), "male", "child", true), CancellationToken.None);

        _w.Repository.Patients.Count(p => p.FirstName == "Moussa").ShouldBe(2);
    }

    [Fact]
    public async Task Given_LegalRepresentative_When_AddingSecondGuardianByPhone_Then_LinkAndEventAreCreated()
    {
        var (guardian, dependentId) = GuardianWithMinor();
        var second = _w.AddAccount("kc-2", "+2250500000002");
        var handler = new AddDependentGuardianCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250500000002", false), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var published = _w.Outbox.Single<DependentGuardianAddedIntegrationEvent>("patient.dependent-guardian-added");
        published.GuardianPatientId.ShouldBe(second.Id);
        published.AddedByPatientId.ShouldBe(guardian.Id);
        published.GuardianKind.ShouldBe("caregiver");
    }

    [Fact]
    public async Task Given_TwoGuardians_When_AddingAThird_Then_LimitReached()
    {
        var (_, dependentId) = GuardianWithMinor();
        _w.AddAccount("kc-2", "+2250500000002");
        _w.AddAccount("kc-3", "+2250500000003");
        var handler = new AddDependentGuardianCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);
        (await handler.HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250500000002", true), CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var third = await handler.HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250500000003", true), CancellationToken.None);

        third.Error.Code.ShouldBe("patient.guardian_limit_reached");
    }

    [Fact]
    public async Task Given_UnknownNumberOrOutOfScopeDependent_When_AddingGuardian_Then_IdenticalNotFound()
    {
        var (_, dependentId) = GuardianWithMinor();
        var handler = new AddDependentGuardianCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        var unknownNumber = await handler.HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250900000009", true), CancellationToken.None);
        var outOfScope = await handler.HandleAsync(new AddDependentGuardianCommand(Guid.NewGuid(), "+2250900000009", true), CancellationToken.None);

        unknownNumber.Error.ShouldBe(outOfScope.Error);
        unknownNumber.Error.Code.ShouldBe("access.out_of_scope");
    }

    [Fact]
    public async Task Given_Caregiver_When_AddingGuardianOrUpdating_Then_Forbidden()
    {
        var (_, dependentId) = GuardianWithMinor(legalRepresentative: false);
        var add = new AddDependentGuardianCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);
        var update = new UpdateDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        (await add.HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250500000002", true), CancellationToken.None)).Error.Code.ShouldBe("patient.legal_representative_required");
        (await update.HandleAsync(new UpdateDependentCommand(dependentId, "Moussa", "Kone", new DateOnly(2018, 3, 1), "male", "child", false), CancellationToken.None))
            .Error.Code.ShouldBe("patient.legal_representative_required");
    }

    [Fact]
    public async Task Given_LegalRepresentative_When_UpdatingDependent_Then_ChangedFieldNamesArePublished()
    {
        var (guardian, dependentId) = GuardianWithMinor();
        var handler = new UpdateDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new UpdateDependentCommand(dependentId, "Moussa", "Kone", new DateOnly(2018, 3, 1), "male", "son", true), CancellationToken.None);

        result.Value.Relationship.ShouldBe("son");
        var published = _w.Outbox.Single<DependentUpdatedIntegrationEvent>("patient.dependent-updated");
        published.GuardianPatientId.ShouldBe(guardian.Id);
        published.ChangedFields.ShouldBe(["relationship"]);
    }

    [Fact]
    public async Task Given_OnlyLegalRepresentativeOfAMinor_When_BecomingCaregiver_Then_LastLegalRepresentativeAndNothingPublished()
    {
        var (_, dependentId) = GuardianWithMinor();
        var handler = new UpdateDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new UpdateDependentCommand(dependentId, "Moussa", "Kone", new DateOnly(2018, 3, 1), "male", "child", false), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.last_legal_representative");
        _w.Outbox.Keys.ShouldNotContain("patient.dependent-updated");
        _w.Repository.Dependencies.ShouldHaveSingleItem().LegalRepresentative.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_AnotherLegalRepresentative_When_BecomingCaregiver_Then_TheChangeIsPublished()
    {
        var (guardian, dependentId) = GuardianWithMinor();
        _w.AddAccount("kc-2", "+2250500000002");
        await new AddDependentGuardianCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time)
            .HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250500000002", true), CancellationToken.None);
        var handler = new UpdateDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new UpdateDependentCommand(dependentId, "Moussa", "Kone", new DateOnly(2018, 3, 1), "male", "child", false), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _w.Outbox.Single<DependentUpdatedIntegrationEvent>("patient.dependent-updated").ChangedFields.ShouldBe(["legalRepresentative"]);
        _w.Repository.Dependencies.Single(d => d.GuardianPatientId == guardian.Id).LegalRepresentative.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_FutureBirthDate_When_UpdatingDependent_Then_RefusedAndNothingPublished()
    {
        var (_, dependentId) = GuardianWithMinor();
        var handler = new UpdateDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);
        var tomorrow = DateOnly.FromDateTime(AccountWorld.Now.UtcDateTime).AddDays(1);

        var result = await handler.HandleAsync(new UpdateDependentCommand(dependentId, "Moussa", "Kone", tomorrow, "male", "child", true), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        _w.Outbox.Keys.ShouldNotContain("patient.dependent-updated");
    }
    [Fact]
    public async Task Given_OnlyLegalRepresentativeOfAMinor_When_Removing_Then_LastLegalRepresentativeAndLinkKept()
    {
        var (_, dependentId) = GuardianWithMinor();
        var handler = new RemoveDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new RemoveDependentCommand(dependentId), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.last_legal_representative");
        _w.Repository.Dependencies.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_AnotherLegalRepresentative_When_Removing_Then_OnlyTheCallersLinkIsRemoved()
    {
        var (guardian, dependentId) = GuardianWithMinor();
        var second = _w.AddAccount("kc-2", "+2250500000002");
        await new AddDependentGuardianCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time)
            .HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250500000002", true), CancellationToken.None);
        var handler = new RemoveDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new RemoveDependentCommand(dependentId), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _w.Repository.Dependencies.ShouldHaveSingleItem().GuardianPatientId.ShouldBe(second.Id);
        _w.Repository.Patients.ShouldContain(p => p.Id == dependentId);
        _w.Outbox.Single<DependentRemovedIntegrationEvent>("patient.dependent-removed").GuardianPatientId.ShouldBe(guardian.Id);
    }

    [Fact]
    public async Task Given_OtherLegalRepresentativePendingDeletion_When_Removing_Then_LastLegalRepresentativeAndLinkKept()
    {
        var (_, dependentId) = GuardianWithMinor();
        var second = _w.AddAccount("kc-2", "+2250500000002");
        await new AddDependentGuardianCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time)
            .HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250500000002", true), CancellationToken.None);
        second.RequestDeletion(AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        var handler = new RemoveDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new RemoveDependentCommand(dependentId), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.last_legal_representative");
        _w.Repository.Dependencies.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_CaregiverIsTheOnlyOtherGuardian_When_LegalRepresentativeRemoves_Then_LastLegalRepresentative()
    {
        var (_, dependentId) = GuardianWithMinor();
        var second = _w.AddAccount("kc-2", "+2250500000002");
        await new AddDependentGuardianCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time)
            .HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250500000002", false), CancellationToken.None);
        var handler = new RemoveDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        (await handler.HandleAsync(new RemoveDependentCommand(dependentId), CancellationToken.None)).Error.Code.ShouldBe("patient.last_legal_representative");
        second.Status.ShouldBe(Domain.Accounts.PatientStatus.Active);
    }

    [Fact]
    public async Task Given_PhoneOfAnAccountPendingDeletion_When_AddingAsSecondGuardian_Then_NotFoundAndNothingPublished()
    {
        var (_, dependentId) = GuardianWithMinor();
        var pending = _w.AddAccount("kc-2", "+2250500000002");
        pending.RequestDeletion(AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        var handler = new AddDependentGuardianCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250500000002", true), CancellationToken.None);
        var unknown = await handler.HandleAsync(new AddDependentGuardianCommand(dependentId, "+2250900000009", true), CancellationToken.None);

        result.Error.ShouldBe(unknown.Error);
        result.Error.Code.ShouldBe("access.out_of_scope");
        _w.Repository.Dependencies.ShouldHaveSingleItem();
        _w.Outbox.Keys.ShouldNotContain("patient.dependent-guardian-added");
    }

    [Fact]
    public async Task Given_Caregiver_When_Removing_Then_NeverBlocked()
    {
        var (_, dependentId) = GuardianWithMinor(legalRepresentative: false);
        var handler = new RemoveDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        (await handler.HandleAsync(new RemoveDependentCommand(dependentId), CancellationToken.None)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_OtherPatientsDependent_When_Removing_Then_OutOfScope()
    {
        GuardianWithMinor();
        var stranger = _w.AddAccount("kc-9", "+2250900000009");
        _w.SignIn("kc-9", stranger.Id);
        var otherDependent = _w.Repository.Patients.Single(p => p.KeycloakUserId is null);
        var handler = new RemoveDependentCommandHandler(_w.Guard.Object, Access(), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

        (await handler.HandleAsync(new RemoveDependentCommand(otherDependent.Id), CancellationToken.None)).Error.Code.ShouldBe("access.out_of_scope");
    }

    [Fact]
    public async Task Given_Guardian_When_ListingDependents_Then_RelationshipAndKindOfTheCallerAreShown()
    {
        var (_, dependentId) = GuardianWithMinor();
        var handler = new ListMyDependentsQueryHandler(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context);

        var list = (await handler.HandleAsync(new ListMyDependentsQuery(), CancellationToken.None)).Value;

        var item = list.ShouldHaveSingleItem();
        item.Id.ShouldBe(dependentId);
        item.Relationship.ShouldBe("child");
        item.LegalRepresentative.ShouldBe(true);
        item.Phone.ShouldBeNull();
    }

    [Fact]
    public async Task Given_DependentWithTwoGuardians_When_Listing_Then_GuardiansCarryNameRoleAndSelfWithoutPhone()
    {
        var (guardian, dependentId) = GuardianWithMinor();
        var second = _w.AddAccount("kc-2", "+2250500000002");
        await _w.Repository.AddDependencyAsync(Domain.Accounts.Dependency.Create(second.Id, dependentId, "child", false, AccountWorld.Now.UtcDateTime).Value);
        var handler = new ListMyDependentsQueryHandler(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context);

        var item = (await handler.HandleAsync(new ListMyDependentsQuery(), CancellationToken.None)).Value.ShouldHaveSingleItem();

        var guardians = item.Guardians.ShouldNotBeNull();
        guardians.Count.ShouldBe(2);
        guardians.Single(g => g.Self).LegalRepresentative.ShouldBeTrue();
        guardians.Single(g => !g.Self).LegalRepresentative.ShouldBeFalse();
        guardians.ShouldAllBe(g => g.FirstName == "Awa" && g.LastName == "Kone");
        guardian.ShouldNotBeNull();
    }

    [Fact]
    public async Task Given_OwnProfile_When_Reading_Then_GuardiansAreAbsent()
    {
        _w.SignIn("kc-1");
        await Profile().HandleAsync(Command(), CancellationToken.None);

        var profile = (await new GetMyPatientProfileQueryHandler(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context).HandleAsync(new GetMyPatientProfileQuery(), CancellationToken.None)).Value;

        profile.Guardians.ShouldBeNull();
    }
}
