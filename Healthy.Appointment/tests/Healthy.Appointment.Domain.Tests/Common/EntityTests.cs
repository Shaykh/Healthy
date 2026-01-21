using Healthy.Appointment.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.Common;

// Test entity class for testing Entity base class
internal class TestEntity : Entity
{
    public TestEntity() : base()
    {
    }

    public TestEntity(Guid id) : base(id)
    {
    }
}

public class EntityTests
{
    [Fact]
    public void GivenParameterlessConstructor_WhenCreatingEntity_ThenNewGuidIsGenerated()
    {
        // Arrange & Act
        var entity = new TestEntity();

        // Assert
        entity.Id.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void GivenGuidConstructor_WhenCreatingEntity_ThenIdIsSet()
    {
        // Arrange
        var id = Guid.NewGuid();

        // Act
        var entity = new TestEntity(id);

        // Assert
        entity.Id.ShouldBe(id);
    }

    [Fact]
    public void GivenTwoEntitiesWithSameId_WhenComparing_ThenTheyAreEqual()
    {
        // Arrange
        var id = Guid.NewGuid();
        var entity1 = new TestEntity(id);
        var entity2 = new TestEntity(id);

        // Act & Assert
        entity1.Equals(entity2).ShouldBeTrue();
        (entity1 == entity2).ShouldBeTrue();
        entity1.GetHashCode().ShouldBe(entity2.GetHashCode());
    }

    [Fact]
    public void GivenTwoEntitiesWithDifferentIds_WhenComparing_ThenTheyAreNotEqual()
    {
        // Arrange
        var entity1 = new TestEntity(Guid.NewGuid());
        var entity2 = new TestEntity(Guid.NewGuid());

        // Act & Assert
        entity1.Equals(entity2).ShouldBeFalse();
        (entity1 != entity2).ShouldBeTrue();
    }

    [Fact]
    public void GivenEntity_WhenComparingWithNull_ThenTheyAreNotEqual()
    {
        // Arrange
        var entity = new TestEntity();

        // Act & Assert
        entity.Equals(null).ShouldBeFalse();
        (entity == null).ShouldBeFalse();
        (entity != null).ShouldBeTrue();
    }

    [Fact]
    public void GivenTwoNullEntities_WhenComparing_ThenTheyAreEqual()
    {
        // Arrange
        TestEntity? entity1 = null;
        TestEntity? entity2 = null;

        // Act & Assert
        (entity1 == entity2).ShouldBeTrue();
    }

    [Fact]
    public void GivenEntityAndDifferentType_WhenComparing_ThenTheyAreNotEqual()
    {
        // Arrange
        var entity = new TestEntity();
        var differentObject = new object();

        // Act & Assert
        entity.Equals(differentObject).ShouldBeFalse();
    }

    [Fact]
    public void GivenSameEntityInstance_WhenComparing_ThenTheyAreEqual()
    {
        // Arrange
        var entity = new TestEntity();

        // Act & Assert
        entity.Equals(entity).ShouldBeTrue();
        var sameEntity = entity;
        (entity == sameEntity).ShouldBeTrue();
    }

    [Fact]
    public void GivenEntity_WhenGettingHashCode_ThenHashCodeIsBasedOnId()
    {
        // Arrange
        var id = Guid.NewGuid();
        var entity = new TestEntity(id);

        // Act
        var hashCode = entity.GetHashCode();

        // Assert
        hashCode.ShouldBe(id.GetHashCode());
    }
}
