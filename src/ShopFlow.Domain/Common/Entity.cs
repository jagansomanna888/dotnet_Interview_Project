namespace ShopFlow.Domain.Common;

/// <summary>
/// Base class for every entity. An entity is an object with an IDENTITY:
/// two orders with the same data are still two different orders because their Id differs.
/// </summary>
/// <remarks>
/// Concepts shown here:
/// <list type="bullet">
/// <item><b>abstract class</b> – cannot be created with <c>new Entity()</c>; only child classes can (Handbook §2.3).</item>
/// <item><b>Encapsulation</b> – <c>Id</c> has a <c>protected set</c>, so outside code cannot change it (Handbook §2.2).</item>
/// <item><b>Equality</b> – classes compare by REFERENCE by default. We override <c>Equals</c> AND
/// <c>GetHashCode</c> so two instances with the same Id are equal (Handbook §1.9).</item>
/// </list>
/// </remarks>
public abstract class Entity : IEquatable<Entity>
{
    /// <summary>
    /// Guid version 7 is time-ordered, so new rows are inserted at the END of a clustered index
    /// instead of at random positions. That avoids index fragmentation in SQL Server (Handbook §15.1).
    /// </summary>
    public Guid Id { get; protected set; } = Guid.CreateVersion7();

    public bool Equals(Entity? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;   // same object in memory
        return GetType() == other.GetType() && Id == other.Id;
    }

    public override bool Equals(object? obj) => obj is Entity other && Equals(other);

    // Interview: "Why override GetHashCode when you override Equals?"
    // Dictionary/HashSet look at the hash code FIRST. Equal objects must give equal hash codes.
    public override int GetHashCode() => HashCode.Combine(GetType(), Id);

    public static bool operator ==(Entity? left, Entity? right) => Equals(left, right);
    public static bool operator !=(Entity? left, Entity? right) => !Equals(left, right);
}
