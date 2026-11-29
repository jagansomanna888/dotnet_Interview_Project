namespace ShopFlow.Domain.Common;

/// <summary>
/// Entities that record who created/changed them and when.
/// The values are filled AUTOMATICALLY by an EF Core SaveChanges interceptor
/// (see Infrastructure/Persistence/Interceptors), so no business code has to remember it.
/// Handbook §14.9 – "Interceptors: set CreatedBy / UpdatedAt automatically".
/// </summary>
/// <remarks>
/// Interface Segregation (Handbook §3.1 "I"): small, focused interfaces.
/// An entity can be auditable without being soft-deletable, and the other way round.
/// </remarks>
public interface IAuditableEntity
{
    DateTimeOffset CreatedAtUtc { get; set; }
    string? CreatedBy { get; set; }
    DateTimeOffset? ModifiedAtUtc { get; set; }
    string? ModifiedBy { get; set; }
}

/// <summary>
/// Entities that are never physically deleted. A "delete" just sets <see cref="IsDeleted"/>.
/// EF Core adds <c>WHERE IsDeleted = 0</c> to every query with a global query filter (Handbook §14.9).
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTimeOffset? DeletedAtUtc { get; set; }
}
