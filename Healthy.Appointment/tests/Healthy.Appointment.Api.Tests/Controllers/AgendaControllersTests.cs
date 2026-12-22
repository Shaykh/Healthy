using System.Reflection;
using Healthy.Appointment.Api.Contracts;
using Healthy.Appointment.Api.Controllers;
using Healthy.Appointment.Application.Commands.BlockSlots;
using Healthy.Appointment.Application.Commands.CreateAvailabilityRule;
using Healthy.Appointment.Application.Commands.DeleteAvailabilityRule;
using Healthy.Appointment.Application.Commands.UnblockSlots;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.ListAvailableSlots;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Api.Tests.Controllers;

/// <summary>Tests unitaires des contrôleurs de l'agenda : liaison des paramètres, codes de retour ; les handlers sont simulés (Moq).</summary>
public class AgendaControllersTests
{
    private readonly Mock<IQueryHandler<ListAvailableSlotsQuery, Result<IReadOnlyList<SlotResponse>>>> _slots = new();
    private readonly Mock<ICommandHandler<BlockSlotsCommand, Result<BlockResponse>>> _block = new();
    private readonly Mock<ICommandHandler<UnblockSlotsCommand, Result>> _unblock = new();
    private readonly Mock<ICommandHandler<CreateAvailabilityRuleCommand, Result<AvailabilityRuleResponse>>> _create = new();
    private readonly Mock<ICommandHandler<DeleteAvailabilityRuleCommand, Result>> _delete = new();

    [Theory]
    [InlineData("not-a-guid", null, null, null)]
    [InlineData(null, "oops", null, null)]
    [InlineData(null, null, "x", null)]
    [InlineData(null, null, null, "yesterday-ish")]
    public async Task Given_MalformedQueryParameter_When_ListingSlots_Then_BadRequestInvalidSlotQuery(string? professional, string? act, string? site, string? from)
    {
        var controller = new SlotsController();

        var result = await controller.List(_slots.Object, professional ?? Guid.NewGuid().ToString(), act ?? Guid.NewGuid().ToString(), site, from, null, CancellationToken.None);

        var problem = result.ShouldBeOfType<ObjectResult>();
        problem.StatusCode.ShouldBe(400);
        ((ProblemDetails)problem.Value!).Extensions["code"].ShouldBe("appointment.invalid_slot_query");
        _slots.Verify(h => h.HandleAsync(It.IsAny<ListAvailableSlotsQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ValidQueryParameters_When_ListingSlots_Then_QueryIsParsedAndForwarded()
    {
        var professional = Guid.NewGuid();
        var act = Guid.NewGuid();
        ListAvailableSlotsQuery? captured = null;
        _slots.Setup(h => h.HandleAsync(It.IsAny<ListAvailableSlotsQuery>(), It.IsAny<CancellationToken>()))
            .Callback<ListAvailableSlotsQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(Result.Success<IReadOnlyList<SlotResponse>>([]));

        var result = await new SlotsController().List(_slots.Object, professional.ToString(), act.ToString(), null, "2026-12-21T08:00:00Z", "2026-12-22T08:00:00+01:00", CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        captured!.ProfessionalId.ShouldBe(professional);
        captured.ActId.ShouldBe(act);
        captured.From.ShouldBe(new DateTime(2026, 12, 21, 8, 0, 0, DateTimeKind.Utc));
        captured.To.ShouldBe(new DateTime(2026, 12, 22, 7, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Given_MissingBlockBounds_When_Blocking_Then_BadRequestInvalidBlock()
    {
        var result = await new SlotsController().Block(_block.Object, new BlockRequest(Guid.NewGuid(), null, null, null), CancellationToken.None);

        var problem = result.ShouldBeOfType<ObjectResult>();
        problem.StatusCode.ShouldBe(400);
        ((ProblemDetails)problem.Value!).Extensions["code"].ShouldBe("appointment.invalid_block");
    }

    [Fact]
    public async Task Given_LiftedBlock_When_Unblocking_Then_NoContent()
    {
        _unblock.Setup(h => h.HandleAsync(It.IsAny<UnblockSlotsCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());

        (await new SlotsController().Unblock(_unblock.Object, Guid.NewGuid(), CancellationToken.None)).ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Given_RequestWithoutOnlineBooking_When_Creating_Then_DefaultsToTrueAndMissingFieldsBecomeEmpty()
    {
        CreateAvailabilityRuleCommand? captured = null;
        _create.Setup(h => h.HandleAsync(It.IsAny<CreateAvailabilityRuleCommand>(), It.IsAny<CancellationToken>()))
            .Callback<CreateAvailabilityRuleCommand, CancellationToken>((c, _) => captured = c)
            .ReturnsAsync(Result.Failure<AvailabilityRuleResponse>(Error.Validation("appointment.invalid_availability_rule", "x")));

        var result = await new AvailabilityRulesController().Create(_create.Object, new AvailabilityRuleRequest(null, null, null, "08:00", "12:00", null, null, null, null), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
        captured!.OnlineBooking.ShouldBeTrue();
        captured.ProfessionalId.ShouldBe(Guid.Empty);
        captured.Weekday.ShouldBe(0);
    }

    [Fact]
    public async Task Given_UnknownRule_When_Deleting_Then_NotFound()
    {
        _delete.Setup(h => h.HandleAsync(It.IsAny<DeleteAvailabilityRuleCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("appointment.availability_rule_not_found", "Availability rule", Guid.NewGuid())));

        var result = await new AvailabilityRulesController().Delete(_delete.Object, Guid.NewGuid(), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);
    }

    [Fact]
    public void Given_CreationActions_When_Reflected_Then_TheyCarryIdempotent()
    {
        typeof(AvailabilityRulesController).GetMethod(nameof(AvailabilityRulesController.Create))!.GetCustomAttribute<IdempotentAttribute>().ShouldNotBeNull();
        typeof(SlotsController).GetMethod(nameof(SlotsController.Block))!.GetCustomAttribute<IdempotentAttribute>().ShouldNotBeNull();
    }
}
