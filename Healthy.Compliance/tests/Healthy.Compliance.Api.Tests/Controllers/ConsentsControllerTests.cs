using Healthy.Compliance.Api.Controllers;
using Healthy.Compliance.Application.Commands.GrantConsent;
using Healthy.Compliance.Application.Commands.RevokeConsent;
using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Compliance.Api.Tests.Controllers;

public sealed class ConsentsControllerTests
{
    private readonly ConsentsController _controller = new();

    private static ConsentResponse Consent() => new() { Id = Guid.NewGuid(), PatientId = Guid.NewGuid(), Kind = "terms_of_use", Version = "2026-12" };

    [Fact]
    public async Task Given_GrantedConsent_When_Granting_Then_Created()
    {
        var handler = new Mock<ICommandHandler<GrantConsentCommand, Result<ConsentResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GrantConsentCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success(Consent()));

        var result = await _controller.Grant(handler.Object, new GrantConsentRequest("terms_of_use", "2026-12", null), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(201);
    }

    [Fact]
    public async Task Given_UnknownVersion_When_Granting_Then_BadRequest()
    {
        var handler = new Mock<ICommandHandler<GrantConsentCommand, Result<ConsentResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<GrantConsentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ConsentResponse>(Healthy.Compliance.Domain.ComplianceErrors.UnknownConsentVersion));

        var result = await _controller.Grant(handler.Object, new GrantConsentRequest("terms_of_use", "1999", null), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(400);
    }

    [Fact]
    public async Task Given_Caregiver_When_Revoking_Then_Forbidden()
    {
        var handler = new Mock<ICommandHandler<RevokeConsentCommand, Result<ConsentResponse>>>();
        handler.Setup(h => h.HandleAsync(It.IsAny<RevokeConsentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ConsentResponse>(Healthy.Compliance.Domain.ComplianceErrors.ConsentRequiresLegalRepresentative));

        var result = await _controller.Revoke(handler.Object, Guid.NewGuid(), CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(403);
    }
}
