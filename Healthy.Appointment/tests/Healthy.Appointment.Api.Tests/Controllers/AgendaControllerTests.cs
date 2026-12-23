using Healthy.Appointment.Api.Controllers;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.GetAgenda;
using Healthy.Appointment.Application.Queries.GetAgendaResources;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Api.Tests.Controllers;

/// <summary>Tests unitaires de <see cref="AgendaController"/> (<c>getAgenda</c>) : liaison des paramètres en chaîne, codes de retour ; le handler est simulé (Moq).</summary>
public class AgendaControllerTests
{
    private readonly Mock<IQueryHandler<GetAgendaQuery, Result<AgendaResponse>>> _handler = new();

    [Theory]
    [InlineData("not-a-guid", null, "2026-12-21T00:00:00Z", "2026-12-28T00:00:00Z")]
    [InlineData(null, "x", "2026-12-21T00:00:00Z", "2026-12-28T00:00:00Z")]
    [InlineData(null, null, "yesterday-ish", "2026-12-28T00:00:00Z")]
    [InlineData(null, null, "2026-12-21T00:00:00Z", "tomorrow-ish")]
    public async Task Given_MalformedQueryParameter_When_ReadingTheAgenda_Then_BadRequestInvalidAgendaQuery(string? professionals, string? site, string from, string to)
    {
        var result = await new AgendaController().Get(_handler.Object, professionals, site, from, to, CancellationToken.None);

        var problem = result.ShouldBeOfType<ObjectResult>();
        problem.StatusCode.ShouldBe(400);
        ((ProblemDetails)problem.Value!).Extensions["code"].ShouldBe("appointment.invalid_agenda_query");
        _handler.Verify(h => h.HandleAsync(It.IsAny<GetAgendaQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_CommaSeparatedProfessionalsAndWindow_When_ReadingTheAgenda_Then_QueryIsParsedAndForwarded()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        GetAgendaQuery? captured = null;
        _handler.Setup(h => h.HandleAsync(It.IsAny<GetAgendaQuery>(), It.IsAny<CancellationToken>()))
            .Callback<GetAgendaQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(Result.Success(new AgendaResponse(DateTime.UtcNow, DateTime.UtcNow, [], [], [])));

        var result = await new AgendaController().Get(_handler.Object, $"{first}, {second}", null, "2026-12-21T08:00:00Z", "2026-12-22T08:00:00+01:00", CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        captured!.ProfessionalIds.ShouldBe([first, second]);
        captured.From.ShouldBe(new DateTime(2026, 12, 21, 8, 0, 0, DateTimeKind.Utc));
        captured.To.ShouldBe(new DateTime(2026, 12, 22, 7, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Given_MissingBounds_When_ReadingTheAgenda_Then_HandlerAnswersInvalidAgendaQuery()
    {
        _handler.Setup(h => h.HandleAsync(It.IsAny<GetAgendaQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AgendaResponse>(Error.Validation("appointment.invalid_agenda_query", "x")));

        var result = await new AgendaController().Get(_handler.Object, null, null, null, null, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
        _handler.Verify(h => h.HandleAsync(It.Is<GetAgendaQuery>(q => q.From == null && q.To == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_ForbiddenAgenda_When_Reading_Then_Forbidden()
    {
        _handler.Setup(h => h.HandleAsync(It.IsAny<GetAgendaQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AgendaResponse>(Error.Forbidden("appointment.agenda_not_allowed", "x")));

        var result = await new AgendaController().Get(_handler.Object, null, null, "2026-12-21T00:00:00Z", "2026-12-28T00:00:00Z", CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(403);
    }

    [Fact]
    public async Task Given_MalformedProfessionalId_When_ReadingResources_Then_BadRequestInvalidAgendaQuery()
    {
        var handler = new Mock<IQueryHandler<GetAgendaResourcesQuery, Result<AgendaResourcesResponse>>>();

        var result = await new AgendaController().GetResources(handler.Object, "nope", CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
        handler.Verify(h => h.HandleAsync(It.IsAny<GetAgendaResourcesQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ProfessionalId_When_ReadingResources_Then_QueryIsForwardedAndResourcesReturned()
    {
        var professional = Guid.NewGuid();
        var handler = new Mock<IQueryHandler<GetAgendaResourcesQuery, Result<AgendaResourcesResponse>>>();
        handler.Setup(h => h.HandleAsync(It.Is<GetAgendaResourcesQuery>(q => q.ProfessionalId == professional), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AgendaResourcesResponse([], [], [])));

        var result = await new AgendaController().GetResources(handler.Object, professional.ToString(), CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task Given_HandlerForbids_When_ReadingResources_Then_Forbidden()
    {
        var handler = new Mock<IQueryHandler<GetAgendaResourcesQuery, Result<AgendaResourcesResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetAgendaResourcesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AgendaResourcesResponse>(Error.Forbidden("appointment.agenda_not_allowed", "x")));

        var result = await new AgendaController().GetResources(handler.Object, null, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(403);
    }
}
