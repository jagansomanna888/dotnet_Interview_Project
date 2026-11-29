using System.Data.Common;

namespace ShopFlow.Infrastructure.Persistence;

/// <summary>
/// Creates raw ADO.NET connections for code that bypasses EF Core (Dapper reports, Handbook §14.8).
/// An abstraction so tests can supply another database or a fake.
/// </summary>
public interface IDbConnectionFactory
{
    /// <summary>Returns a NEW, already OPEN connection. The caller owns it and must dispose it (<c>await using</c>, Handbook §7.3).</summary>
    Task<DbConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default);
}
