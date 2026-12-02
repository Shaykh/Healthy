using Healthy.Appointment.Application;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Appointment.Infrastructure.Tests;

/// <summary>
/// Tests unitaires de l'injection de dépendances de la couche Infrastructure.
/// </summary>
public class DependencyInjectionTests
{
    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenReturnsServiceCollection()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Act
        var result = services.AddInfrastructureServices(configuration);

        // Assert
        result.ShouldBe(services);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersDbContext()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Act
        services.AddInfrastructureServices(configuration);

        // Assert
        var serviceProvider = services.BuildServiceProvider();
        var dbContext = serviceProvider.GetService<AppointmentDbContext>();
        dbContext.ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersAppointmentRepository()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Act
        services.AddInfrastructureServices(configuration);

        // Assert
        var serviceProvider = services.BuildServiceProvider();
        var repository = serviceProvider.GetService<IAppointmentRepository>();
        repository.ShouldNotBeNull();
        repository.ShouldBeOfType<AppointmentRepository>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersDomainEventDispatcher()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Add required dependencies for DomainEventDispatcher
        services.AddApplicationServices(); // Enregistre les gestionnaires CQRS
        services.AddLogging();

        // Act
        services.AddInfrastructureServices(configuration);

        // Assert
        var serviceProvider = services.BuildServiceProvider();
        var dispatcher = serviceProvider.GetService<IDomainEventDispatcher>();
        dispatcher.ShouldNotBeNull();
        dispatcher.ShouldBeOfType<DomainEventDispatcher>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersMessagePublisher()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Add required dependencies for RabbitMQMessagePublisher
        services.AddLogging();

        // Act
        services.AddInfrastructureServices(configuration);

        // Assert
        // Note: RabbitMQMessagePublisher requires a real RabbitMQ connection to instantiate
        // So we verify the registration exists, but don't try to resolve it
        var serviceDescriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IMessagePublisher));
        serviceDescriptor.ShouldNotBeNull();
        serviceDescriptor.ImplementationType.ShouldBe(typeof(RabbitMQMessagePublisher));
        serviceDescriptor.Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenMessagePublisherIsSingleton()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Add required dependencies
        services.AddLogging();

        // Act
        services.AddInfrastructureServices(configuration);

        // Assert
        // Verify the service is registered as Singleton
        var serviceDescriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IMessagePublisher));
        serviceDescriptor.ShouldNotBeNull();
        serviceDescriptor.Lifetime.ShouldBe(ServiceLifetime.Singleton);

        // Note: We can't actually resolve it without a real RabbitMQ connection
        // but we can verify the registration is correct
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRepositoryIsScoped()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Act
        services.AddInfrastructureServices(configuration);

        // Assert
        var serviceProvider = services.BuildServiceProvider();
        var scope1 = serviceProvider.CreateScope();
        var scope2 = serviceProvider.CreateScope();

        var repository1 = scope1.ServiceProvider.GetService<IAppointmentRepository>();
        var repository2 = scope2.ServiceProvider.GetService<IAppointmentRepository>();

        repository1.ShouldNotBe(repository2); // Different instances for Scoped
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
