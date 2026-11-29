using ShopFlow.Domain.Common;

namespace ShopFlow.Domain.UnitTests;

/// <summary>
/// Concept: <b>reference equality vs identity equality</b> (Handbook §1.9). Classes compare by reference by default.
/// <see cref="Entity"/> overrides Equals AND GetHashCode so two objects with the same Id are "the same entity",
/// which makes HashSet / Dictionary behave correctly.
/// </summary>
public class EntityEqualityTests
{
    // Private test doubles. Entity.Id has a protected setter, so a subclass is the way to choose an Id in a test.
    private sealed class FakeEntity : Entity
    {
        public FakeEntity(Guid id) => Id = id;
    }

    private sealed class OtherFakeEntity : Entity
    {
        public OtherFakeEntity(Guid id) => Id = id;
    }

    // A class WITHOUT Equals/GetHashCode overrides: the default reference equality, for comparison.
    private sealed class PlainClass(Guid id)
    {
        public Guid Id { get; } = id;
    }

    [Fact]
    public void Equals_SameId_ReturnsTrueEvenForDifferentInstances()
    {
        // Arrange – two separate objects in memory with the same Id (e.g. loaded by two different queries).
        var id = Guid.NewGuid();
        var first = new FakeEntity(id);
        var second = new FakeEntity(id);

        // Assert
        Assert.False(ReferenceEquals(first, second));
        Assert.True(first.Equals(second));
        Assert.True(first == second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());   // the Equals/GetHashCode contract
    }

    [Fact]
    public void Equals_DifferentId_ReturnsFalse()
    {
        var first = new FakeEntity(Guid.NewGuid());
        var second = new FakeEntity(Guid.NewGuid());

        Assert.NotEqual(first, second);
        Assert.True(first != second);
    }

    [Fact]
    public void Equals_SameIdButDifferentType_ReturnsFalse()
    {
        // Arrange – an Order and a Product could never be "the same" just because their Guids match.
        var id = Guid.NewGuid();

        // Assert
        Assert.False(new FakeEntity(id).Equals(new OtherFakeEntity(id)));
    }

    [Fact]
    public void HashSet_TwoInstancesWithSameId_StoresOnlyOne()
    {
        // Arrange
        var id = Guid.NewGuid();
        var set = new HashSet<FakeEntity>();

        // Act – HashSet checks GetHashCode first, then Equals.
        var addedFirst = set.Add(new FakeEntity(id));
        var addedSecond = set.Add(new FakeEntity(id));

        // Assert
        Assert.True(addedFirst);
        Assert.False(addedSecond);
        Assert.Single(set);
    }

    [Fact]
    public void HashSet_PlainClassWithoutOverrides_StoresBothInstances()
    {
        // Arrange – contrast: without overriding Equals/GetHashCode, two objects with equal data are still two entries.
        var id = Guid.NewGuid();
        var set = new HashSet<PlainClass> { new(id), new(id) };

        // Assert
        Assert.Equal(2, set.Count);
    }

    [Fact]
    public void Equals_Null_ReturnsFalse()
    {
        var entity = new FakeEntity(Guid.NewGuid());

        Assert.False(entity.Equals(null));
        Assert.True(entity != null);
    }
}
