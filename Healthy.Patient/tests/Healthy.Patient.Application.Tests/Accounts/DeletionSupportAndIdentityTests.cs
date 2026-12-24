using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Commands.AddDependent;
using Healthy.Patient.Application.Commands.CancelPendingAccountDeletion;
using Healthy.Patient.Application.Commands.RequestAccountDeletion;
using Healthy.Patient.Application.Commands.SupportChangePatientPhone;
using Healthy.Patient.Application.Deletion;
using Healthy.Patient.Application.IntegrationEvents;
using Healthy.Patient.Application.Queries.SupportGetAccount;
using Healthy.Patient.Application.Queries.SupportSearchAccounts;
using Healthy.Patient.Domain.Accounts;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Accounts;

/// <summary>Suppression de compte (RG-007, D10), support (D9, RG-019) et synchronisation Keycloak (D6) sur dépôt mémoire.</summary>
public sealed class DeletionSupportAndIdentityTests
{
    private readonly AccountWorld _w = new();
    private readonly Mock<IPatientIdentityAdmin> _identity = new();

    private RequestAccountDeletionCommandHandler Request() =>
        new(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

    private CancelPendingAccountDeletionCommandHandler Cancel() =>
        new(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time);

    private Domain.Aggregates.Patient SignedInAccount()
    {
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        _w.SignIn("kc-1", account.Id);
        return account;
    }

    [Fact]
    public async Task Given_Account_When_RequestingDeletion_Then_PendingThirtyDaysAndEventPublished()
    {
        var account = SignedInAccount();

        var result = await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None);

        result.Value.EffectiveAt.ShouldBe(AccountWorld.Now.UtcDateTime.AddDays(30));
        account.Status.ShouldBe(PatientStatus.DeletionPending);
        var published = _w.Outbox.Single<PatientDeletionRequestedIntegrationEvent>("patient.deletion-requested");
        published.PatientId.ShouldBe(account.Id);
        published.EffectiveAt.ShouldBe(result.Value.EffectiveAt);
    }

    [Fact]
    public async Task Given_PendingDeletion_When_RequestingAgain_Then_AlreadyRequested()
    {
        SignedInAccount();
        await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None);

        (await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None)).Error.Code.ShouldBe("patient.deletion_already_requested");
    }

    [Fact]
    public async Task Given_SoleLegalRepresentative_When_RequestingDeletion_Then_Blocked()
    {
        var account = SignedInAccount();
        await new AddDependentCommandHandler(new CurrentPatientResolver(_w.User.Object, _w.Repository), _w.Repository, _w.Context, _w.Outbox, _w.UnitOfWork, _w.Time)
            .HandleAsync(new AddDependentCommand("Moussa", "Kone", new DateOnly(2018, 3, 1), "male", "child", true), CancellationToken.None);

        var result = await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.deletion_blocked_by_dependent");
        account.Status.ShouldBe(PatientStatus.Active);
    }

    [Fact]
    public async Task Given_PendingDeletion_When_TokenIssuedBeforeTheRequest_Then_NotCancelled()
    {
        var account = SignedInAccount();
        await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None);

        var cancelled = await Cancel().HandleAsync(new CancelPendingAccountDeletionCommand(AccountWorld.Now.AddSeconds(-30)), CancellationToken.None);
        var sameSecond = await Cancel().HandleAsync(new CancelPendingAccountDeletionCommand(AccountWorld.Now), CancellationToken.None);

        cancelled.Value.ShouldBeFalse();
        sameSecond.Value.ShouldBeFalse();
        account.Status.ShouldBe(PatientStatus.DeletionPending);
    }

    [Fact]
    public async Task Given_PendingDeletion_When_ReconnectedWithAFreshToken_Then_CancelledAndEventPublished()
    {
        var account = SignedInAccount();
        await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None);
        _w.Time.Now = AccountWorld.Now.AddMinutes(10);

        var cancelled = await Cancel().HandleAsync(new CancelPendingAccountDeletionCommand(AccountWorld.Now.AddMinutes(5)), CancellationToken.None);

        cancelled.Value.ShouldBeTrue();
        account.Status.ShouldBe(PatientStatus.Active);
        _w.Repository.Requests.Single().CancelledAt.ShouldNotBeNull();
        _w.Outbox.Single<PatientDeletionCancelledIntegrationEvent>("patient.deletion-cancelled").PatientId.ShouldBe(account.Id);
    }

    [Fact]
    public async Task Given_ActiveAccount_When_Reconnecting_Then_NothingHappens()
    {
        SignedInAccount();

        (await Cancel().HandleAsync(new CancelPendingAccountDeletionCommand(AccountWorld.Now), CancellationToken.None)).Value.ShouldBeFalse();
        _w.Outbox.Events.ShouldBeEmpty();
    }

    /// <summary>Deux représentants légaux (A connecté, B) d'un même mineur ; renvoie A, B et le mineur.</summary>
    private (Domain.Aggregates.Patient A, Domain.Aggregates.Patient B, Domain.Aggregates.Patient Minor) TwoLegalRepresentatives()
    {
        var a = SignedInAccount();
        var b = _w.AddAccount("kc-2", "+2250500000002");
        var minor = Domain.Aggregates.Patient.CreateDependent(new Domain.Aggregates.PatientDetails("Kid", "Kone", new DateOnly(2018, 1, 1), "male"), "PAT-2026-00900", AccountWorld.Now.UtcDateTime).Value;
        _w.Repository.Patients.Add(minor);
        foreach (var guardian in new[] { a.Id, b.Id })
            _w.Repository.Dependencies.Add(Dependency.Create(guardian, minor.Id, "child", true, AccountWorld.Now.UtcDateTime).Value);
        return (a, b, minor);
    }

    [Fact]
    public async Task Given_OtherLegalRepresentativeActive_When_RequestingDeletion_Then_Accepted()
    {
        var (a, _, _) = TwoLegalRepresentatives();

        (await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        a.Status.ShouldBe(PatientStatus.DeletionPending);
    }

    [Fact]
    public async Task Given_OtherLegalRepresentativePendingDeletion_When_RequestingDeletion_Then_BlockedByDependent()
    {
        var (a, b, _) = TwoLegalRepresentatives();
        b.RequestDeletion(AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();

        var result = await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.deletion_blocked_by_dependent");
        a.Status.ShouldBe(PatientStatus.Active);
        _w.Outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_TwoLegalRepresentativesBothDue_When_Processing_Then_OnlyTheLastOneAnonymisesTheMinor()
    {
        // État inatteignable par l'API depuis REV-13-007 (chaque demande est refusée si l'autre responsable légal est déjà en attente) ; il ne subsiste que par concurrence stricte.
        var (a, b, minor) = TwoLegalRepresentatives();
        a.RequestDeletion(AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        b.RequestDeletion(AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        _w.Time.Now = AccountWorld.Now.AddDays(31);

        (await Processor(new PassThroughDue(_w)).ProcessAsync(b.Id, CancellationToken.None)).ShouldBeTrue();
        minor.Status.ShouldBe(PatientStatus.Active);

        (await Processor(new PassThroughDue(_w)).ProcessAsync(a.Id, CancellationToken.None)).ShouldBeTrue();
        minor.Status.ShouldBe(PatientStatus.Deleted);
    }

    // ---- Tâche d'exécution ----

    private sealed class PassThroughDue(AccountWorld world) : IDueAccountDeletions
    {
        public bool Claimable { get; set; } = true;

        public Task<IReadOnlyList<Guid>> ListDueAsync(DateTime now, int batchSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(world.Repository.Patients.Where(p => p.Status == PatientStatus.DeletionPending && p.DeletionEffectiveAt <= now).Select(p => p.Id).ToList());

        public async Task<bool> TryProcessAsync(Guid patientId, DateTime now, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default)
        {
            if (!Claimable)
                return false;

            await work(cancellationToken);
            return true;
        }
    }

    private AccountDeletionProcessor Processor(PassThroughDue due) =>
        new(due, _w.Repository, _w.Outbox, _w.UnitOfWork, _w.Time, NullLogger<AccountDeletionProcessor>.Instance, new Favorites.InMemoryFavoriteRepository());

    [Fact]
    public async Task Given_DueAccountWithDependents_When_Processing_Then_AnonymisedLinksRemovedAndOnlySoleDependentAnonymised()
    {
        var account = SignedInAccount();
        var other = _w.AddAccount("kc-2", "+2250500000002");
        var shared = Domain.Aggregates.Patient.CreateDependent(new Domain.Aggregates.PatientDetails("Shared", "Kid", new DateOnly(2018, 1, 1), "male"), "PAT-2026-00900", AccountWorld.Now.UtcDateTime).Value;
        var sole = Domain.Aggregates.Patient.CreateDependent(new Domain.Aggregates.PatientDetails("Sole", "Kid", new DateOnly(2019, 1, 1), "female"), "PAT-2026-00901", AccountWorld.Now.UtcDateTime).Value;
        _w.Repository.Patients.AddRange([shared, sole]);
        foreach (var (guardian, dependent) in new[] { (account.Id, shared.Id), (other.Id, shared.Id), (account.Id, sole.Id) })
            _w.Repository.Dependencies.Add(Dependency.Create(guardian, dependent, "child", false, AccountWorld.Now.UtcDateTime).Value);
        _w.Repository.Coverages.Add(Coverage.Create(account.Id, "cmu", "123", null, null).Value);
        // Pas de représentant légal unique ici : la demande est admise.
        (await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        _w.Time.Now = AccountWorld.Now.AddDays(31);

        var processed = await Processor(new PassThroughDue(_w)).ProcessAsync(account.Id, CancellationToken.None);

        processed.ShouldBeTrue();
        account.Status.ShouldBe(PatientStatus.Deleted);
        account.PhoneNumber.ShouldBeNull();
        account.KeycloakUserId.ShouldBeNull();
        _w.Repository.Coverages.ShouldBeEmpty();
        _w.Repository.Dependencies.ShouldHaveSingleItem().GuardianPatientId.ShouldBe(other.Id);
        sole.Status.ShouldBe(PatientStatus.Deleted);
        sole.FirstName.ShouldBe("Anonymised");
        shared.Status.ShouldBe(PatientStatus.Active);
        shared.FirstName.ShouldBe("Shared");
        _w.Outbox.Keys.Count(k => k == "patient.dependent-removed").ShouldBe(2);
        _w.Outbox.Single<PatientAccountDeletedIntegrationEvent>("patient.account-deleted").PatientId.ShouldBe(account.Id);
        // REV-16-009 : seul le proche anonymisé est listé ; celui qui garde un autre responsable ne l'est pas.
        _w.Outbox.Single<PatientAccountDeletedIntegrationEvent>("patient.account-deleted").AnonymisedDependentIds.ShouldBe([sole.Id]);
        _w.Repository.Requests.Single().ExecutedAt.ShouldNotBeNull();
        _w.Repository.Requests.Single().KeycloakUserId.ShouldBe("kc-1");
    }

    private sealed class SnapshotUnitOfWork(Func<string> snapshot) : IUnitOfWork
    {
        public List<string> Snapshots { get; } = [];

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Snapshots.Add(snapshot());
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Given_SoleDependent_When_Processing_Then_TheDependentIsSavedBeforeItsLinkIsRemoved()
    {
        // RLS de Patients : la fiche d'un proche n'est écrivable que tant que le lien du responsable existe ; l'anonymisation est donc enregistrée avant le retrait du lien.
        var account = SignedInAccount();
        var sole = Domain.Aggregates.Patient.CreateDependent(new Domain.Aggregates.PatientDetails("Sole", "Kid", new DateOnly(2019, 1, 1), "female"), "PAT-2026-00901", AccountWorld.Now.UtcDateTime).Value;
        _w.Repository.Patients.Add(sole);
        _w.Repository.Dependencies.Add(Dependency.Create(account.Id, sole.Id, "child", false, AccountWorld.Now.UtcDateTime).Value);
        (await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        _w.Time.Now = AccountWorld.Now.AddDays(31);
        var unitOfWork = new SnapshotUnitOfWork(() => $"{sole.Status}|{_w.Repository.Dependencies.Count}");
        var processor = new AccountDeletionProcessor(new PassThroughDue(_w), _w.Repository, _w.Outbox, unitOfWork, _w.Time, NullLogger<AccountDeletionProcessor>.Instance, new Favorites.InMemoryFavoriteRepository());

        (await processor.ProcessAsync(account.Id, CancellationToken.None)).ShouldBeTrue();

        unitOfWork.Snapshots.ShouldBe(["Deleted|1", "Deleted|0"]);
        _w.Outbox.Single<PatientAccountDeletedIntegrationEvent>("patient.account-deleted").AnonymisedDependentIds.ShouldBe([sole.Id]); // REV-16-009 : seul responsable
    }

    [Fact] // REV-16-009 : aucun proche
    public async Task Given_NoDependent_When_Processing_Then_NoAnonymisedDependentIsListed()
    {
        var account = SignedInAccount();
        (await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        _w.Time.Now = AccountWorld.Now.AddDays(31);

        (await Processor(new PassThroughDue(_w)).ProcessAsync(account.Id, CancellationToken.None)).ShouldBeTrue();

        _w.Outbox.Single<PatientAccountDeletedIntegrationEvent>("patient.account-deleted").AnonymisedDependentIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_RowLockedByAnotherInstance_When_Processing_Then_NothingIsDone()
    {
        var account = SignedInAccount();
        await Request().HandleAsync(new RequestAccountDeletionCommand(), CancellationToken.None);
        _w.Time.Now = AccountWorld.Now.AddDays(31);

        var processed = await Processor(new PassThroughDue(_w) { Claimable = false }).ProcessAsync(account.Id, CancellationToken.None);

        processed.ShouldBeFalse();
        account.Status.ShouldBe(PatientStatus.DeletionPending);
        _w.Outbox.Keys.ShouldNotContain("patient.account-deleted");
    }

    // ---- Support ----

    [Fact]
    public async Task Given_NewPhoneOfAnotherActiveAccount_When_SupportChangesPhone_Then_ConflictAndNothingPublished()
    {
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        _w.AddAccount("kc-2", "+2250500000002");
        _w.SignIn("kc-support", null, "support");
        var handler = new SupportChangePatientPhoneCommandHandler(_w.Repository, _w.User.Object, _w.SystemAccess, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new SupportChangePatientPhoneCommand(account.Id, "+2250500000002", "name, birth date"), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.phone_already_used");
        _w.Outbox.Events.ShouldBeEmpty();
        account.PhoneNumber.ShouldBe(AccountWorld.Phone);
    }

    [Fact]
    public async Task Given_NewPhoneOfAnAccountPendingDeletion_When_SupportChangesPhone_Then_ConflictAndNothingPublished()
    {
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        var pending = _w.AddAccount("kc-2", "+2250500000002");
        pending.RequestDeletion(AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        _w.SignIn("kc-support", null, "support");
        var handler = new SupportChangePatientPhoneCommandHandler(_w.Repository, _w.User.Object, _w.SystemAccess, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new SupportChangePatientPhoneCommand(account.Id, "+2250500000002", "name, birth date"), CancellationToken.None);

        result.Error.Code.ShouldBe("patient.phone_already_used");
        _w.Outbox.Events.ShouldBeEmpty();
        account.PhoneNumber.ShouldBe(AccountWorld.Phone);
    }

    [Fact]
    public async Task Given_FreeNumber_When_SupportChangesPhone_Then_PhoneChangedAndAuditArePublishedAndResponseIsMasked()
    {
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        _w.SignIn("kc-support", null, "support");
        var handler = new SupportChangePatientPhoneCommandHandler(_w.Repository, _w.User.Object, _w.SystemAccess, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new SupportChangePatientPhoneCommand(account.Id, "+2250500000002", "name, birth date"), CancellationToken.None);

        result.Value.Phone.ShouldBe("+225********02");
        _w.SystemAccess.Opened.ShouldBe([Healthy.Patient.Application.Abstractions.PatientSystemReason.SupportPhoneChange]);
        var changed = _w.Outbox.Single<PatientPhoneChangedIntegrationEvent>("patient.phone-changed");
        changed.OldPhone.ShouldBe(AccountWorld.Phone);
        changed.NewPhone.ShouldBe("+2250500000002");
        var audit = _w.Outbox.Single<PatientAdminActionRecordedIntegrationEvent>("patient.admin-action-recorded");
        audit.Action.ShouldBe("support-change-phone");
        audit.SubjectKind.ShouldBe("patient");
        audit.SubjectId.ShouldBe(account.Id.ToString());
        audit.Reason.ShouldBe("name, birth date");
        audit.ActorId.ShouldBe("kc-support");
        audit.ActorRoles.ShouldBe(["support"]);
    }

    private static SupportAccountRow Row(Guid id) =>
        new(id, "Awa", "Kone", new DateOnly(1990, 5, 12), AccountWorld.Phone, "DeletionPending", 2, AccountWorld.Now.UtcDateTime);

    [Fact]
    public async Task Given_Account_When_SupportViewsIt_Then_PhoneIsMaskedAndTheViewIsAudited()
    {
        var id = Guid.NewGuid();
        var reader = new Mock<ISupportPatientAccountReader>();
        reader.Setup(r => r.FindAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(Row(id));
        _w.SignIn("kc-support", null, "support");
        var handler = new SupportGetAccountQueryHandler(reader.Object, _w.User.Object, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new SupportGetAccountQuery(id), CancellationToken.None);

        result.Value.PhoneMasked.ShouldBe("+225********01");
        result.Value.Status.ShouldBe("deletion_pending");
        result.Value.DependentsCount.ShouldBe(2);
        _w.Outbox.Single<PatientAdminActionRecordedIntegrationEvent>("patient.admin-action-recorded").Action.ShouldBe("support-view");
    }

    [Fact]
    public async Task Given_UnknownAccount_When_SupportViewsIt_Then_NotFoundAndNothingIsAudited()
    {
        var reader = new Mock<ISupportPatientAccountReader>();
        var handler = new SupportGetAccountQueryHandler(reader.Object, _w.User.Object, _w.Outbox, _w.UnitOfWork, _w.Time);

        (await handler.HandleAsync(new SupportGetAccountQuery(Guid.NewGuid()), CancellationToken.None)).Error.Code.ShouldBe("patient.not_found");
        _w.Outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_NoMatch_When_SupportSearches_Then_EmptyListAndAuditWithoutThePhone()
    {
        var reader = new Mock<ISupportPatientAccountReader>();
        reader.Setup(r => r.SearchByPhoneAsync(AccountWorld.Phone, 1, 20, It.IsAny<CancellationToken>())).ReturnsAsync(([], 0));
        _w.SignIn("kc-support", null, "support");
        var handler = new SupportSearchAccountsQueryHandler(reader.Object, _w.User.Object, _w.Outbox, _w.UnitOfWork, _w.Time);

        var result = await handler.HandleAsync(new SupportSearchAccountsQuery(AccountWorld.Phone, 1, 20), CancellationToken.None);

        result.Value.Items.ShouldBeEmpty();
        var audit = _w.Outbox.Single<PatientAdminActionRecordedIntegrationEvent>("patient.admin-action-recorded");
        audit.SubjectId.ShouldBe("none");
        audit.Reason.ShouldBeNull();
    }

    [Theory]
    [InlineData("0700000001")]
    [InlineData("+22507")]
    [InlineData("")]
    public void Given_PartialPhone_When_Validating_Then_Rejected(string phone) =>
        new SupportSearchAccountsQueryValidator().Validate(new SupportSearchAccountsQuery(phone, 1, 20)).IsValid.ShouldBeFalse();

    // ---- Synchronisation Keycloak ----

    [Fact]
    public async Task Given_Registered_When_Syncing_Then_PatientIdClaimIsSet()
    {
        var id = Guid.NewGuid();
        var handler = new PatientRegisteredIdentitySyncHandler(_identity.Object, NullLogger<PatientRegisteredIdentitySyncHandler>.Instance);

        await handler.HandleAsync(new PatientRegisteredIntegrationEvent { PatientId = id, KeycloakUserId = "kc-1", Phone = AccountWorld.Phone });

        _identity.Verify(i => i.SetPatientIdAsync("kc-1", id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_PhoneChanged_When_Syncing_Then_PhoneChangedThenSessionsClosed()
    {
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        account.ChangePhone("+2250500000002", AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        var calls = new List<string>();
        _identity.Setup(i => i.ChangePhoneAsync("kc-1", "+2250500000002", It.IsAny<CancellationToken>())).Callback(() => calls.Add("phone")).Returns(Task.CompletedTask);
        _identity.Setup(i => i.LogoutAllSessionsAsync("kc-1", It.IsAny<CancellationToken>())).Callback(() => calls.Add("logout")).Returns(Task.CompletedTask);
        var handler = new PatientPhoneChangedIdentitySyncHandler(_w.Repository, _w.SystemAccess, _identity.Object, NullLogger<PatientPhoneChangedIdentitySyncHandler>.Instance);

        await handler.HandleAsync(new PatientPhoneChangedIntegrationEvent { PatientId = account.Id, OldPhone = AccountWorld.Phone, NewPhone = "+2250500000002" });

        calls.ShouldBe(["phone", "logout"]);
        _w.SystemAccess.Opened.ShouldBe([Healthy.Patient.Application.Abstractions.PatientSystemReason.IdentitySynchronisation]);
    }

    [Fact]
    public async Task Given_UnknownPatient_When_SyncingPhone_Then_PermanentFailure() =>
        await Should.ThrowAsync<PermanentIntegrationEventException>(() =>
            new PatientPhoneChangedIdentitySyncHandler(_w.Repository, _w.SystemAccess, _identity.Object, NullLogger<PatientPhoneChangedIdentitySyncHandler>.Instance)
                .HandleAsync(new PatientPhoneChangedIntegrationEvent { PatientId = Guid.NewGuid(), NewPhone = "+2250500000002" }));

    [Fact]
    public async Task Given_OlderPhoneChangedReplayed_When_Consumed_Then_KeycloakReceivesTheCurrentPhoneOfTheDatabase()
    {
        // Rejeu hors d'ordre depuis la file d'échec : X -> Y (événement A, rejoué), puis Y -> Z (événement B, déjà appliqué). La base porte Z.
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        account.ChangePhone("+2250500000002", AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        account.ChangePhone("+2250500000003", AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        var handler = new PatientPhoneChangedIdentitySyncHandler(_w.Repository, _w.SystemAccess, _identity.Object, NullLogger<PatientPhoneChangedIdentitySyncHandler>.Instance);

        await handler.HandleAsync(new PatientPhoneChangedIntegrationEvent { PatientId = account.Id, OldPhone = AccountWorld.Phone, NewPhone = "+2250500000002" });

        _identity.Verify(i => i.ChangePhoneAsync("kc-1", "+2250500000003", It.IsAny<CancellationToken>()), Times.Once);
        _identity.Verify(i => i.ChangePhoneAsync("kc-1", "+2250500000002", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_PatientWithoutPhone_When_PhoneChangedIsConsumed_Then_NothingIsPushed()
    {
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        account.Anonymise(AccountWorld.Now.UtcDateTime);
        var handler = new PatientPhoneChangedIdentitySyncHandler(_w.Repository, _w.SystemAccess, _identity.Object, NullLogger<PatientPhoneChangedIdentitySyncHandler>.Instance);

        await handler.HandleAsync(new PatientPhoneChangedIntegrationEvent { PatientId = account.Id, NewPhone = "+2250500000002" });

        _identity.Verify(i => i.ChangePhoneAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _identity.Verify(i => i.LogoutAllSessionsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_DeletionCancelled_When_DeletionRequestedIsReplayed_Then_NoSessionIsClosed()
    {
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        account.RequestDeletion(AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        account.CancelDeletion(AccountWorld.Now.UtcDateTime);
        var handler = new PatientDeletionRequestedIdentitySyncHandler(_w.Repository, _w.SystemAccess, _identity.Object, NullLogger<PatientDeletionRequestedIdentitySyncHandler>.Instance);

        await handler.HandleAsync(new PatientDeletionRequestedIntegrationEvent { PatientId = account.Id });

        _identity.Verify(i => i.LogoutAllSessionsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_DeletionRequested_When_Syncing_Then_SessionsAreClosed()
    {
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        account.RequestDeletion(AccountWorld.Now.UtcDateTime).IsSuccess.ShouldBeTrue();
        var handler = new PatientDeletionRequestedIdentitySyncHandler(_w.Repository, _w.SystemAccess, _identity.Object, NullLogger<PatientDeletionRequestedIdentitySyncHandler>.Instance);

        await handler.HandleAsync(new PatientDeletionRequestedIntegrationEvent { PatientId = account.Id });

        _identity.Verify(i => i.LogoutAllSessionsAsync("kc-1", It.IsAny<CancellationToken>()), Times.Once);
        _w.SystemAccess.Opened.ShouldBe([Healthy.Patient.Application.Abstractions.PatientSystemReason.IdentitySynchronisation]);
    }

    [Fact]
    public async Task Given_AccountDeleted_When_SyncingTwice_Then_UserDeletedOnceThenNothing()
    {
        var account = _w.AddAccount("kc-1", AccountWorld.Phone);
        var request = DeletionRequest.Open(account.Id, "kc-1", AccountWorld.Now.UtcDateTime);
        request.MarkExecuted(AccountWorld.Now.UtcDateTime);
        _w.Repository.Requests.Add(request);
        var handler = new PatientAccountDeletedIdentitySyncHandler(_w.Repository, _identity.Object, _w.Context, _w.UnitOfWork, NullLogger<PatientAccountDeletedIdentitySyncHandler>.Instance);

        await handler.HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = account.Id });
        await handler.HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = account.Id });

        _identity.Verify(i => i.DeleteUserAsync("kc-1", It.IsAny<CancellationToken>()), Times.Once);
        request.KeycloakUserId.ShouldBeNull();
        _w.Context.PatientContexts.ShouldContain(account.Id);
    }

    [Fact]
    public async Task Given_KeycloakDown_When_Syncing_Then_TheFailureSurfacesForRetryAndDeadLetter()
    {
        _identity.Setup(i => i.SetPatientIdAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IdentityAdminException("Keycloak administration API is unreachable."));
        var handler = new PatientRegisteredIdentitySyncHandler(_identity.Object, NullLogger<PatientRegisteredIdentitySyncHandler>.Instance);

        await Should.ThrowAsync<IdentityAdminException>(() => handler.HandleAsync(new PatientRegisteredIntegrationEvent { PatientId = Guid.NewGuid(), KeycloakUserId = "kc-1" }));
    }
}
