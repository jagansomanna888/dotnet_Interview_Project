using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace ShopFlow.Infrastructure.Persistence;

/// <summary>
/// SQL Server implementation of <see cref="IDbConnectionFactory"/>.
/// </summary>
/// <remarks>
/// Registered as SINGLETON: it only stores the connection string (immutable, thread-safe) and creates a new
/// <see cref="SqlConnection"/> per call. Connections themselves are cheap to create because ADO.NET keeps a
/// CONNECTION POOL behind the scenes; "new + Open + Dispose" per query is the correct pattern (Handbook §7.3, §11.3).
/// </remarks>
public sealed class SqlConnectionFactory(string connectionString) : IDbConnectionFactory
{
    public async Task<DbConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            // If Open fails the caller never receives the object, so we must dispose it ourselves (Handbook §7.3).
            await connection.DisposeAsync();
            throw;   // "throw;" keeps the original stack trace (Handbook §8.2)
        }
    }
}
