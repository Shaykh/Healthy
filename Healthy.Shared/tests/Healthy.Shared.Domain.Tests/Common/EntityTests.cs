using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Shared.Domain.Tests.Common;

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
        var entity = new TestEntity();
        entity.Id.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void GivenGuidConstructor_WhenCreatingEntity_ThenIdIsSet()
    {
        var id = Guid.NewGuid();
        var entity = new TestEntity(id);
        entity.Id.ShouldBe(id);
    }

    [Fact]
    public void GivenTwoEntitiesWithSameId_WhenComparing_ThenTheyAreEqual()
    {
        var id = Guid.NewGuid();
        var entity1 = new TestEntity(id);
        var entity2 = new TestEntity(id);
        entity1.Equals(entity2).ShouldBeTrue();
        (entity1 == entity2).ShouldBeTrue();
        entity1.GetHashCode().ShouldBe(entity2.GetHashCode());
    }

    [Fact]
    public void GivenTwoEntitiesWithDifferentIds_WhenComparing_ThenTheyAreNotEqual()
    {
        var entity1 = new TestEntity(Guid.NewGuid());
        var entity2 = new TestEntity(Guid.NewGuid());
        entity1.Equals(entity2).ShouldBeFalse();
        (entity1 != entity2).ShouldBeTrue();
    }

    [Fact]
    public void GivenEntity_WhenComparingWithNull_ThenTheyAreNotEqual()
    {
        var entity = new TestEntity();
        entity.Equals(null).ShouldBeFalse();
        (entity == null).ShouldBeFalse();
        (entity != null).ShouldBeTrue();
    }

    [Fact]
    public void GivenTwoNullEntities_WhenComparing_ThenTheyAreEqual()
    {
        TestEntity? entity1 = null;
        TestEntity? entity2 = null;
        (entity1 == entity2).ShouldBeTrue();
    }

    [Fact]
    public void GivenEntityAndDifferentType_WhenComparing_ThenTheyAreNotEqual()
    {
        var entity = new TestEntity();
        var differentObject = new object();
        entity.Equals(differentObject).ShouldBeFalse();
    }

    [Fact]
    public void GivenSameEntityInstance_WhenComparing_ThenTheyAreEqual()
    {
        var entity = new TestEntity();
        entity.Equals(entity).ShouldBeTrue();
        var sameEntity = entity;
        (entity == sameEntity).ShouldBeTrue();
    }

    [Fact]
    public void GivenEntity_WhenGettingHashCode_ThenHashCodeIsBasedOnId()
    {
        var id = Guid.NewGuid();
        var entity = new TestEntity(id);
        var hashCode = entity.GetHashCode();
        hashCode.ShouldBe(id.GetHashCode());
    }
}
