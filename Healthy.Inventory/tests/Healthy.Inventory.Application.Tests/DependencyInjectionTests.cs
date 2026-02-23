using FluentValidation;
using Healthy.Inventory.Application.Commands.AdjustItemQuantity;
using Healthy.Inventory.Application.Commands.CreateItem;
using Healthy.Inventory.Application.Commands.DeleteItem;
using Healthy.Inventory.Application.Commands.UpdateItem;
using Healthy.Inventory.Application.Queries.GetItemById;
using Healthy.Inventory.Application.Queries.GetItems;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Inventory.Application.Tests;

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
        var validator = serviceProvider.GetService<IValidator<CreateItemCommand>>();
        validator.ShouldNotBeNull();
        validator.ShouldBeOfType<CreateItemCommandValidator>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersAllValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var serviceProvider = services.BuildServiceProvider();
        serviceProvider.GetService<IValidator<CreateItemCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<UpdateItemCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<DeleteItemCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<AdjustItemQuantityCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetItemByIdQuery>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetItemsQuery>>().ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersMediatR()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var mediatorDescriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IMediator));
        mediatorDescriptor.ShouldNotBeNull();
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
