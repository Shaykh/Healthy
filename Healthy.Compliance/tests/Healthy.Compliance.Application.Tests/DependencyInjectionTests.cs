using Healthy.Compliance.Application.Commands.UploadVerificationDocument;
using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Compliance.Application.Tests;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void Given_ApplicationServices_When_Registered_Then_HandlersAreRegisteredWithTheArityTwoForm()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        services.ShouldContain(d => d.ServiceType == typeof(ICommandHandler<UploadVerificationDocumentCommand, Result<DocumentResponse>>));
    }
}
