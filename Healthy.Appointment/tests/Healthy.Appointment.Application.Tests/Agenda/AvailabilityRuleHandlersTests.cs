using Healthy.Appointment.Application.Commands.CreateAvailabilityRule;
using Healthy.Appointment.Application.Commands.DeleteAvailabilityRule;
using Healthy.Appointment.Application.Commands.UpdateAvailabilityRule;
using Healthy.Appointment.Application.Queries.ListAvailabilityRules;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>CT-15-001, 004, 009 : création, modification, suppression et lecture des plages (chevauchement entre établissements, références, droits).</summary>
public sealed class AvailabilityRuleHandlersTests
{
    private readonly AgendaWorld _world = new();

    private CreateAvailabilityRuleCommandHandler Creator(Guid establishment, TestUser user) =>
        new(_world.AccessFor(establishment, user), _world.Repository, _world.Windows, _world.Lock, _world.Context, _world.UnitOfWork, _world.Clock, _world.Recalculator);

    private UpdateAvailabilityRuleCommandHandler Updater(Guid establishment, TestUser user) =>
        new(_world.AccessFor(establishment, user), _world.Repository, _world.Windows, _world.Lock, _world.Context, _world.UnitOfWork, _world.Clock, _world.Recalculator);

    private TestUser Practitioner => new(_world.Professional, "practitioner");

    private CreateAvailabilityRuleCommand Command(
        string start = "08:00", string end = "12:00", int weekday = 1, Guid? site = null, Guid[]? acts = null, DateOnly? from = null, DateOnly? to = null, bool online = true) =>
        new(_world.Professional, site ?? _world.ClinicSite, weekday, start, end, acts ?? [_world.Act30], online, from, to);

    [Fact]
    public async Task Given_ValidRule_When_Created_Then_ItIsStoredUnderTheLockAndSerialized()
    {
        var result = await Creator(_world.Clinic, Practitioner).HandleAsync(Command(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.StartTime.ShouldBe("08:00");
        result.Value.EndTime.ShouldBe("12:00");
        result.Value.OnlineBooking.ShouldBeTrue();
        result.Value.EstablishmentId.ShouldBe(_world.Clinic);
        _world.Repository.AllRules.Count.ShouldBe(1);
        _world.UnitOfWork.Saves.ShouldBe(1);
        _world.Lock.Acquired.ShouldBe(1);
        _world.Lock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task Given_OverlapInAnotherEstablishment_When_Created_Then_ConflictWithoutRevealingTheOtherEstablishment()
    {
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 1, "08:00", "12:00", [_world.Act30]);

        var result = await Creator(_world.Clinic, Practitioner).HandleAsync(Command(start: "11:00", end: "13:00"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("appointment.availability_overlap");
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
        var conflicts = result.Error.Extensions["conflicts"].ShouldNotBeNull();
        var json = System.Text.Json.JsonSerializer.Serialize(conflicts);
        json.ShouldContain("\"sameEstablishment\":false");
        json.ShouldContain("\"startTime\":\"08:00\"");
        json.ShouldNotContain(_world.Cabinet.ToString());
        _world.Repository.AllRules.Count.ShouldBe(1);
        _world.Lock.Released.ShouldBe(1);
    }

    [Fact]
    public async Task Given_OverlapInTheSameEstablishment_When_Created_Then_ConflictFlaggedSameEstablishment()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);

        var result = await Creator(_world.Clinic, Practitioner).HandleAsync(Command(start: "10:00", end: "11:00"), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.availability_overlap");
        System.Text.Json.JsonSerializer.Serialize(result.Error.Extensions["conflicts"]).ShouldContain("\"sameEstablishment\":true");
    }

    [Fact]
    public async Task Given_AdjacentRule_When_Created_Then_Accepted()
    {
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 1, "08:00", "12:00", [_world.Act30]);

        var result = await Creator(_world.Clinic, Practitioner).HandleAsync(Command(start: "12:00", end: "14:00"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_DisjointValidities_When_Created_Then_Accepted()
    {
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 1, "08:00", "12:00", [_world.Act30], from: new DateOnly(2026, 1, 1), to: new DateOnly(2026, 12, 31));

        var result = await Creator(_world.Clinic, Practitioner).HandleAsync(Command(start: "08:00", end: "12:00", from: new DateOnly(2027, 1, 1)), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_OtherWeekday_When_Created_Then_Accepted()
    {
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 1, "08:00", "12:00", [_world.Act30]);

        var result = await Creator(_world.Clinic, Practitioner).HandleAsync(Command(weekday: 2), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData("12:00", "08:00")]
    [InlineData("08:00", "08:00")]
    [InlineData("8h", "12:00")]
    [InlineData(null, "12:00")]
    public async Task Given_InvalidTimes_When_Created_Then_InvalidAvailabilityRule(string? start, string end)
    {
        var result = await Creator(_world.Clinic, Practitioner).HandleAsync(Command() with { StartTime = start, EndTime = end }, CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_availability_rule");
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        _world.Lock.Acquired.ShouldBe(0);
    }

    [Fact]
    public async Task Given_WeekdayOutOfRangeOrNoAct_When_Created_Then_InvalidAvailabilityRule()
    {
        var handler = Creator(_world.Clinic, Practitioner);

        (await handler.HandleAsync(Command(weekday: 8), CancellationToken.None)).Error.Code.ShouldBe("appointment.invalid_availability_rule");
        (await handler.HandleAsync(Command(acts: []), CancellationToken.None)).Error.Code.ShouldBe("appointment.invalid_availability_rule");
        (await handler.HandleAsync(Command(from: new DateOnly(2027, 2, 1), to: new DateOnly(2027, 1, 1)), CancellationToken.None)).Error.Code.ShouldBe("appointment.invalid_availability_rule");
    }

    [Fact]
    public async Task Given_ActOfAnotherPractitionerUnknownSiteOrSuspension_When_Created_Then_InvalidAvailabilityRule()
    {
        var foreignAct = Guid.NewGuid();
        _world.Repository.AllActs.Add(Healthy.Appointment.Domain.Agenda.AgendaAct.Create(foreignAct, _world.Clinic, _world.Colleague, "Autre", 30, true, false, AgendaWorld.Now));
        var handler = Creator(_world.Clinic, Practitioner);

        (await handler.HandleAsync(Command(acts: [foreignAct]), CancellationToken.None)).Error.Code.ShouldBe("appointment.invalid_availability_rule");
        (await handler.HandleAsync(Command(site: _world.CabinetSite), CancellationToken.None)).Error.Code.ShouldBe("appointment.invalid_availability_rule");
        (await handler.HandleAsync(Command(acts: [Guid.NewGuid()]), CancellationToken.None)).Error.Code.ShouldBe("appointment.invalid_availability_rule");

        var state = Healthy.Appointment.Domain.Agenda.ProfessionalState.Create(_world.Professional);
        state.ApplySuspension(null, AgendaWorld.Now);
        _world.Repository.AllStates.Add(state);
        (await handler.HandleAsync(Command(), CancellationToken.None)).Error.Code.ShouldBe("appointment.invalid_availability_rule");
    }

    [Fact]
    public async Task Given_ProfessionalOfAnotherEstablishment_When_Created_Then_NotFound()
    {
        var stranger = Guid.NewGuid();
        var secretary = new TestUser(null, "secretary");

        var result = await Creator(_world.Clinic, secretary).HandleAsync(Command() with { ProfessionalId = stranger }, CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.professional_not_found");
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task Given_PractitionerActingOnAColleague_When_Created_Then_Forbidden()
    {
        var result = await Creator(_world.Clinic, new TestUser(_world.Colleague, "practitioner")).HandleAsync(Command(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.agenda_not_allowed");
        result.Error.Category.ShouldBe(ErrorCategory.Forbidden);
    }

    [Theory]
    [InlineData("secretary")]
    [InlineData("establishment_admin")]
    public async Task Given_SecretaryOrAdministrator_When_CreatedForAPractitioner_Then_Accepted(string role)
    {
        var result = await Creator(_world.Clinic, new TestUser(null, role)).HandleAsync(Command(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_RuleUpdatedWithoutChangingItsHours_When_Updated_Then_ItDoesNotConflictWithItself()
    {
        var rule = _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);
        var command = new UpdateAvailabilityRuleCommand(rule.Id, _world.Professional, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30, _world.Act45], false, null, null);

        var result = await Updater(_world.Clinic, Practitioner).HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        rule.OnlineBooking.ShouldBeFalse();
        rule.ActIds.Count.ShouldBe(2);
        _world.UnitOfWork.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task Given_UpdateOverlappingAnotherEstablishment_When_Updated_Then_ConflictAndRuleUnchanged()
    {
        var rule = _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "14:00", "16:00", [_world.Act30]);
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 1, "08:00", "12:00", [_world.Act30]);
        var command = new UpdateAvailabilityRuleCommand(rule.Id, _world.Professional, _world.ClinicSite, 1, "10:00", "15:00", [_world.Act30], true, null, null);

        var result = await Updater(_world.Clinic, Practitioner).HandleAsync(command, CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.availability_overlap");
        rule.StartTime.ShouldBe(new TimeOnly(14, 0));
        _world.UnitOfWork.Saves.ShouldBe(0);
    }

    [Fact]
    public async Task Given_UnknownOrForeignRule_When_UpdatedOrDeleted_Then_NotFound()
    {
        var foreign = _world.AddRule(_world.Cabinet, _world.CabinetSite, 1, "08:00", "12:00", [_world.Act30]);
        var update = new UpdateAvailabilityRuleCommand(foreign.Id, _world.Professional, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30], true, null, null);

        (await Updater(_world.Clinic, Practitioner).HandleAsync(update, CancellationToken.None)).Error.Code.ShouldBe("appointment.availability_rule_not_found");

        var deleter = new DeleteAvailabilityRuleCommandHandler(_world.AccessFor(_world.Clinic, Practitioner), _world.Repository, _world.UnitOfWork, _world.Recalculator);
        (await deleter.HandleAsync(new DeleteAvailabilityRuleCommand(foreign.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.availability_rule_not_found");
    }

    [Fact]
    public async Task Given_AColleagueOfTheSameEstablishment_When_UpdatingARuleOfAnotherPractitioner_Then_Forbidden()
    {
        var rule = _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);
        var command = new UpdateAvailabilityRuleCommand(rule.Id, _world.Professional, _world.ClinicSite, 1, "09:00", "12:00", [_world.Act30], true, null, null);

        var result = await Updater(_world.Clinic, new TestUser(_world.Colleague, "practitioner")).HandleAsync(command, CancellationToken.None);

        result.Error.Category.ShouldBe(ErrorCategory.Forbidden);
        rule.StartTime.ShouldBe(new TimeOnly(8, 0));
        _world.UnitOfWork.Saves.ShouldBe(0);
    }

    [Theory]
    [InlineData("8h", "12:00", "1")]
    [InlineData("12:00", "08:00", "1")]
    [InlineData("08:00", "12:00", "unknown-site")]
    [InlineData("08:00", "12:00", "unknown-act")]
    public async Task Given_InvalidContent_When_Updated_Then_InvalidAvailabilityRuleAndRuleUnchanged(string start, string end, string flaw)
    {
        var rule = _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);
        var site = flaw == "unknown-site" ? Guid.NewGuid() : _world.ClinicSite;
        var acts = flaw == "unknown-act" ? new[] { Guid.NewGuid() } : [_world.Act30];
        var command = new UpdateAvailabilityRuleCommand(rule.Id, _world.Professional, site, 1, start, end, acts, true, null, null);

        var result = await Updater(_world.Clinic, Practitioner).HandleAsync(command, CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_availability_rule");
        rule.StartTime.ShouldBe(new TimeOnly(8, 0));
        _world.UnitOfWork.Saves.ShouldBe(0);
        _world.Lock.Released.ShouldBe(_world.Lock.Acquired);
    }

    [Fact]
    public async Task Given_RuleChangingPractitioner_When_Updated_Then_InvalidAvailabilityRule()
    {
        var rule = _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);
        var command = new UpdateAvailabilityRuleCommand(rule.Id, _world.Colleague, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30], true, null, null);

        var result = await Updater(_world.Clinic, Practitioner).HandleAsync(command, CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_availability_rule");
    }

    [Fact]
    public async Task Given_OwnRule_When_Deleted_Then_RemovedAndAColleagueIsForbidden()
    {
        var rule = _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);

        var forbidden = new DeleteAvailabilityRuleCommandHandler(_world.AccessFor(_world.Clinic, new TestUser(_world.Colleague, "practitioner")), _world.Repository, _world.UnitOfWork, _world.Recalculator);
        (await forbidden.HandleAsync(new DeleteAvailabilityRuleCommand(rule.Id), CancellationToken.None)).Error.Code.ShouldBe("appointment.agenda_not_allowed");
        _world.Repository.AllRules.Count.ShouldBe(1);

        var deleter = new DeleteAvailabilityRuleCommandHandler(_world.AccessFor(_world.Clinic, Practitioner), _world.Repository, _world.UnitOfWork, _world.Recalculator);
        (await deleter.HandleAsync(new DeleteAvailabilityRuleCommand(rule.Id), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        _world.Repository.AllRules.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_RulesOfTwoEstablishments_When_ListedByAPractitionerWithoutFilter_Then_OnlyHisRulesOfTheActiveEstablishment()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 2, "08:00", "12:00", [_world.Act30]);

        var handler = new ListAvailabilityRulesQueryHandler(_world.AccessFor(_world.Clinic, Practitioner), _world.Repository);
        var result = await handler.HandleAsync(new ListAvailabilityRulesQuery(null, null), CancellationToken.None);

        result.Value.Count.ShouldBe(1);
        result.Value[0].Weekday.ShouldBe(1);
    }

    [Fact]
    public async Task Given_Colleague_When_ListedByAPractitioner_Then_ForbiddenButTheSecretaryReadsAll()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);

        var practitioner = new ListAvailabilityRulesQueryHandler(_world.AccessFor(_world.Clinic, new TestUser(_world.Colleague, "practitioner")), _world.Repository);
        (await practitioner.HandleAsync(new ListAvailabilityRulesQuery(_world.Professional, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.agenda_not_allowed");

        var secretary = new ListAvailabilityRulesQueryHandler(_world.AccessFor(_world.Clinic, new TestUser(null, "secretary")), _world.Repository);
        (await secretary.HandleAsync(new ListAvailabilityRulesQuery(null, null), CancellationToken.None)).Value.Count.ShouldBe(1);
        (await secretary.HandleAsync(new ListAvailabilityRulesQuery(Guid.NewGuid(), null), CancellationToken.None)).Error.Code.ShouldBe("appointment.professional_not_found");
    }

    [Fact]
    public async Task Given_ReplacementRole_When_ListedForAColleague_Then_ForbiddenAndOwnAgendaOnly()
    {
        var replacement = new ListAvailabilityRulesQueryHandler(_world.AccessFor(_world.Clinic, new TestUser(_world.Professional, "replacement")), _world.Repository);

        (await replacement.HandleAsync(new ListAvailabilityRulesQuery(null, null), CancellationToken.None)).Error.Code.ShouldBe("appointment.agenda_not_allowed");
    }

    [Fact]
    public void Given_EmptyIdentifiers_When_Validated_Then_Rejected()
    {
        new UpdateAvailabilityRuleCommandValidator().Validate(new UpdateAvailabilityRuleCommand(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), 1, "08:00", "12:00", [], true, null, null)).IsValid.ShouldBeFalse();
        new DeleteAvailabilityRuleCommandValidator().Validate(new DeleteAvailabilityRuleCommand(Guid.Empty)).IsValid.ShouldBeFalse();
        new DeleteAvailabilityRuleCommandValidator().Validate(new DeleteAvailabilityRuleCommand(Guid.NewGuid())).IsValid.ShouldBeTrue();
    }
}
