using System.Security.Claims;
using Healthy.Directory.Api.Contracts;
using Healthy.Directory.Api.Controllers;
using Healthy.Directory.Application.Commands.AddSite;
using Healthy.Directory.Application.Commands.CreateEstablishment;
using Healthy.Directory.Application.Commands.RejectEstablishment;
using Healthy.Directory.Application.Commands.SubmitEstablishment;
using Healthy.Directory.Application.Commands.SuspendEstablishment;
using Healthy.Directory.Application.Commands.UpdateEstablishment;
using Healthy.Directory.Application.Commands.UpdateEstablishmentSettings;
using Healthy.Directory.Application.Commands.VerifyEstablishment;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.GetEstablishment;
using Healthy.Directory.Application.Queries.GetEstablishmentSettings;
using Healthy.Directory.Application.Queries.GetMyEstablishments;
using Healthy.Directory.Application.Queries.ListSites;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace Healthy.Directory.Api.Tests.Controllers;

/// <summary>
/// Contrôleur des établissements : chaque action transmet la commande ou la requête attendue au handler et traduit son résultat (succès : <c>200</c> ou <c>201</c> ;
/// échec : le statut de la catégorie d'erreur). Les handlers sont simulés : aucun Docker.
/// </summary>
public sealed class EstablishmentsControllerTests
{
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly EstablishmentResponse Establishment = new(Id, "Clinique", "clinic", "draft", null, null, null, []);
    private static readonly SiteResponse Site = new(Guid.NewGuid(), "Site", "abobo", null, null, null, null, null, false);
    private static readonly Error Missing = Error.NotFound("directory.establishment_not_found", "Establishment", Id);

    private readonly EstablishmentsController _controller = new() { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() } } };

    private static ICommandHandler<TCommand, Result<TValue>> CommandHandler<TCommand, TValue>(Result<TValue> result)
        where TCommand : ICommand<Result<TValue>>
    {
        var handler = new Mock<ICommandHandler<TCommand, Result<TValue>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<TCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return handler.Object;
    }

    private static IQueryHandler<TQuery, Result<TValue>> QueryHandler<TQuery, TValue>(Result<TValue> result)
        where TQuery : IQuery<Result<TValue>>
    {
        var handler = new Mock<IQueryHandler<TQuery, Result<TValue>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<TQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return handler.Object;
    }

    private static void ShouldBeOk(IActionResult result) => result.ShouldBeOfType<OkObjectResult>();

    private static void ShouldBeNotFound(IActionResult result) => result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(404);

    [Fact]
    public async Task Given_ValidRequest_When_Creating_Then_CreatedWithTheLocation()
    {
        var result = await _controller.Create(CommandHandler<CreateEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment)),
            new EstablishmentRequest("Clinique", "clinic", null, null), CancellationToken.None);

        result.ShouldBeOfType<CreatedResult>().Location.ShouldBe($"/api/v1.0/establishments/{Id}");
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Creating_Then_TheErrorStatusIsReturned()
    {
        var result = await _controller.Create(CommandHandler<CreateEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Error.Validation("directory.invalid", "Invalid"))),
            new EstablishmentRequest(null, null, null, null), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
    }

    [Fact]
    public async Task Given_TwoMembershipClaims_When_GettingMine_Then_BothIdentifiersAreRequested()
    {
        var other = Guid.NewGuid();
        _controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("establishments", $"[{{\"id\":\"{Id}\",\"roles\":[\"establishment_admin\"]}}]"),
            new Claim("establishments", $"[{{\"id\":\"{other}\",\"roles\":[\"practitioner\"]}}]")
        ], "test"));
        var handler = new Mock<IQueryHandler<GetMyEstablishmentsQuery, Result<IReadOnlyList<EstablishmentSummaryResponse>>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GetMyEstablishmentsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<EstablishmentSummaryResponse>>([]));

        var result = await _controller.GetMine(handler.Object, CancellationToken.None);

        ShouldBeOk(result);
        handler.Verify(h => h.HandleAsync(It.Is<GetMyEstablishmentsQuery>(q => q.EstablishmentIds.Count == 2), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_GettingMine_Then_TheErrorStatusIsReturned()
    {
        var result = await _controller.GetMine(
            QueryHandler<GetMyEstablishmentsQuery, IReadOnlyList<EstablishmentSummaryResponse>>(Result.Failure<IReadOnlyList<EstablishmentSummaryResponse>>(Missing)), CancellationToken.None);

        ShouldBeNotFound(result);
    }

    [Fact]
    public async Task Given_KnownEstablishment_When_Getting_Then_Ok()
    {
        ShouldBeOk(await _controller.Get(QueryHandler<GetEstablishmentQuery, EstablishmentResponse>(Result.Success(Establishment)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_OutOfScopeEstablishment_When_Getting_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Get(QueryHandler<GetEstablishmentQuery, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_ValidRequest_When_Updating_Then_Ok()
    {
        ShouldBeOk(await _controller.Update(CommandHandler<UpdateEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment)), Id,
            new EstablishmentRequest("Clinique", "clinic", "RCCM", "+2250700000201"), CancellationToken.None));
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Updating_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Update(CommandHandler<UpdateEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id,
            new EstablishmentRequest(null, null, null, null), CancellationToken.None));
    }

    [Fact]
    public async Task Given_Draft_When_Submitting_Then_Ok()
    {
        ShouldBeOk(await _controller.Submit(CommandHandler<SubmitEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Submitting_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Submit(CommandHandler<SubmitEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_ActiveEstablishment_When_ListingSites_Then_Ok()
    {
        ShouldBeOk(await _controller.ListSites(QueryHandler<ListSitesQuery, IReadOnlyList<SiteResponse>>(Result.Success<IReadOnlyList<SiteResponse>>([Site])), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_HandlerFailure_When_ListingSites_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.ListSites(QueryHandler<ListSitesQuery, IReadOnlyList<SiteResponse>>(Result.Failure<IReadOnlyList<SiteResponse>>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_SiteWithPositionAndHours_When_Adding_Then_CreatedAndTheCommandCarriesThemBoth()
    {
        var hours = System.Text.Json.JsonDocument.Parse("{\"mon\":\"08:00-17:00\"}").RootElement;
        var handler = new Mock<ICommandHandler<AddSiteCommand, Result<SiteResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<AddSiteCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(Site));

        var result = await _controller.AddSite(handler.Object, Id, new SiteRequest("Site", "abobo", "avocatier", "Rue 1", "Pharmacie", new GeoPointRequest(5.41, -4.02), hours), CancellationToken.None);

        result.ShouldBeOfType<CreatedResult>().Location.ShouldBe($"/api/v1.0/establishments/{Id}/sites");
        handler.Verify(h => h.HandleAsync(It.Is<AddSiteCommand>(c => c.OpeningHoursJson == "{\"mon\":\"08:00-17:00\"}" && c.Latitude == 5.41 && c.Longitude == -4.02), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_AddingASite_Then_TheErrorStatusIsReturned()
    {
        var result = await _controller.AddSite(CommandHandler<AddSiteCommand, SiteResponse>(Result.Failure<SiteResponse>(Missing)), Id,
            new SiteRequest(null, null, null, null, null, null, null), CancellationToken.None);

        ShouldBeNotFound(result);
    }

    [Fact]
    public async Task Given_ActiveEstablishment_When_GettingSettings_Then_Ok()
    {
        ShouldBeOk(await _controller.GetSettings(QueryHandler<GetEstablishmentSettingsQuery, EstablishmentSettingsResponse>(Result.Success<EstablishmentSettingsResponse>(null!)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_HandlerFailure_When_GettingSettings_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.GetSettings(QueryHandler<GetEstablishmentSettingsQuery, EstablishmentSettingsResponse>(Result.Failure<EstablishmentSettingsResponse>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_PartialSettings_When_Updating_Then_Ok()
    {
        ShouldBeOk(await _controller.UpdateSettings(
            CommandHandler<UpdateEstablishmentSettingsCommand, EstablishmentSettingsResponse>(Result.Success<EstablishmentSettingsResponse>(null!)), Id,
            new SettingsRequest(30, null, null, true, 20, ["sms"]), CancellationToken.None));
    }

    [Fact]
    public async Task Given_HandlerFailure_When_UpdatingSettings_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.UpdateSettings(
            CommandHandler<UpdateEstablishmentSettingsCommand, EstablishmentSettingsResponse>(Result.Failure<EstablishmentSettingsResponse>(Missing)), Id,
            new SettingsRequest(null, null, null, null, null, null), CancellationToken.None));
    }

    [Fact]
    public async Task Given_Verifier_When_Verifying_Then_Ok()
    {
        ShouldBeOk(await _controller.Verify(CommandHandler<VerifyEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Verifying_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Verify(CommandHandler<VerifyEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_Reason_When_Rejecting_Then_Ok()
    {
        ShouldBeOk(await _controller.Reject(CommandHandler<RejectEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment)), Id, new RejectionRequest("Incomplete"), CancellationToken.None));
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Rejecting_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Reject(CommandHandler<RejectEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id, new RejectionRequest(null), CancellationToken.None));
    }

    [Fact]
    public async Task Given_Reason_When_Suspending_Then_Ok()
    {
        ShouldBeOk(await _controller.Suspend(CommandHandler<SuspendEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment)), Id,
            new SuspensionRequest("Audit", DateTime.UtcNow.AddDays(7), true), CancellationToken.None));
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Suspending_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Suspend(CommandHandler<SuspendEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id,
            new SuspensionRequest(null, null, false), CancellationToken.None));
    }
}
