using Healthy.Patient.Application;
using Healthy.Patient.Domain.Repositories;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Patient.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Patient.Infrastructure.Tests;

/// <summary>
/// Tests unitaires de l'injection de dépendances de la couche Infrastructure.
/// </summary>
public class DependencyInjectionTests
{
    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenReturnsServiceCollection()
    {
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        var result = services.AddInfrastructureServices(configuration);

        result.ShouldBe(services);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersDbContext()
    {
        var services = new ServiceCollection();
        // Fourni par AddSharedApiDefaults dans l'API ; l'intercepteur RLS de Patients le lit à l'ouverture de connexion.
        services.AddSingleton(Moq.Mock.Of<Healthy.Shared.Application.Identity.ICurrentUser>());
        var configuration = CreateMockConfiguration();

        services.AddInfrastructureServices(configuration);

        var serviceProvider = services.BuildServiceProvider();
        var dbContext = serviceProvider.GetService<PatientDbContext>();
        dbContext.ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersPatientRepository()
    {
        var services = new ServiceCollection();
        // Fourni par AddSharedApiDefaults dans l'API ; l'intercepteur RLS de Patients le lit à l'ouverture de connexion.
        services.AddSingleton(Moq.Mock.Of<Healthy.Shared.Application.Identity.ICurrentUser>());
        var configuration = CreateMockConfiguration();

        services.AddInfrastructureServices(configuration);

        var serviceProvider = services.BuildServiceProvider();
        var repository = serviceProvider.GetService<IPatientRepository>();
        repository.ShouldNotBeNull();
        repository.ShouldBeOfType<PatientRepository>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersDomainEventDispatcher()
    {
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();
        services.AddApplicationServices();
        services.AddLogging();

        services.AddInfrastructureServices(configuration);

        var serviceProvider = services.BuildServiceProvider();
        var dispatcher = serviceProvider.GetService<IDomainEventDispatcher>();
        dispatcher.ShouldNotBeNull();
        dispatcher.ShouldBeOfType<DomainEventDispatcher>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersMessagePublisher()
    {
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();
        services.AddLogging();

        services.AddInfrastructureServices(configuration);

        var serviceDescriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IMessagePublisher));
        serviceDescriptor.ShouldNotBeNull();
        serviceDescriptor!.ImplementationType.ShouldBe(typeof(RabbitMQMessagePublisher));
        serviceDescriptor.Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenMessagePublisherIsSingleton()
    {
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();
        services.AddLogging();

        services.AddInfrastructureServices(configuration);

        var serviceDescriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IMessagePublisher));
        serviceDescriptor.ShouldNotBeNull();
        serviceDescriptor!.Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRepositoryIsScoped()
    {
        var services = new ServiceCollection();
        // Fourni par AddSharedApiDefaults dans l'API ; l'intercepteur RLS de Patients le lit à l'ouverture de connexion.
        services.AddSingleton(Moq.Mock.Of<Healthy.Shared.Application.Identity.ICurrentUser>());
        var configuration = CreateMockConfiguration();

        services.AddInfrastructureServices(configuration);

        var serviceProvider = services.BuildServiceProvider();
        var scope1 = serviceProvider.CreateScope();
        var scope2 = serviceProvider.CreateScope();

        var repository1 = scope1.ServiceProvider.GetService<IPatientRepository>();
        var repository2 = scope2.ServiceProvider.GetService<IPatientRepository>();

        repository1.ShouldNotBe(repository2);
    }

    private static IConfiguration CreateMockConfiguration()
    {
        var inMemorySettings = new Dictionary<string, string?>
        {
            { "ConnectionStrings:DefaultConnection", "Host=localhost;Database=testdb;Username=test;Password=test" },
            { "ConnectionStrings:RabbitMQ", "amqp://guest:guest@localhost:5672/" },
            { "RabbitMQ:ExchangeName", "test.exchange" }
        };
        return new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();
    }
}
