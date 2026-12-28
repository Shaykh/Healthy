using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Commands.AddDependent;
using Healthy.Patient.Application.Commands.RepublishProfiles;
using Healthy.Patient.Application.Commands.UpdateDependent;
using Healthy.Patient.Application.Commands.UpdateMyPatientProfile;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Moq;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Accounts;

/// <summary>Champ <c>MissingFields</c> des événements de Patient (contrôle du profil à la réservation, US-003 c1) et rattrapage <c>republish-profiles</c>.</summary>
public sealed class BookingProjectionFeedTests
{
    private readonly AccountWorld _w = new();

    private UpdateMyPatientProfileCommandHandler Profile() => new(_w.Repository, _w.User.Object, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

    private AddDependentCommandHandler Add() => new(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

    private UpdateDependentCommandHandler Update() => new(
        _w.Guard.Object, new DependentAccess(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

    private RepublishProfilesCommandHandler Republish() => new(_w.Repository, _w.SystemAccess, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

    private static UpdateMyPatientProfileCommand Command(string? gender) =>
        new("Awa", "Kone", new DateOnly(1990, 5, 12), gender, null, null, null, null, null, AccountWorld.Phone, "app");

    [Fact]
    public async Task Given_RegistrationWithoutGender_When_Published_Then_MissingFieldsListsGender()
    {
        _w.SignIn("kc-1");

        await Profile().HandleAsync(Command(null), CancellationToken.None);

        _w.Outbox.Single<PatientRegisteredIntegrationEvent>("patient.registered").MissingFields.ShouldBe(["gender"]);
    }

    [Fact]
    public async Task Given_ProfileCompleted_When_Updated_Then_MissingFieldsIsEmptyNotNull()
    {
        _w.AddAccount("kc-1", AccountWorld.Phone, gender: null);
        _w.SignIn("kc-1");

        await Profile().HandleAsync(Command("female"), CancellationToken.None);

        _w.Outbox.Single<PatientProfileUpdatedIntegrationEvent>("patient.profile-updated").MissingFields.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_DependentAddedThenCompleted_When_Published_Then_BothEventsCarryTheDependentState()
    {
        var guardian = _w.AddAccount("kc-1", AccountWorld.Phone);
        _w.SignIn("kc-1", guardian.Id);

        var added = await Add().HandleAsync(new AddDependentCommand("Moussa", "Kone", new DateOnly(2018, 3, 1), null, "child", true), CancellationToken.None);
        await Update().HandleAsync(new UpdateDependentCommand(added.Value.Id, "Moussa", "Kone", new DateOnly(2018, 3, 1), "male", "child", true), CancellationToken.None);

        _w.Outbox.Single<DependentAddedIntegrationEvent>("patient.dependent-added").MissingFields.ShouldBe(["gender"]);
        _w.Outbox.Single<DependentUpdatedIntegrationEvent>("patient.dependent-updated").MissingFields.ShouldNotBeNull().ShouldBeEmpty();
    }

    /// <summary>Un proche refusé (appelant sans profil, lien sans nature) ne publie rien vers la projection des profils.</summary>
    [Theory]
    [InlineData(false, "child")]
    [InlineData(true, " ")]
    public async Task Given_ARefusedDependent_When_Adding_Then_NothingIsPublished(bool withAccount, string relationship)
    {
        if (withAccount)
            _w.SignIn("kc-1", _w.AddAccount("kc-1", AccountWorld.Phone).Id);
        else
            _w.SignIn("kc-unknown");

        var result = await Add().HandleAsync(new AddDependentCommand("Moussa", "Kone", new DateOnly(2018, 3, 1), null, relationship, true), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        _w.Outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_ADependentOutOfScope_When_Updating_Then_NothingIsPublished()
    {
        _w.Guard.Setup(g => g.IsSelfOrGuardianAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("patient", Guid.NewGuid())));

        var result = await Update().HandleAsync(
            new UpdateDependentCommand(Guid.NewGuid(), "Moussa", "Kone", new DateOnly(2018, 3, 1), "male", "child", true), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        _w.Outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AccountsDependentsAndDeletedPatient_When_Republishing_Then_ProfilesAndLinksOnlyAndNoRegistration()
    {
        var guardian = _w.AddAccount("kc-1", AccountWorld.Phone);
        var other = _w.AddAccount("kc-2", "+2250500000002", gender: null);
        var deleted = _w.AddAccount("kc-3", "+2250500000003");
        _w.SignIn("kc-1", guardian.Id);
        var dependent = (await Add().HandleAsync(new AddDependentCommand("Moussa", "Kone", new DateOnly(2018, 3, 1), null, "child", true), CancellationToken.None)).Value;
        deleted.Anonymise(AccountWorld.Now.UtcDateTime);
        _w.Outbox.Events.Clear();

        var result = await Republish().HandleAsync(new RepublishProfilesCommand(), CancellationToken.None);

        result.Value.ShouldBe(3);
        _w.Outbox.Keys.Order().ShouldBe(["patient.dependent-added", "patient.profile-updated", "patient.profile-updated"]);
        var profiles = _w.Outbox.Events.Select(e => e.Event).OfType<PatientProfileUpdatedIntegrationEvent>().ToList();
        profiles.ShouldAllBe(e => e.ChangedFields.Count == 0);
        profiles.Single(e => e.PatientId == guardian.Id).MissingFields.ShouldNotBeNull().ShouldBeEmpty();
        profiles.Single(e => e.PatientId == other.Id).MissingFields.ShouldBe(["gender"]);
        var link = _w.Outbox.Single<DependentAddedIntegrationEvent>("patient.dependent-added");
        link.DependentPatientId.ShouldBe(dependent.Id);
        link.GuardianPatientId.ShouldBe(guardian.Id);
        link.GuardianKind.ShouldBe("legal_representative");
        link.MissingFields.ShouldBe(["gender"]);
        _w.SystemAccess.Opened.ShouldBe([PatientSystemReason.ProjectionRepublish]);
        _w.SystemAccess.IsActive.ShouldBeFalse();
    }
}
