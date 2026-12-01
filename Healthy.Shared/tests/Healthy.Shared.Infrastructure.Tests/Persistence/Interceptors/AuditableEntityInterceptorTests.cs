using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Persistence.Interceptors;

/// <summary>
/// Tests unitaires de <c>AuditableEntityInterceptor</c>.
/// </summary>
public class AuditableEntityInterceptorTests : IDisposable
{
    private readonly TestAuditDbContext _context;
    private readonly AuditableEntityInterceptor _interceptor;

    public AuditableEntityInterceptorTests()
    {
        var options = new DbContextOptionsBuilder<TestAuditDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _interceptor = new AuditableEntityInterceptor();
        _context = new TestAuditDbContext(options, _interceptor);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task GivenNewEntity_WhenSaving_ThenSetsCreatedAt()
    {
        // Arrange
        var entity = new TestAuditEntity { Name = "Test" };
        _context.TestEntities.Add(entity);

        // Act
        await _context.SaveChangesAsync();

        // Assert
        entity.CreatedAt.ShouldNotBe(default);
        entity.CreatedAt.ShouldBeLessThanOrEqualTo(DateTime.UtcNow);
    }

    [Fact]
    public async Task GivenNewEntity_WhenSaving_ThenSetsUpdatedAt()
    {
        // Arrange
        var entity = new TestAuditEntity { Name = "Test" };
        _context.TestEntities.Add(entity);

        // Act
        await _context.SaveChangesAsync();

        // Assert
        entity.UpdatedAt.ShouldNotBe(default);
        entity.UpdatedAt.ShouldBeLessThanOrEqualTo(DateTime.UtcNow);
    }

    [Fact]
    public async Task GivenModifiedEntity_WhenSaving_ThenUpdatesUpdatedAt()
    {
        // Arrange
        var entity = new TestAuditEntity { Name = "Original" };
        _context.TestEntities.Add(entity);
        await _context.SaveChangesAsync();

        var originalUpdatedAt = entity.UpdatedAt;
        await Task.Delay(10);

        entity.Name = "Updated";
        _context.Entry(entity).State = EntityState.Modified;

        // Act
        await _context.SaveChangesAsync();

        // Assert
        entity.UpdatedAt.ShouldBeGreaterThan(originalUpdatedAt);
    }

    [Fact]
    public async Task GivenSoftDeletedEntity_WhenSaving_ThenSkipsAuditUpdate()
    {
        // Arrange
        var entity = new TestAuditEntity { Name = "ToDelete" };
        _context.TestEntities.Add(entity);
        await _context.SaveChangesAsync();

        var originalUpdatedAt = entity.UpdatedAt;
        await Task.Delay(10);

        entity.Delete();
        var updatedAtAfterDelete = entity.UpdatedAt;
        _context.Entry(entity).State = EntityState.Modified;

        await Task.Delay(10);

        // Act
        await _context.SaveChangesAsync();

        // Assert
        entity.UpdatedAt.ShouldBe(updatedAtAfterDelete);
        entity.DeletedAt.ShouldNotBeNull();
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
