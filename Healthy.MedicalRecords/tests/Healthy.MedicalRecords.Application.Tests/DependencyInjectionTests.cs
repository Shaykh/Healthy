using FluentValidation;
using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;
using Healthy.MedicalRecords.Application.Commands.UpdateMedicalRecord;
using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;
using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.MedicalRecords.Application.Tests;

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
        var validator = serviceProvider.GetService<IValidator<CreateMedicalRecordCommand>>();
        validator.ShouldNotBeNull();
        validator.ShouldBeOfType<CreateMedicalRecordCommandValidator>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersAllValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var serviceProvider = services.BuildServiceProvider();
        serviceProvider.GetService<IValidator<CreateMedicalRecordCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<UpdateMedicalRecordCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<DeleteMedicalRecordCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetMedicalRecordByIdQuery>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetMedicalRecordsByPatientIdQuery>>().ShouldNotBeNull();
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
