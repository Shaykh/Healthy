using FluentValidation;
using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Application.Commands.DeleteInvoice;
using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Application.Queries.GetInvoiceById;
using Healthy.Billing.Application.Queries.GetInvoices;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenReturnsServiceCollection()
    {
        var services = new ServiceCollection();
        var result = services.AddApplicationServices();
        result.ShouldBe(services);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersFluentValidationValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var serviceProvider = services.BuildServiceProvider();
        var validator = serviceProvider.GetService<IValidator<CreateInvoiceCommand>>();
        validator.ShouldNotBeNull();
        validator.ShouldBeOfType<CreateInvoiceCommandValidator>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersAllValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var serviceProvider = services.BuildServiceProvider();
        serviceProvider.GetService<IValidator<CreateInvoiceCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<UpdateInvoiceCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<DeleteInvoiceCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetInvoiceByIdQuery>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetInvoicesQuery>>().ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersMediatR()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();
        services.FirstOrDefault(s => s.ServiceType == typeof(IMediator)).ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersPipelineBehaviors()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var behaviorDescriptors = services.Where(s =>
            s.ServiceType.IsGenericType &&
            s.ServiceType.GetGenericTypeDefinition() == typeof(IPipelineBehavior<,>));
        behaviorDescriptors.ShouldNotBeEmpty();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersHandlers()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var handlerDescriptors = services.Where(s =>
            s.ServiceType.IsGenericType &&
            (s.ServiceType.GetGenericTypeDefinition() == typeof(IRequestHandler<,>) ||
             s.ServiceType.GetGenericTypeDefinition() == typeof(IRequestHandler<>)));
        handlerDescriptors.ShouldNotBeEmpty();
    }
}
