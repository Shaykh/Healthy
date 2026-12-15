using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Persistence;

/// <summary>
/// Test croisé entre deux patients pour la table <c>Patients</c> (RLS activée et forcée, correction du point d'arrêt 2 ; CT-13-018, P4), sous <c>healthy_app</c> :
/// le patient B ne lit ni ne modifie la fiche du patient A ni celle d'un proche de A ; un responsable lit et modifie la fiche de son proche ; la recherche par téléphone ne renvoie qu'un identifiant ;
/// l'accès système n'existe que par la variable de session posée par la portée nommée ; la vue de support reste utilisable sous <c>FORCE</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PatientsTableRlsTests(PostgreSqlFixture postgres)
{
    private sealed record World(PatientDatabase Db, Guid A, Guid B, Guid CoGuardianOfA, Guid ChildOfA, Guid ChildOfB);

    private async Task<World> SeedAsync()
    {
        var db = await PatientDatabase.CreateAsync(postgres);
        var a = await db.SeedPatientAsync("+2250700000001");
        var b = await db.SeedPatientAsync("+2250700000002");
        var co = await db.SeedPatientAsync("+2250700000003");
        var childA = await db.SeedPatientAsync(withAccount: false);
        var childB = await db.SeedPatientAsync(withAccount: false);
        await db.SeedDependencyAsync(a, childA);
        await db.SeedDependencyAsync(co, childA);
        await db.SeedDependencyAsync(b, childB);
        return new World(db, a, b, co, childA, childB);
    }

    private const string Select = "SELECT count(*) FROM \"Patients\" WHERE \"Id\" = @id";
    private const string Update = "UPDATE \"Patients\" SET \"FirstName\" = 'Changed' WHERE \"Id\" = @id";

    [Fact]
    public async Task Given_TwoPatients_When_EachReadsPatients_Then_BSeesNeitherAnorAsChild()
    {
        var w = await SeedAsync();
        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        (await PatientDatabase.ScalarAsync(asA, Select, ("id", w.A))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asB, Select, ("id", w.A))).ShouldBe(0);
        (await PatientDatabase.ScalarAsync(asB, Select, ("id", w.ChildOfA))).ShouldBe(0);
        (await PatientDatabase.ScalarAsync(asB, "SELECT count(*) FROM \"Patients\"")).ShouldBe(2);
        (await PatientDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM \"Patients\"")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_TwoPatients_When_BModifiesOrDeletesAsRecordsOrAChildOfA_Then_NothingChanges()
    {
        var w = await SeedAsync();
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        (await PatientDatabase.ExecuteAsync(asB, Update, ("id", w.A))).ShouldBe(0);
        (await PatientDatabase.ExecuteAsync(asB, Update, ("id", w.ChildOfA))).ShouldBe(0);
        (await PatientDatabase.ExecuteAsync(asB, "DELETE FROM \"Patients\" WHERE \"Id\" = @id", ("id", w.A))).ShouldBe(0);
        (await PatientDatabase.ExecuteAsync(asB, "DELETE FROM \"Patients\" WHERE \"Id\" = @id", ("id", w.ChildOfA))).ShouldBe(0);
        (await w.Db.AdminScalarAsync("SELECT count(*) FROM \"Patients\" WHERE \"FirstName\" = 'Changed'")).ShouldBe(0);
        (await w.Db.AdminScalarAsync("SELECT count(*) FROM \"Patients\"")).ShouldBe(5);
    }

    [Fact]
    public async Task Given_ASubjectOnly_When_ReadingAndWriting_Then_OnlyTheRowOfThatSubjectIsReachable()
    {
        // Avant la résolution de l'identifiant (premier appel, jeton sans claim patient_id), seul le sub du jeton est connu.
        var w = await SeedAsync();
        await using var asSubjectA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, keycloakUserId: w.A.ToString());

        (await PatientDatabase.ScalarAsync(asSubjectA, Select, ("id", w.A))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asSubjectA, Select, ("id", w.B))).ShouldBe(0);
        (await PatientDatabase.ExecuteAsync(asSubjectA, Update, ("id", w.A))).ShouldBe(1);
        (await PatientDatabase.ExecuteAsync(asSubjectA, Update, ("id", w.B))).ShouldBe(0);
    }

    [Fact]
    public async Task Given_FirstCall_When_InsertingTheProfileOfTheSubject_Then_WithCheckAcceptsOnlyTheOwnSubject()
    {
        var w = await SeedAsync();
        var id = Guid.NewGuid();
        await using var asNew = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, id, "kc-new-subject");

        (await InsertAsync(asNew, id, "kc-new-subject", "N-1")).ShouldBe(1);
        (await Should.ThrowAsync<PostgresException>(() => InsertAsync(asNew, Guid.NewGuid(), "kc-someone-else", "N-2"))).SqlState.ShouldBe("42501");
        (await Should.ThrowAsync<PostgresException>(() => InsertAsync(asNew, Guid.NewGuid(), w.A.ToString(), "N-3"))).SqlState.ShouldBe("42501");
    }

    [Fact]
    public async Task Given_ADependentCreation_When_InsertingBeforeOrAfterTheLink_Then_BothOrdersPass()
    {
        var w = await SeedAsync();
        var dependent = Guid.NewGuid();
        var other = Guid.NewGuid();
        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A, w.A.ToString());

        // Personne sans compte sous le contexte d'un patient : acceptée avant le lien (ordre d'écriture indifférent) ; le responsable la lit après le lien.
        (await InsertAsync(asA, dependent, null, "D-1")).ShouldBe(1);
        (await PatientDatabase.ExecuteAsync(
            asA,
            "INSERT INTO \"Dependencies\" (\"Id\", \"GuardianPatientId\", \"DependentPatientId\", \"Relationship\", \"LegalRepresentative\", \"CreatedAt\") VALUES (gen_random_uuid(), @g, @d, 'parent', true, now())",
            ("g", w.A), ("d", dependent))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asA, Select, ("id", dependent))).ShouldBe(1);

        // Lien d'abord, puis la personne : le lien (responsable = A) passe, puis la personne passe aussi.
        (await PatientDatabase.ExecuteAsync(
            asA,
            "INSERT INTO \"Dependencies\" (\"Id\", \"GuardianPatientId\", \"DependentPatientId\", \"Relationship\", \"LegalRepresentative\", \"CreatedAt\") VALUES (gen_random_uuid(), @g, @d, 'parent', true, now())",
            ("g", w.A), ("d", other))).ShouldBe(1);
        (await InsertAsync(asA, other, null, "D-2")).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asA, Select, ("id", other))).ShouldBe(1);
    }

    [Fact]
    public async Task Given_NoPatientContext_When_InsertingAPerson_Then_TheDatabaseRefusesIt()
    {
        var w = await SeedAsync();
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        (await Should.ThrowAsync<PostgresException>(() => InsertAsync(anonymous, Guid.NewGuid(), null, "X-1"))).SqlState.ShouldBe("42501");
        (await Should.ThrowAsync<PostgresException>(() => InsertAsync(anonymous, Guid.NewGuid(), "kc-x", "X-2"))).SqlState.ShouldBe("42501");
    }

    [Fact]
    public async Task Given_GuardiansOfAChild_When_Reading_Then_EachReadsAndModifiesTheChildAndNoOneElseDoes()
    {
        var w = await SeedAsync();
        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        await using var asCo = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.CoGuardianOfA);
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        (await PatientDatabase.ScalarAsync(asA, Select, ("id", w.ChildOfA))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asCo, Select, ("id", w.ChildOfA))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(asB, Select, ("id", w.ChildOfA))).ShouldBe(0);
        (await PatientDatabase.ExecuteAsync(asA, Update, ("id", w.ChildOfA))).ShouldBe(1);
        (await PatientDatabase.ExecuteAsync(asB, Update, ("id", w.ChildOfA))).ShouldBe(0);
        // A ne lit pas l'enfant de B.
        (await PatientDatabase.ScalarAsync(asA, Select, ("id", w.ChildOfB))).ShouldBe(0);
    }

    [Fact]
    public async Task Given_PhoneOfAnotherAccount_When_SearchingByPhone_Then_OnlyTheIdentifierOfAnOccupyingAccountIsReturned()
    {
        var w = await SeedAsync();
        var pending = await w.Db.SeedPatientAsync("+2250700000009", status: "DeletionPending");
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        // B ne lit pas la fiche de A, mais la fonction lui donne l'identifiant du compte actif de ce numéro, et rien d'autre.
        (await PatientDatabase.ScalarAsync(asB, "SELECT count(*) FROM \"Patients\" WHERE \"PhoneNumber\" = '+2250700000001'")).ShouldBe(0);
        await using (var command = asB.CreateCommand())
        {
            command.CommandText = "SELECT patient_find_active_account_by_phone(@p)";
            command.Parameters.AddWithValue("p", "+2250700000001");
            (await command.ExecuteScalarAsync()).ShouldBe(w.A);
        }

        // Un compte en attente de suppression occupe encore son numéro (REV-13-005) : la fonction renvoie son identifiant, et lui seul.
        await using (var command = asB.CreateCommand())
        {
            command.CommandText = "SELECT patient_find_active_account_by_phone(@p)";
            command.Parameters.AddWithValue("p", "+2250700000009");
            (await command.ExecuteScalarAsync()).ShouldBe(pending);
        }

        var deleted = await w.Db.SeedPatientAsync("+2250700000008", status: "Deleted");
        foreach (var phone in new[] { "+2250799999999", "+2250700000008" })
        {
            await using var command = asB.CreateCommand();
            command.CommandText = "SELECT patient_find_active_account_by_phone(@p)";
            command.Parameters.AddWithValue("p", phone);
            (await command.ExecuteScalarAsync()).ShouldBe(DBNull.Value, $"phone {phone} must not reveal an account");
        }

        deleted.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Given_GuardianCandidateSearch_When_PhoneOfPendingOrDeletedAccount_Then_OnlyAnActiveAccountIsReturned()
    {
        // REV-13-007 : désigner un second responsable n'accepte que le statut « actif » ; l'identifiant seul est renvoyé, sans lire la fiche.
        var w = await SeedAsync();
        var pending = await w.Db.SeedPatientAsync("+2250700000009", status: "DeletionPending");
        await w.Db.SeedPatientAsync("+2250700000008", status: "Deleted");
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        async Task<object?> CandidateAsync(string phone)
        {
            await using var command = asB.CreateCommand();
            command.CommandText = "SELECT patient_find_guardian_candidate_by_phone(@p)";
            command.Parameters.AddWithValue("p", phone);
            return await command.ExecuteScalarAsync();
        }

        (await CandidateAsync("+2250700000001")).ShouldBe(w.A);
        (await CandidateAsync("+2250700000009")).ShouldBe(DBNull.Value, "a pending account must not be designated");
        (await CandidateAsync("+2250700000008")).ShouldBe(DBNull.Value);
        (await CandidateAsync("+2250799999999")).ShouldBe(DBNull.Value);
        pending.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Given_CoGuardianPendingDeletion_When_Asking_Then_OnlyACoGuardianOfTheCallerRevealsItsStatus()
    {
        var w = await SeedAsync();
        var pendingCo = await w.Db.SeedPatientAsync("+2250700000010", status: "DeletionPending");
        await w.Db.SeedDependencyAsync(pendingCo, w.ChildOfA);
        var pendingStranger = await w.Db.SeedPatientAsync("+2250700000011", status: "DeletionPending");
        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        async Task<object?> AskAsync(Npgsql.NpgsqlConnection connection, Guid id)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT patient_is_co_guardian_pending_deletion(@id)";
            command.Parameters.AddWithValue("id", id);
            return await command.ExecuteScalarAsync();
        }

        (await AskAsync(asA, pendingCo)).ShouldBe(true);
        (await AskAsync(asA, w.CoGuardianOfA)).ShouldBe(false, "an active co-guardian is not pending");
        (await AskAsync(asA, pendingStranger)).ShouldBe(false, "the status of an account that shares no dependent is never revealed");
        (await AskAsync(asB, pendingCo)).ShouldBe(false, "B shares no dependent with the pending account");
    }

    [Fact]
    public async Task Given_DependentWithTwoGuardians_When_EachGuardianAsksTheirNames_Then_BothSeeTheListWithSelfAndAStrangerSeesNothing()
    {
        // EVO-13-001 : la fonction SECURITY DEFINER lève la RLS de Patients pour le seul nom de l'autre responsable ; sans lien, rien n'est renvoyé.
        var w = await SeedAsync();
        var stranger = w.B;
        var pending = await w.Db.SeedPatientAsync("+2250700000012", status: "DeletionPending");
        var deleted = await w.Db.SeedPatientAsync("+2250700000013", status: "Deleted");
        await w.Db.SeedDependencyAsync(pending, w.ChildOfA, legalRepresentative: false);
        await w.Db.SeedDependencyAsync(deleted, w.ChildOfA, legalRepresentative: false);
        await using var asA = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.A);
        await using var asCo = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.CoGuardianOfA);
        await using var asStranger = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, stranger);
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        async Task<List<(string First, string Last, bool Legal, bool Self)>> GuardiansAsync(NpgsqlConnection connection)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT first_name, last_name, legal_representative, is_self FROM patient_dependent_guardians(@id)";
            command.Parameters.AddWithValue("id", w.ChildOfA);
            var rows = new List<(string, string, bool, bool)>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                rows.Add((reader.GetString(0), reader.GetString(1), reader.GetBoolean(2), reader.GetBoolean(3)));
            return rows;
        }

        var seenByA = await GuardiansAsync(asA);
        var seenByCo = await GuardiansAsync(asCo);

        // A, le co-responsable et le responsable en attente de suppression ; le compte supprimé (anonymisé) n'apparaît pas.
        seenByA.Count.ShouldBe(3);
        seenByCo.Count.ShouldBe(3);
        seenByA.Count(g => g.Self).ShouldBe(1);
        seenByCo.Count(g => g.Self).ShouldBe(1);
        seenByA.Single(g => g.Self).Legal.ShouldBeTrue();
        seenByA.ShouldAllBe(g => g.First == "Awa" && g.Last == "Test");
        seenByA.Count(g => !g.Legal).ShouldBe(1, "only the pending guardian is a caregiver here, and the deleted one is hidden");
        (await GuardiansAsync(asStranger)).ShouldBeEmpty();
        (await GuardiansAsync(anonymous)).ShouldBeEmpty();
        deleted.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Given_AccountPendingDeletion_When_AnotherAccountTakesItsPhone_Then_TheUniqueIndexRefusesIt()
    {
        var w = await SeedAsync();
        await w.Db.SeedPatientAsync("+2250700000007", status: "DeletionPending");

        // Active ou en attente, un compte occupe son numéro (REV-13-005) ; un compte supprimé le libère.
        await Should.ThrowAsync<Npgsql.PostgresException>(() => w.Db.SeedPatientAsync("+2250700000007"));
        await w.Db.SeedPatientAsync("+2250700000006", status: "Deleted");
        await w.Db.SeedPatientAsync("+2250700000006");
    }

    [Fact]
    public async Task Given_PatientNumbers_When_ReadingTheMaximumSequence_Then_TheFunctionSeesAllRowsAndReturnsAnIntegerOnly()
    {
        var w = await SeedAsync();
        await w.Db.SeedPatientAsync(number: "PAT-2026-00042");
        await w.Db.SeedPatientAsync(number: "PAT-2026-00007");
        await using var asB = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, w.B);

        (await PatientDatabase.ScalarAsync(asB, "SELECT patient_max_number_sequence('PAT-2026-%', 10)")).ShouldBe(42);
        (await PatientDatabase.ScalarAsync(asB, "SELECT patient_max_number_sequence('PAT-2099-%', 10)")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_NoSystemScope_When_ReadingPatients_Then_OnlyTheNamedScopeOpensAllRows()
    {
        var w = await SeedAsync();
        await using var withoutScope = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);
        await using var system = await PatientDatabase.OpenAsync(w.Db.AppConnectionString, system: true);

        (await PatientDatabase.ScalarAsync(withoutScope, "SELECT count(*) FROM \"Patients\"")).ShouldBe(0);
        (await PatientDatabase.ScalarAsync(system, "SELECT count(*) FROM \"Patients\"")).ShouldBe(5);
        (await PatientDatabase.ExecuteAsync(system, Update, ("id", w.A))).ShouldBe(1);
    }

    [Fact]
    public async Task Given_ForcedRls_When_ReadingTheSupportView_Then_ItStaysUsableAndExposesAccountsOnly()
    {
        var w = await SeedAsync();
        await using var anonymous = await PatientDatabase.OpenAsync(w.Db.AppConnectionString);

        // La vue s'exécute avec les droits de son propriétaire, que FORCE soumet aussi : la politique de lecture du propriétaire la maintient utilisable.
        (await PatientDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM support_patient_accounts")).ShouldBe(3);
        (await PatientDatabase.ScalarAsync(anonymous, "SELECT \"DependentsCount\" FROM support_patient_accounts WHERE \"PatientId\" = @id", ("id", w.A))).ShouldBe(1);
        (await PatientDatabase.ScalarAsync(anonymous, "SELECT count(*) FROM \"Patients\"")).ShouldBe(0);
    }

    [Fact]
    public async Task Given_TheMigratedDatabase_When_InspectingPatients_Then_RlsIsEnabledAndForcedWithTheFourNamedPolicies()
    {
        var w = await SeedAsync();

        (await w.Db.AdminScalarAsync("SELECT count(*) FROM pg_class WHERE relname = 'Patients' AND relrowsecurity AND relforcerowsecurity")).ShouldBe(1);
        (await w.Db.AdminScalarAsync("SELECT count(*) FROM pg_policies WHERE tablename = 'Patients' AND policyname IN ('patient_self_or_guardian', 'patient_dependent_creation', 'patient_system_access', 'patient_owner_read')")).ShouldBe(4);
    }

    private static Task<int> InsertAsync(NpgsqlConnection connection, Guid id, string? subject, string number) =>
        PatientDatabase.ExecuteAsync(
            connection,
            "INSERT INTO \"Patients\" (\"Id\", \"FirstName\", \"LastName\", \"DateOfBirth\", \"PatientNumber\", \"CreatedAt\", \"UpdatedAt\", \"Status\", \"KeycloakUserId\") VALUES (@id, 'Awa', 'Test', DATE '1990-01-01', @n, now(), now(), 'Active', @kc)",
            ("id", id), ("n", number), ("kc", (object?)subject ?? DBNull.Value));
}
