using Healthy.Appointment.Application.Queries.GetAgendaResources;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>Ressources de l'agenda (<c>getAgendaResources</c>, POL-153) : portée par rôle, sites actifs, praticiens non suspendus, actes non supprimés, rien d'un autre établissement.</summary>
public sealed class GetAgendaResourcesQueryHandlerTests
{
    private readonly AgendaWorld _world = new();

    private GetAgendaResourcesQueryHandler Handler(Guid establishment, TestUser user)
    {
        _world.Repository.AllStates.Add(NamedState(_world.Professional, "Aya Konate"));
        _world.Repository.AllStates.Add(NamedState(_world.Colleague, "Bakary Diallo"));
        return new GetAgendaResourcesQueryHandler(_world.AccessFor(establishment, user), _world.Repository, _world.Clock);
    }

    private static ProfessionalState NamedState(Guid id, string name)
    {
        var state = ProfessionalState.Create(id);
        state.ApplyProfile(name, AgendaWorld.Now);
        return state;
    }

    [Theory]
    [InlineData("secretary")]
    [InlineData("reception")]
    [InlineData("establishment_admin")]
    public async Task Given_FrontDeskRole_When_ReadingResources_Then_WholeEstablishmentIsReturned(string role)
    {
        var result = await Handler(_world.Clinic, new TestUser(null, role)).HandleAsync(new GetAgendaResourcesQuery(null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Practitioners.Select(p => p.DisplayName).ShouldBe(["Aya Konate", "Bakary Diallo"]);
        result.Value.Sites.Single().Id.ShouldBe(_world.ClinicSite);
        result.Value.Acts.Select(a => (a.DurationMinutes, a.ProfessionalId)).ShouldBe([(30, _world.Professional), (45, _world.Professional)], ignoreOrder: true);
    }

    [Theory]
    [InlineData("practitioner")]
    [InlineData("replacement")]
    public async Task Given_PractitionerOrReplacement_When_ReadingResources_Then_OnlyHimselfAndHisActsAreReturned(string role)
    {
        var result = await Handler(_world.Clinic, new TestUser(_world.Professional, role)).HandleAsync(new GetAgendaResourcesQuery(null), CancellationToken.None);

        result.Value.Practitioners.Single().ProfessionalId.ShouldBe(_world.Professional);
        result.Value.Acts.ShouldAllBe(a => a.ProfessionalId == _world.Professional);
    }

    [Fact]
    public async Task Given_Colleague_When_PractitionerAsksForHisResources_Then_ForbiddenAndStranger_NotFound()
    {
        var handler = Handler(_world.Clinic, new TestUser(_world.Professional, "practitioner"));

        var colleague = await handler.HandleAsync(new GetAgendaResourcesQuery(_world.Colleague), CancellationToken.None);
        var stranger = await handler.HandleAsync(new GetAgendaResourcesQuery(Guid.NewGuid()), CancellationToken.None);

        colleague.Error.Code.ShouldBe("appointment.agenda_not_allowed");
        colleague.Error.Category.ShouldBe(ErrorCategory.Forbidden);
        stranger.Error.Code.ShouldBe("appointment.professional_not_found");
    }

    [Fact]
    public async Task Given_SecretaryFiltersOnOnePractitioner_When_ReadingResources_Then_OnlyHisActsAndHimselfAreReturned()
    {
        _world.Repository.AllActs.Add(AgendaAct.Create(Guid.NewGuid(), _world.Clinic, _world.Colleague, "Bilan", 20, false, false, AgendaWorld.Now));

        var result = await Handler(_world.Clinic, new TestUser(null, "secretary")).HandleAsync(new GetAgendaResourcesQuery(_world.Colleague), CancellationToken.None);

        result.Value.Practitioners.Single().ProfessionalId.ShouldBe(_world.Colleague);
        result.Value.Acts.Single().ShouldSatisfyAllConditions(a => a.Label.ShouldBe("Bilan"), a => a.OnlineBooking.ShouldBeFalse());
    }

    [Fact]
    public async Task Given_InactiveSiteSuspendedPractitionerAndDeletedAct_When_ReadingResources_Then_TheyAreLeftOut()
    {
        _world.Repository.AllSites.Add(AgendaSite.Create(Guid.NewGuid(), _world.Clinic, "Ancien site", false, AgendaWorld.Now));
        _world.Repository.AllStates.Add(ProfessionalState.Create(Guid.NewGuid()));
        _world.Repository.AllActs.Add(AgendaAct.Create(Guid.NewGuid(), _world.Clinic, _world.Professional, "Supprimé", 10, true, true, AgendaWorld.Now));
        var handler = Handler(_world.Clinic, new TestUser(null, "secretary"));
        _world.Repository.AllStates.Single(s => s.Id == _world.Colleague).ApplySuspension(null, AgendaWorld.Now);

        var result = await handler.HandleAsync(new GetAgendaResourcesQuery(null), CancellationToken.None);

        result.Value.Sites.Single().Name.ShouldBe("Site");
        result.Value.Practitioners.Single().ProfessionalId.ShouldBe(_world.Professional);
        result.Value.Acts.ShouldNotContain(a => a.Label == "Supprimé");
    }

    [Fact]
    public async Task Given_AnotherEstablishmentActive_When_ReadingResources_Then_NothingOfTheFirstIsRevealed()
    {
        var result = await Handler(_world.Cabinet, new TestUser(null, "secretary")).HandleAsync(new GetAgendaResourcesQuery(null), CancellationToken.None);

        result.Value.Sites.Single().Id.ShouldBe(_world.CabinetSite);
        result.Value.Acts.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_UserWithoutAnAgendaRole_When_ReadingResources_Then_Forbidden()
    {
        var result = await Handler(_world.Clinic, new TestUser(Guid.NewGuid(), "billing")).HandleAsync(new GetAgendaResourcesQuery(null), CancellationToken.None);

        result.Error.Code.ShouldBe("appointment.agenda_not_allowed");
    }
}
