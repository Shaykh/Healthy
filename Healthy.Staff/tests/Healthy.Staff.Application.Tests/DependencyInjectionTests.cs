using FluentValidation;
using Healthy.Staff.Application;
using Healthy.Staff.Application.Commands.CreateStaff;
using Healthy.Staff.Application.Commands.DeleteStaff;
using Healthy.Staff.Application.Commands.UpdateStaff;
using Healthy.Staff.Application.Queries.GetStaff;
using Healthy.Staff.Application.Queries.GetStaffById;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Staff.Application.Tests;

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
        var validator = serviceProvider.GetService<IValidator<CreateStaffCommand>>();
        validator.ShouldNotBeNull();
        validator.ShouldBeOfType<CreateStaffCommandValidator>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersAllValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var serviceProvider = services.BuildServiceProvider();
        serviceProvider.GetService<IValidator<CreateStaffCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<UpdateStaffCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<DeleteStaffCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetStaffByIdQuery>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetStaffQuery>>().ShouldNotBeNull();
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
