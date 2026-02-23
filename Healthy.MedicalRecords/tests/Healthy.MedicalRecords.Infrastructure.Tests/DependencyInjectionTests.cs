using Healthy.MedicalRecords.Application;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.MedicalRecords.Infrastructure.Persistence;
using Healthy.MedicalRecords.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.MedicalRecords.Infrastructure.Tests;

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
        services.AddInfrastructureServices(CreateMockConfiguration());
        services.BuildServiceProvider().GetService<MedicalRecordDbContext>().ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersMedicalRecordRepository()
    {
        var services = new ServiceCollection();
        services.AddInfrastructureServices(CreateMockConfiguration());
        var repository = services.BuildServiceProvider().GetService<IMedicalRecordRepository>();
        repository.ShouldNotBeNull();
        repository.ShouldBeOfType<MedicalRecordRepository>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersDomainEventDispatcher()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();
        services.AddLogging();
        services.AddInfrastructureServices(CreateMockConfiguration());

        var dispatcher = services.BuildServiceProvider().GetService<IDomainEventDispatcher>();
        dispatcher.ShouldNotBeNull();
        dispatcher.ShouldBeOfType<DomainEventDispatcher>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRegistersMessagePublisher()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices(CreateMockConfiguration());

        var serviceDescriptor = services.FirstOrDefault(s => s.ServiceType == typeof(IMessagePublisher));
        serviceDescriptor.ShouldNotBeNull();
        serviceDescriptor!.ImplementationType.ShouldBe(typeof(RabbitMQMessagePublisher));
        serviceDescriptor.Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingInfrastructureServices_ThenRepositoryIsScoped()
    {
        var services = new ServiceCollection();
        services.AddInfrastructureServices(CreateMockConfiguration());

        var serviceProvider = services.BuildServiceProvider();
        var scope1 = serviceProvider.CreateScope();
        var scope2 = serviceProvider.CreateScope();

        var repository1 = scope1.ServiceProvider.GetService<IMedicalRecordRepository>();
        var repository2 = scope2.ServiceProvider.GetService<IMedicalRecordRepository>();

        repository1.ShouldNotBe(repository2);
    }

    private static IConfiguration CreateMockConfiguration()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "ConnectionStrings:DefaultConnection", "Host=localhost;Database=testdb;Username=test;Password=test" },
                { "ConnectionStrings:RabbitMQ", "amqp://guest:guest@localhost:5672/" },
                { "RabbitMQ:ExchangeName", "test.exchange" }
            })
            .Build();
    }
}
