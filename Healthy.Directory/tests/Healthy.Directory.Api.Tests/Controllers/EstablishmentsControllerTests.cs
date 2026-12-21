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

    private static Mock<ICommandHandler<TCommand, Result<TValue>>> CommandMock<TCommand, TValue>(Result<TValue> result)
        where TCommand : ICommand<Result<TValue>>
    {
        var handler = new Mock<ICommandHandler<TCommand, Result<TValue>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<TCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return handler;
    }

    private static Mock<IQueryHandler<TQuery, Result<TValue>>> QueryMock<TQuery, TValue>(Result<TValue> result)
        where TQuery : IQuery<Result<TValue>>
    {
        var handler = new Mock<IQueryHandler<TQuery, Result<TValue>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<TQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return handler;
    }

    /// <summary>Le résultat est un <c>200</c> qui porte exactement la valeur renvoyée par le handler.</summary>
    private static void ShouldBeOkWith<TValue>(IActionResult result, TValue expected) =>
        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeSameAs(expected);

    private static readonly EstablishmentSettingsResponse Settings = new(30, 2, 24, true, 20, ["sms"], 3, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task Given_ValidRequest_When_Creating_Then_CreatedWithTheLocationAndTheCommandCarriesTheBody()
    {
        var handler = CommandMock<CreateEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment));

        var result = await _controller.Create(handler.Object, new EstablishmentRequest("Clinique", "clinic", "RCCM-1", "+2250700000201"), CancellationToken.None);

        var created = result.ShouldBeOfType<CreatedResult>();
        created.Location.ShouldBe($"/api/v1.0/establishments/{Id}");
        created.Value.ShouldBeSameAs(Establishment);
        handler.Verify(h => h.HandleAsync(It.Is<CreateEstablishmentCommand>(c => c.Name == "Clinique" && c.Kind == "clinic" && c.LegalId == "RCCM-1" && c.Phone == "+2250700000201"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_AbsentBodyFields_When_Creating_Then_TheCommandCarriesEmptyStringsForTheRequiredOnes()
    {
        var handler = CommandMock<CreateEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Error.Validation("directory.invalid", "Invalid")));

        var result = await _controller.Create(handler.Object, new EstablishmentRequest(null, null, null, null), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
        handler.Verify(h => h.HandleAsync(It.Is<CreateEstablishmentCommand>(c => c.Name == string.Empty && c.Kind == string.Empty && c.LegalId == null && c.Phone == null), It.IsAny<CancellationToken>()), Times.Once);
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
        IReadOnlyList<EstablishmentSummaryResponse> mine = [new(Id, "Clinique", "clinic", "draft")];
        var handler = QueryMock<GetMyEstablishmentsQuery, IReadOnlyList<EstablishmentSummaryResponse>>(Result.Success(mine));

        var result = await _controller.GetMine(handler.Object, CancellationToken.None);

        ShouldBeOkWith(result, mine);
        handler.Verify(h => h.HandleAsync(It.Is<GetMyEstablishmentsQuery>(q => q.EstablishmentIds.Count == 2 && q.EstablishmentIds.Contains(Id) && q.EstablishmentIds.Contains(other)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_GettingMine_Then_TheErrorStatusIsReturned()
    {
        var result = await _controller.GetMine(
            QueryHandler<GetMyEstablishmentsQuery, IReadOnlyList<EstablishmentSummaryResponse>>(Result.Failure<IReadOnlyList<EstablishmentSummaryResponse>>(Missing)), CancellationToken.None);

        ShouldBeNotFound(result);
    }

    [Fact]
    public async Task Given_KnownEstablishment_When_Getting_Then_TheQueryCarriesTheRouteIdAndTheEstablishmentIsReturned()
    {
        var handler = QueryMock<GetEstablishmentQuery, EstablishmentResponse>(Result.Success(Establishment));

        var result = await _controller.Get(handler.Object, Id, CancellationToken.None);

        ShouldBeOkWith(result, Establishment);
        handler.Verify(h => h.HandleAsync(It.Is<GetEstablishmentQuery>(q => q.EstablishmentId == Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_OutOfScopeEstablishment_When_Getting_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Get(QueryHandler<GetEstablishmentQuery, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_ValidRequest_When_Updating_Then_TheCommandCarriesTheRouteIdAndTheBody()
    {
        var handler = CommandMock<UpdateEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment));

        var result = await _controller.Update(handler.Object, Id, new EstablishmentRequest("Clinique", "clinic", "RCCM", "+2250700000201"), CancellationToken.None);

        ShouldBeOkWith(result, Establishment);
        handler.Verify(h => h.HandleAsync(It.Is<UpdateEstablishmentCommand>(c => c.EstablishmentId == Id && c.Name == "Clinique" && c.Kind == "clinic" && c.LegalId == "RCCM" && c.Phone == "+2250700000201"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Updating_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Update(CommandHandler<UpdateEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id,
            new EstablishmentRequest(null, null, null, null), CancellationToken.None));
    }

    [Fact]
    public async Task Given_Draft_When_Submitting_Then_TheCommandCarriesTheRouteIdAndTheEstablishmentIsReturned()
    {
        var handler = CommandMock<SubmitEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment));

        var result = await _controller.Submit(handler.Object, Id, CancellationToken.None);

        ShouldBeOkWith(result, Establishment);
        handler.Verify(h => h.HandleAsync(It.Is<SubmitEstablishmentCommand>(c => c.EstablishmentId == Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Submitting_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Submit(CommandHandler<SubmitEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_ActiveEstablishment_When_ListingSites_Then_TheQueryCarriesTheRouteIdAndTheSitesAreReturned()
    {
        IReadOnlyList<SiteResponse> sites = [Site];
        var handler = QueryMock<ListSitesQuery, IReadOnlyList<SiteResponse>>(Result.Success(sites));

        var result = await _controller.ListSites(handler.Object, Id, CancellationToken.None);

        ShouldBeOkWith(result, sites);
        handler.Verify(h => h.HandleAsync(It.Is<ListSitesQuery>(q => q.EstablishmentId == Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_ListingSites_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.ListSites(QueryHandler<ListSitesQuery, IReadOnlyList<SiteResponse>>(Result.Failure<IReadOnlyList<SiteResponse>>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_SiteWithPositionAndHours_When_Adding_Then_CreatedAndTheCommandCarriesEveryField()
    {
        var hours = System.Text.Json.JsonDocument.Parse("{\"mon\":\"08:00-17:00\"}").RootElement;
        var handler = CommandMock<AddSiteCommand, SiteResponse>(Result.Success(Site));

        var result = await _controller.AddSite(handler.Object, Id, new SiteRequest("Site A", "abobo", "avocatier", "Rue 1", "Pharmacie", new GeoPointRequest(5.41, -4.02), hours), CancellationToken.None);

        var created = result.ShouldBeOfType<CreatedResult>();
        created.Location.ShouldBe($"/api/v1.0/establishments/{Id}/sites");
        created.Value.ShouldBeSameAs(Site);
        handler.Verify(h => h.HandleAsync(
            It.Is<AddSiteCommand>(c => c.EstablishmentId == Id && c.Name == "Site A" && c.CommuneCode == "abobo" && c.NeighbourhoodCode == "avocatier" && c.AddressLine == "Rue 1"
                && c.Landmark == "Pharmacie" && c.OpeningHoursJson == "{\"mon\":\"08:00-17:00\"}" && c.Latitude == 5.41 && c.Longitude == -4.02),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_SiteWithoutPositionNorHours_When_Adding_Then_TheOptionalFieldsAreNull()
    {
        var handler = CommandMock<AddSiteCommand, SiteResponse>(Result.Failure<SiteResponse>(Missing));

        var result = await _controller.AddSite(handler.Object, Id, new SiteRequest(null, null, null, null, null, null, null), CancellationToken.None);

        ShouldBeNotFound(result);
        handler.Verify(h => h.HandleAsync(
            It.Is<AddSiteCommand>(c => c.EstablishmentId == Id && c.Name == string.Empty && c.CommuneCode == string.Empty && c.Latitude == null && c.Longitude == null && c.OpeningHoursJson == null),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_ActiveEstablishment_When_GettingSettings_Then_TheQueryCarriesTheRouteIdAndTheSettingsAreReturned()
    {
        var handler = QueryMock<GetEstablishmentSettingsQuery, EstablishmentSettingsResponse>(Result.Success(Settings));

        var result = await _controller.GetSettings(handler.Object, Id, CancellationToken.None);

        ShouldBeOkWith(result, Settings);
        handler.Verify(h => h.HandleAsync(It.Is<GetEstablishmentSettingsQuery>(q => q.EstablishmentId == Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_GettingSettings_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.GetSettings(QueryHandler<GetEstablishmentSettingsQuery, EstablishmentSettingsResponse>(Result.Failure<EstablishmentSettingsResponse>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_PartialSettings_When_Updating_Then_TheCommandCarriesTheRouteIdAndEveryValue()
    {
        var handler = CommandMock<UpdateEstablishmentSettingsCommand, EstablishmentSettingsResponse>(Result.Success(Settings));

        var result = await _controller.UpdateSettings(handler.Object, Id, new SettingsRequest(30, null, 12, true, 20, ["sms"]), CancellationToken.None);

        ShouldBeOkWith(result, Settings);
        handler.Verify(h => h.HandleAsync(
            It.Is<UpdateEstablishmentSettingsCommand>(c => c.EstablishmentId == Id && c.BookingHorizonDays == 30 && c.MinimumNoticeHours == null && c.FreeCancellationHours == 12
                && c.OnSitePaymentAllowed == true && c.DepositPercent == 20 && c.Reminders != null && c.Reminders.SequenceEqual(new[] { "sms" })),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_UpdatingSettings_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.UpdateSettings(
            CommandHandler<UpdateEstablishmentSettingsCommand, EstablishmentSettingsResponse>(Result.Failure<EstablishmentSettingsResponse>(Missing)), Id,
            new SettingsRequest(null, null, null, null, null, null), CancellationToken.None));
    }

    [Fact]
    public async Task Given_Verifier_When_Verifying_Then_TheCommandCarriesTheRouteIdAndTheEstablishmentIsReturned()
    {
        var handler = CommandMock<VerifyEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment));

        var result = await _controller.Verify(handler.Object, Id, CancellationToken.None);

        ShouldBeOkWith(result, Establishment);
        handler.Verify(h => h.HandleAsync(It.Is<VerifyEstablishmentCommand>(c => c.EstablishmentId == Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Verifying_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Verify(CommandHandler<VerifyEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id, CancellationToken.None));
    }

    [Fact]
    public async Task Given_Reason_When_Rejecting_Then_TheCommandCarriesTheRouteIdAndTheReason()
    {
        var handler = CommandMock<RejectEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment));

        var result = await _controller.Reject(handler.Object, Id, new RejectionRequest("Incomplete"), CancellationToken.None);

        ShouldBeOkWith(result, Establishment);
        handler.Verify(h => h.HandleAsync(It.Is<RejectEstablishmentCommand>(c => c.EstablishmentId == Id && c.Reason == "Incomplete"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Rejecting_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Reject(CommandHandler<RejectEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id, new RejectionRequest(null), CancellationToken.None));
    }

    [Fact]
    public async Task Given_Reason_When_Suspending_Then_TheCommandCarriesTheRouteIdTheReasonTheDateAndTheCancellationFlag()
    {
        var until = new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc);
        var handler = CommandMock<SuspendEstablishmentCommand, EstablishmentResponse>(Result.Success(Establishment));

        var result = await _controller.Suspend(handler.Object, Id, new SuspensionRequest("Audit", until, true), CancellationToken.None);

        ShouldBeOkWith(result, Establishment);
        handler.Verify(h => h.HandleAsync(It.Is<SuspendEstablishmentCommand>(c => c.EstablishmentId == Id && c.Reason == "Audit" && c.Until == until && c.CancelUpcomingAppointments), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_HandlerFailure_When_Suspending_Then_NotFound()
    {
        ShouldBeNotFound(await _controller.Suspend(CommandHandler<SuspendEstablishmentCommand, EstablishmentResponse>(Result.Failure<EstablishmentResponse>(Missing)), Id,
            new SuspensionRequest(null, null, false), CancellationToken.None));
    }
}
