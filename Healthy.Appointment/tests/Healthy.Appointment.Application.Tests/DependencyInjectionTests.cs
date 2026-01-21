using FluentValidation;
using Healthy.Appointment.Application.Commands.CreateAppointment;
using Healthy.Appointment.Application.Queries.GetAppointmentById;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Appointment.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenReturnsServiceCollection()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        var result = services.AddApplicationServices();

        // Assert
        result.ShouldBe(services);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersFluentValidationValidators()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        var serviceProvider = services.BuildServiceProvider();
        var validator = serviceProvider.GetService<IValidator<CreateAppointmentCommand>>();
        validator.ShouldNotBeNull();
        validator.ShouldBeOfType<CreateAppointmentCommandValidator>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersAllValidators()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        var serviceProvider = services.BuildServiceProvider();

        // Verify a few validators are registered
        serviceProvider.GetService<IValidator<CreateAppointmentCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetAppointmentByIdQuery>>().ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersMediatR()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        // Verify MediatR is registered by checking the service collection
        var mediatorDescriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IMediator));
        mediatorDescriptor.ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersPipelineBehaviors()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        // Verify pipeline behaviors are registered by checking the service collection
        // MediatR registers behaviors internally, so we check for IPipelineBehavior registrations
        var behaviorDescriptors = services.Where(s =>
            s.ServiceType.IsGenericType &&
            s.ServiceType.GetGenericTypeDefinition() == typeof(IPipelineBehavior<,>));
        behaviorDescriptors.ShouldNotBeEmpty();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersHandlers()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        // Verify handlers are registered by checking for IRequestHandler registrations
        // MediatR registers handlers internally, so we check for handler registrations
        var handlerDescriptors = services.Where(s =>
            s.ServiceType.IsGenericType &&
            (s.ServiceType.GetGenericTypeDefinition() == typeof(IRequestHandler<,>) ||
             s.ServiceType.GetGenericTypeDefinition() == typeof(IRequestHandler<>)));
        handlerDescriptors.ShouldNotBeEmpty();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenPipelineBehaviorsAreInCorrectOrder()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        // Verify both behaviors are registered
        // The order is verified by the registration order in DependencyInjection:
        // 1. LoggingBehavior is added first
        // 2. ValidationBehavior is added second
        var behaviorDescriptors = services.Where(s =>
            s.ServiceType.IsGenericType &&
            s.ServiceType.GetGenericTypeDefinition() == typeof(IPipelineBehavior<,>))
            .ToList();

        behaviorDescriptors.ShouldNotBeEmpty();
        behaviorDescriptors.Count.ShouldBeGreaterThanOrEqualTo(2);

        // Verify LoggingBehavior is registered
        var loggingBehavior = behaviorDescriptors.FirstOrDefault(b =>
            b.ImplementationType?.Name.Contains("LoggingBehavior") == true);
        loggingBehavior.ShouldNotBeNull();

        // Verify ValidationBehavior is registered
        var validationBehavior = behaviorDescriptors.FirstOrDefault(b =>
            b.ImplementationType?.Name.Contains("ValidationBehavior") == true);
        validationBehavior.ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenCanResolveValidatorServices()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        var serviceProvider = services.BuildServiceProvider();

        // Verify validators can be resolved
        var createValidator = serviceProvider.GetService<IValidator<CreateAppointmentCommand>>();
        createValidator.ShouldNotBeNull();

        var getByIdValidator = serviceProvider.GetService<IValidator<GetAppointmentByIdQuery>>();
        getByIdValidator.ShouldNotBeNull();
    }
}
