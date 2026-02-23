using FluentValidation;
using Healthy.Patient.Application.Commands.CreatePatient;
using Healthy.Patient.Application.Commands.DeletePatient;
using Healthy.Patient.Application.Commands.UpdateLastActivityDate;
using Healthy.Patient.Application.Commands.UpdatePatient;
using Healthy.Patient.Application.Queries.GetPatientById;
using Healthy.Patient.Application.Queries.GetPatients;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Patient.Application.Tests;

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
        var validator = serviceProvider.GetService<IValidator<CreatePatientCommand>>();
        validator.ShouldNotBeNull();
        validator.ShouldBeOfType<CreatePatientCommandValidator>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersAllValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var serviceProvider = services.BuildServiceProvider();
        serviceProvider.GetService<IValidator<CreatePatientCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetPatientByIdQuery>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetPatientsQuery>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<UpdatePatientCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<DeletePatientCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<UpdateLastActivityDateCommand>>().ShouldNotBeNull();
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
