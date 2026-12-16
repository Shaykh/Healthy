using System.Security.Claims;
using Healthy.Patient.Api.Filters;
using Healthy.Patient.Application.Commands.CancelPendingAccountDeletion;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Patient.Api.Tests.Controllers;

/// <summary>Filtre d'annulation de la suppression (RG-007) : seule une requête authentifiée l'exécute, et un échec ne bloque jamais la requête.</summary>
public sealed class CancelPendingDeletionFilterTests
{
    private readonly Mock<ICommandHandler<CancelPendingAccountDeletionCommand, Result<bool>>> _handler = new();

    private async Task<bool> RunAsync(ClaimsPrincipal user)
    {
        var http = new DefaultHttpContext { User = user };
        var context = new ActionExecutingContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), [], new Dictionary<string, object?>(), new object());
        var nextCalled = false;
        await new CancelPendingDeletionFilter(_handler.Object, NullLogger<CancelPendingDeletionFilter>.Instance).OnActionExecutionAsync(
            context,
            () =>
            {
                nextCalled = true;
                return Task.FromResult(new ActionExecutedContext(context, [], new object()));
            });
        return nextCalled;
    }

    private static ClaimsPrincipal Authenticated(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));

    [Fact]
    public async Task Given_AuthenticatedUserWithIat_When_Filtering_Then_CancellationIsAttemptedWithTheIssueDate()
    {
        CancelPendingAccountDeletionCommand? sent = null;
        _handler.Setup(h => h.HandleAsync(It.IsAny<CancelPendingAccountDeletionCommand>(), It.IsAny<CancellationToken>()))
            .Callback<CancelPendingAccountDeletionCommand, CancellationToken>((c, _) => sent = c)
            .ReturnsAsync(Result.Success(true));

        (await RunAsync(Authenticated(new Claim("iat", "1800000000")))).ShouldBeTrue();

        sent!.TokenIssuedAt.ShouldBe(DateTimeOffset.FromUnixTimeSeconds(1800000000));
    }

    [Fact]
    public async Task Given_AuthenticatedUserWithoutIat_When_Filtering_Then_IssueDateIsNull()
    {
        CancelPendingAccountDeletionCommand? sent = null;
        _handler.Setup(h => h.HandleAsync(It.IsAny<CancelPendingAccountDeletionCommand>(), It.IsAny<CancellationToken>()))
            .Callback<CancelPendingAccountDeletionCommand, CancellationToken>((c, _) => sent = c)
            .ReturnsAsync(Result.Success(false));

        (await RunAsync(Authenticated())).ShouldBeTrue();

        sent!.TokenIssuedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Given_AnonymousUser_When_Filtering_Then_NothingIsCancelledAndRequestContinues()
    {
        (await RunAsync(new ClaimsPrincipal(new ClaimsIdentity()))).ShouldBeTrue();

        _handler.Verify(h => h.HandleAsync(It.IsAny<CancelPendingAccountDeletionCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_HandlerThrows_When_Filtering_Then_RequestContinues()
    {
        _handler.Setup(h => h.HandleAsync(It.IsAny<CancelPendingAccountDeletionCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        (await RunAsync(Authenticated())).ShouldBeTrue();
    }
}
