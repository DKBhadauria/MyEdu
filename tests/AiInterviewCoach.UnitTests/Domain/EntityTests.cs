using AiInterviewCoach.Domain.Common;
using FluentAssertions;
using Xunit;

namespace AiInterviewCoach.UnitTests.Domain;

public class EntityTests
{
    private class TestEntity : Entity
    {
        public void Touch() => MarkUpdated();
    }

    private class AnotherEntity : Entity { }

    [Fact]
    public void Entity_ShouldInitializeWithUniqueIdAndUtcCreatedAt()
    {
        var entity = new TestEntity();

        entity.Id.Should().NotBeEmpty();
        entity.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(2));
        entity.UpdatedAt.Should().BeNull();
    }

    [Fact]
    public void Entity_MarkUpdated_ShouldSetUpdatedAtTimestamp()
    {
        var entity = new TestEntity();
        entity.Touch();

        entity.UpdatedAt.Should().NotBeNull();
        entity.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Entities_WithSameIdAndType_ShouldBeEqual()
    {
        var id = Guid.NewGuid();
        var entity1 = new TestEntityCustomId(id);
        var entity2 = new TestEntityCustomId(id);

        entity1.Should().Be(entity2);
        (entity1 == entity2).Should().BeTrue();
    }

    [Fact]
    public void Entities_WithDifferentTypesOrIds_ShouldNotBeEqual()
    {
        var id = Guid.NewGuid();
        var entity1 = new TestEntityCustomId(id);
        var entity2 = new AnotherEntity();

        entity1.Should().NotBe(entity2);
        (entity1 != entity2).Should().BeTrue();
    }

    private class TestEntityCustomId : Entity
    {
        public TestEntityCustomId(Guid id)
        {
            Id = id;
        }
    }
}
