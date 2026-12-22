using Asp.Versioning;
using Healthy.Appointment.Api.Contracts;
using Healthy.Appointment.Api.Controllers;
using Healthy.Appointment.Application.Commands.BlockSlots;
using Healthy.Appointment.Application.Commands.CreateAvailabilityRule;
using Healthy.Appointment.Application.Commands.DeleteAvailabilityRule;
using Healthy.Appointment.Application.Commands.UnblockSlots;
using Healthy.Appointment.Application.Commands.UpdateAvailabilityRule;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.ListAvailabilityRules;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Api.Tests.Controllers;

/// <summary>Chemins de succès et d'échec des contrôleurs de plages et de blocages : codes HTTP, en-tête de localisation, transmission des paramètres aux handlers (simulés).</summary>
public class AgendaControllersFlowTests
{
    private static readonly Guid Professional = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid Act = Guid.NewGuid();

    private static AvailabilityRuleResponse RuleResponse(Guid? id = null) =>
        new(id ?? Guid.NewGuid(), Guid.NewGuid(), Professional, Site, 1, "08:00", "12:00", [Act], true, null, null);

    private static AvailabilityRuleRequest RuleRequest() => new(Professional, Site, 1, "08:00", "12:00", [Act], false, new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30));

    private static T WithHttpContext<T>(T controller) where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().AddApiVersioning().Services.BuildServiceProvider() } };
        return controller;
    }

    [Fact]
    public async Task Given_RulesOfAPractitioner_When_Listing_Then_FiltersAreForwardedAndRulesReturned()
    {
        var handler = new Mock<IQueryHandler<ListAvailabilityRulesQuery, Result<IReadOnlyList<AvailabilityRuleResponse>>>>();
        ListAvailabilityRulesQuery? captured = null;
        handler.Setup(h => h.HandleAsync(It.IsAny<ListAvailabilityRulesQuery>(), It.IsAny<CancellationToken>()))
            .Callback<ListAvailabilityRulesQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(Result.Success<IReadOnlyList<AvailabilityRuleResponse>>([RuleResponse()]));

        var result = await new AvailabilityRulesController().List(handler.Object, Professional, Site, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeAssignableTo<IReadOnlyList<AvailabilityRuleResponse>>()!.Count.ShouldBe(1);
        captured.ShouldBe(new ListAvailabilityRulesQuery(Professional, Site));
    }

    [Fact]
    public async Task Given_FailingListing_When_Listing_Then_ProblemIsReturned()
    {
        var handler = new Mock<IQueryHandler<ListAvailabilityRulesQuery, Result<IReadOnlyList<AvailabilityRuleResponse>>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<ListAvailabilityRulesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyList<AvailabilityRuleResponse>>(Error.NotFound("appointment.professional_not_found", "Professional", Professional)));

        var result = await new AvailabilityRulesController().List(handler.Object, Professional, null, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_ACreatedRule_When_Creating_Then_201WithLocationAndAllFieldsForwarded()
    {
        var created = RuleResponse();
        var handler = new Mock<ICommandHandler<CreateAvailabilityRuleCommand, Result<AvailabilityRuleResponse>>>();
        CreateAvailabilityRuleCommand? captured = null;
        handler.Setup(h => h.HandleAsync(It.IsAny<CreateAvailabilityRuleCommand>(), It.IsAny<CancellationToken>()))
            .Callback<CreateAvailabilityRuleCommand, CancellationToken>((c, _) => captured = c)
            .ReturnsAsync(Result.Success(created));

        var result = await WithHttpContext(new AvailabilityRulesController()).Create(handler.Object, RuleRequest(), CancellationToken.None);

        var response = result.ShouldBeOfType<CreatedResult>();
        response.Location.ShouldBe($"/api/v1.0/availability-rules/{created.Id}");
        response.Value.ShouldBe(created);
        captured!.ProfessionalId.ShouldBe(Professional);
        captured.SiteId.ShouldBe(Site);
        captured.OnlineBooking.ShouldBeFalse();
        captured.ActIds.ShouldBe([Act]);
        captured.ValidTo.ShouldBe(new DateOnly(2027, 6, 30));
    }

    [Fact]
    public async Task Given_ARule_When_Updating_Then_OkWithTheRuleIdInTheCommandOrTheProblem()
    {
        var ruleId = Guid.NewGuid();
        var handler = new Mock<ICommandHandler<UpdateAvailabilityRuleCommand, Result<AvailabilityRuleResponse>>>();
        UpdateAvailabilityRuleCommand? captured = null;
        handler.Setup(h => h.HandleAsync(It.IsAny<UpdateAvailabilityRuleCommand>(), It.IsAny<CancellationToken>()))
            .Callback<UpdateAvailabilityRuleCommand, CancellationToken>((c, _) => captured = c)
            .ReturnsAsync(Result.Success(RuleResponse(ruleId)));

        var ok = await new AvailabilityRulesController().Update(handler.Object, ruleId, RuleRequest(), CancellationToken.None);

        ok.ShouldBeOfType<OkObjectResult>();
        captured!.RuleId.ShouldBe(ruleId);
        captured.ProfessionalId.ShouldBe(Professional);

        handler.Setup(h => h.HandleAsync(It.IsAny<UpdateAvailabilityRuleCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AvailabilityRuleResponse>(Error.Conflict("appointment.availability_overlap", "overlap")));
        (await new AvailabilityRulesController().Update(handler.Object, ruleId, RuleRequest(), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(409);
    }

    [Fact]
    public async Task Given_ADeletedRule_When_Deleting_Then_NoContent()
    {
        var handler = new Mock<ICommandHandler<DeleteAvailabilityRuleCommand, Result>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<DeleteAvailabilityRuleCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());

        (await new AvailabilityRulesController().Delete(handler.Object, Guid.NewGuid(), CancellationToken.None)).ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Given_ACreatedBlock_When_Blocking_Then_201WithLocationAndFailuresAreProblems()
    {
        var block = new BlockResponse(Guid.NewGuid(), Guid.NewGuid(), Professional, DateTime.UtcNow, DateTime.UtcNow.AddHours(2), "Congrès");
        var handler = new Mock<ICommandHandler<BlockSlotsCommand, Result<BlockResponse>>>();
        BlockSlotsCommand? captured = null;
        handler.Setup(h => h.HandleAsync(It.IsAny<BlockSlotsCommand>(), It.IsAny<CancellationToken>()))
            .Callback<BlockSlotsCommand, CancellationToken>((c, _) => captured = c)
            .ReturnsAsync(Result.Success(block));

        var result = await WithHttpContext(new SlotsController()).Block(handler.Object, new BlockRequest(Professional, block.From, block.To, "Congrès"), CancellationToken.None);

        result.ShouldBeOfType<CreatedResult>().Location.ShouldBe($"/api/v1.0/slots/block/{block.Id}");
        captured!.ProfessionalId.ShouldBe(Professional);
        captured.Reason.ShouldBe("Congrès");

        handler.Setup(h => h.HandleAsync(It.IsAny<BlockSlotsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<BlockResponse>(Error.Conflict("appointment.block_overlap", "busy")));
        (await WithHttpContext(new SlotsController()).Block(handler.Object, new BlockRequest(Professional, block.From, block.To, null), CancellationToken.None))
            .ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(409);
    }

    [Fact]
    public async Task Given_UnknownBlock_When_Unblocking_Then_NotFound()
    {
        var handler = new Mock<ICommandHandler<UnblockSlotsCommand, Result>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<UnblockSlotsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("appointment.block_not_found", "Block", Guid.NewGuid())));

        (await new SlotsController().Unblock(handler.Object, Guid.NewGuid(), CancellationToken.None)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }
}
