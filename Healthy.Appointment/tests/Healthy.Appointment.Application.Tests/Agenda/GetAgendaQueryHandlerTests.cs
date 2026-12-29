using Healthy.Appointment.Application.Queries.GetAgenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>CT-15-009 : agenda de la période (plages, blocages, rendez-vous vides), droits par rôle (RG-047, POL-153), fenêtre bornée à 42 jours, heures d'Abidjan.</summary>
public sealed class GetAgendaQueryHandlerTests
{
    // Lundi 2026-12-21 00:00 UTC.
    private static readonly DateTime Monday = new(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);

    private readonly AgendaWorld _world = new();

    private GetAgendaQueryHandler Handler(Guid establishment, TestUser user) =>
        new(_world.AccessFor(establishment, user), _world.Repository, new FakeAppointmentRepository(_world.Context), _world.Options, _world.Clock);

    private TestUser Practitioner => new(_world.Professional, "practitioner");

    private GetAgendaQuery Week(params Guid[] professionals) => new(professionals.Length == 0 ? null : professionals, null, Monday, Monday.AddDays(7));

    [Fact]
    public async Task Given_RulesAndBlocks_When_PractitionerReadsTheWeek_Then_DatedAvailabilityAndBlocksAreReturnedAndAppointmentsAreEmpty()
    {
        var online = _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);
        var offline = _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "14:00", "18:00", [_world.Act30], online: false);
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateBlock(_world.Clinic, _world.Professional, Monday.AddHours(9), Monday.AddHours(10), "Congrès").Value);

        var result = await Handler(_world.Clinic, Practitioner).HandleAsync(Week(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.From.ShouldBe(Monday);
        result.Value.Availability.Select(a => (a.RuleId, a.OnlineBooking, a.Start.Hour)).ShouldBe([(online.Id, true, 8), (offline.Id, false, 14)]);
        result.Value.Blocks.Single().Reason.ShouldBe("Congrès");
        result.Value.Appointments.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_RulesOfAnotherEstablishment_When_Reading_Then_NothingOfItIsRevealed()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "12:00", [_world.Act30]);
        _world.AddRule(_world.Cabinet, _world.CabinetSite, 1, "14:00", "18:00", [_world.Act30]);
        _world.Repository.AllOccupied.Add(OccupiedSlot.CreateBlock(_world.Cabinet, _world.Professional, Monday.AddHours(15), Monday.AddHours(16), null).Value);

        var result = await Handler(_world.Clinic, Practitioner).HandleAsync(Week(), CancellationToken.None);

        result.Value.Availability.Single().SiteId.ShouldBe(_world.ClinicSite);
        result.Value.Blocks.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_SiteFilter_When_Reading_Then_OnlyThatSiteAvailabilityIsReturned()
    {
        var otherSite = Guid.NewGuid();
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "09:00", [_world.Act30]);
        _world.AddRule(_world.Clinic, otherSite, 2, "08:00", "09:00", [_world.Act30]);

        var result = await Handler(_world.Clinic, Practitioner).HandleAsync(Week() with { SiteId = otherSite }, CancellationToken.None);

        result.Value.Availability.Single().SiteId.ShouldBe(otherSite);
    }

    [Fact]
    public async Task Given_Colleague_When_PractitionerAsksForHisAgenda_Then_Forbidden()
    {
        var result = await Handler(_world.Clinic, Practitioner).HandleAsync(Week(_world.Colleague), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.agenda_not_allowed");
        result.Error.Category.ShouldBe(ErrorCategory.Forbidden);
    }

    [Fact]
    public async Task Given_ProfessionalOutsideTheEstablishment_When_Asked_Then_NotFound()
    {
        var stranger = Guid.NewGuid();

        var asPractitioner = await Handler(_world.Clinic, Practitioner).HandleAsync(Week(stranger), CancellationToken.None);
        var asSecretary = await Handler(_world.Clinic, new TestUser(null, "secretary")).HandleAsync(Week(stranger), CancellationToken.None);

        asPractitioner.Error.Code.ShouldBe("appointment.professional_not_found");
        asSecretary.Error.Code.ShouldBe("appointment.professional_not_found");
    }

    [Theory]
    [InlineData("secretary")]
    [InlineData("reception")]
    [InlineData("establishment_admin")]
    public async Task Given_FrontDeskRole_When_ReadingWithoutProfessionals_Then_AllPractitionersOfTheEstablishmentAreReturned(string role)
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "09:00", [_world.Act30]);
        var colleagueRule = AvailabilityRule.Create(_world.Clinic, _world.Colleague, _world.ClinicSite, 2, new TimeOnly(8, 0), new TimeOnly(9, 0), [_world.Act30], true, null, null).Value;
        _world.Repository.AllRules.Add(colleagueRule);

        var result = await Handler(_world.Clinic, new TestUser(null, role)).HandleAsync(Week(), CancellationToken.None);

        result.Value.Availability.Select(a => a.ProfessionalId).Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public async Task Given_Secretary_When_ReadingTwoNamedPractitioners_Then_OnlyTheirAgendasAreReturned()
    {
        _world.AddRule(_world.Clinic, _world.ClinicSite, 1, "08:00", "09:00", [_world.Act30]);
        var third = Guid.NewGuid();
        _world.Repository.AllMemberships.Add(AgendaPractitioner.Create(Guid.NewGuid(), _world.Clinic, third, ["practitioner"], "active", AgendaWorld.Now));
        _world.Repository.AllRules.Add(AvailabilityRule.Create(_world.Clinic, third, _world.ClinicSite, 1, new TimeOnly(8, 0), new TimeOnly(9, 0), [_world.Act30], true, null, null).Value);

        var result = await Handler(_world.Clinic, new TestUser(null, "secretary")).HandleAsync(Week(_world.Professional), CancellationToken.None);

        result.Value.Availability.Single().ProfessionalId.ShouldBe(_world.Professional);
    }

    [Fact]
    public async Task Given_Replacement_When_ReadingOwnAndColleagueAgenda_Then_OwnIsServedAndColleagueIsForbidden()
    {
        var replacement = new TestUser(_world.Professional, "replacement");

        var own = await Handler(_world.Clinic, replacement).HandleAsync(Week(), CancellationToken.None);
        var ownExplicit = await Handler(_world.Clinic, replacement).HandleAsync(Week(_world.Professional), CancellationToken.None);
        var colleague = await Handler(_world.Clinic, replacement).HandleAsync(Week(_world.Colleague), CancellationToken.None);

        own.IsSuccess.ShouldBeTrue();
        ownExplicit.IsSuccess.ShouldBeTrue();
        colleague.Error.Code.ShouldBe("appointment.agenda_not_allowed");
    }

    [Fact]
    public async Task Given_UserWithoutAnAgendaRole_When_Reading_Then_Forbidden()
    {
        var result = await Handler(_world.Clinic, new TestUser(Guid.NewGuid(), "billing")).HandleAsync(Week(), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.agenda_not_allowed");
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Given_MissingBound_When_Reading_Then_InvalidAgendaQuery(bool missingFrom, bool missingTo)
    {
        var query = new GetAgendaQuery(null, null, missingFrom ? null : Monday, missingTo ? null : Monday.AddDays(7));

        var result = await Handler(_world.Clinic, Practitioner).HandleAsync(query, CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_agenda_query");
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public async Task Given_InvertedWindow_When_Reading_Then_InvalidAgendaQuery()
    {
        var result = await Handler(_world.Clinic, Practitioner).HandleAsync(new GetAgendaQuery(null, null, Monday.AddDays(7), Monday), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.invalid_agenda_query");
    }

    [Fact]
    public async Task Given_WindowOf42And43Days_When_Reading_Then_FortyTwoIsAcceptedAndFortyThreeRefused()
    {
        var accepted = await Handler(_world.Clinic, Practitioner).HandleAsync(new GetAgendaQuery(null, null, Monday, Monday.AddDays(42)), CancellationToken.None);
        var refused = await Handler(_world.Clinic, Practitioner).HandleAsync(new GetAgendaQuery(null, null, Monday, Monday.AddDays(43)), CancellationToken.None);

        accepted.IsSuccess.ShouldBeTrue();
        refused.Error.Code.ShouldBe("appointment.invalid_agenda_query");
    }
}
