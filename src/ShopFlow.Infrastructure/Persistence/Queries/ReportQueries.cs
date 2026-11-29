using Dapper;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Features;

namespace ShopFlow.Infrastructure.Persistence.Queries;

/// <summary>
/// Reporting queries in raw SQL with <b>Dapper</b> (Handbook §14.8).
/// </summary>
/// <remarks>
/// <para><b>Why Dapper and not EF Core here?</b> Reports use GROUP BY, window functions (DENSE_RANK, running totals) and
/// read-only aggregates. Hand-written SQL is easier to tune and to read for a DBA, and Dapper maps the result rows to our
/// DTO records with almost no overhead (it is a thin extension over <c>DbConnection</c>). EF Core is for the write model
/// and simple reads; Dapper for heavy reads – the "right tool for each job" answer in interviews.</para>
/// <para><b>SQL injection (Handbook §13.5):</b> values NEVER get concatenated or interpolated into the SQL text. They are
/// passed as parameters (<c>@From</c>, <c>@TopN</c>); the database receives the statement and the values separately,
/// so a value can never change the structure of the statement. Never write <c>$"... WHERE Region = '{region}'"</c>.</para>
/// <para>The table and column names below are exactly what the EF Core configurations create
/// (see <c>Persistence/Configurations</c>): <c>Orders(Total_Amount, PaidAtUtc, Status, Region, CustomerId)</c>,
/// <c>Users(Id, FullName, Email)</c>. Money columns are <c>{Property}_Amount</c> because of the complex-type mapping.</para>
/// <para>Dapper maps a positional record by CONSTRUCTOR, so each column alias must match the constructor parameter name AND
/// type exactly. That is why we CAST (e.g. DENSE_RANK returns bigint, our DTO wants int).</para>
/// </remarks>
public sealed class ReportQueries(IDbConnectionFactory connectionFactory) : IReportQueries
{
    // Revenue only counts orders that were actually paid. Status is stored as text (value conversion, Handbook §14.9).
    private const string RevenueStatuses = "N'Paid', N'Shipped', N'Delivered'";

    public async Task<IReadOnlyList<SalesByRegionDto>> GetSalesByRegionAsync(int year, CancellationToken cancellationToken = default)
    {
        // WHERE filters ROWS before grouping; HAVING would filter groups after (Handbook §15.3).
        // The date range "from >= Jan 1 AND to < Jan 1 next year" lets SQL Server use an index on the date column
        // (SARGable); wrapping the column in YEAR(col) = @year would force a scan (Handbook §15.6).
        const string sql = $"""
            SELECT
                o.Region                                  AS Region,
                COUNT(*)                                  AS OrderCount,
                CAST(SUM(o.Total_Amount) AS decimal(18,2)) AS Revenue
            FROM Orders AS o
            WHERE o.Status IN ({RevenueStatuses})
              AND o.PaidAtUtc >= @From
              AND o.PaidAtUtc <  @To
            GROUP BY o.Region
            ORDER BY Revenue DESC;
            """;
        // ^ The interpolated part is a COMPILE-TIME CONSTANT (RevenueStatuses), not user input, so this is safe.
        //   Everything the caller controls (year) travels as a parameter.

        await using var connection = await connectionFactory.CreateOpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<SalesByRegionDto>(
            new CommandDefinition(sql, YearRange(year), cancellationToken: cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<TopCustomerDto>> GetTopCustomersAsync(int top, CancellationToken cancellationToken = default)
    {
        // DENSE_RANK() (Handbook §15.3): equal totals get the SAME rank and the next rank has no gap (1,1,2).
        // RANK would give 1,1,3; ROW_NUMBER would give 1,2,3 and break ties arbitrarily.
        // A window function cannot be used in WHERE, so the ranking lives in a CTE and the outer query filters it.
        // Because of ties, more than @TopN rows can be returned – that is the intended meaning of "top N ranks".
        // INNER JOIN Users (Handbook §15.2): customers without paid orders do not appear.
        const string sql = $"""
            WITH Ranked AS (
                SELECT
                    u.Id                                       AS CustomerId,
                    u.FullName                                 AS FullName,
                    u.Email                                    AS Email,
                    COUNT(o.Id)                                AS OrderCount,
                    CAST(SUM(o.Total_Amount) AS decimal(18,2)) AS TotalSpent,
                    CAST(DENSE_RANK() OVER (ORDER BY SUM(o.Total_Amount) DESC) AS int) AS [Rank]
                FROM Orders AS o
                INNER JOIN Users AS u ON u.Id = o.CustomerId
                WHERE o.Status IN ({RevenueStatuses})
                GROUP BY u.Id, u.FullName, u.Email
            )
            SELECT CustomerId, FullName, Email, OrderCount, TotalSpent, [Rank]
            FROM Ranked
            WHERE [Rank] <= @TopN
            ORDER BY [Rank], FullName;
            """;

        await using var connection = await connectionFactory.CreateOpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<TopCustomerDto>(
            new CommandDefinition(sql, new { TopN = Math.Clamp(top, 1, 100) }, cancellationToken: cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<MonthlyRevenueDto>> GetMonthlyRevenueAsync(int year, CancellationToken cancellationToken = default)
    {
        // RUNNING TOTAL (Handbook §15.3): SUM(...) OVER (ORDER BY ...) adds up all rows from the first month to the current one.
        // ROWS UNBOUNDED PRECEDING is explicit on purpose: the default frame (RANGE) is slower and treats equal values as one.
        // The CTE first reduces orders to one row per month (GROUP BY), then the window runs over those 12 rows.
        const string sql = $"""
            WITH Monthly AS (
                SELECT
                    YEAR(o.PaidAtUtc)  AS [Year],
                    MONTH(o.PaidAtUtc) AS [Month],
                    SUM(o.Total_Amount) AS Revenue
                FROM Orders AS o
                WHERE o.Status IN ({RevenueStatuses})
                  AND o.PaidAtUtc >= @From
                  AND o.PaidAtUtc <  @To
                GROUP BY YEAR(o.PaidAtUtc), MONTH(o.PaidAtUtc)
            )
            SELECT
                [Year],
                [Month],
                CAST(Revenue AS decimal(18,2)) AS Revenue,
                CAST(SUM(Revenue) OVER (ORDER BY [Year], [Month] ROWS UNBOUNDED PRECEDING) AS decimal(18,2)) AS RunningTotal
            FROM Monthly
            ORDER BY [Year], [Month];
            """;

        await using var connection = await connectionFactory.CreateOpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<MonthlyRevenueDto>(
            new CommandDefinition(sql, YearRange(year), cancellationToken: cancellationToken));
        return rows.ToList();
    }

    // Half-open range [Jan 1, Jan 1 next year). Dates are stored as UTC (offset 0), so we build UTC boundaries.
    private static object YearRange(int year) => new
    {
        From = new DateTimeOffset(year, 1, 1, 0, 0, 0, TimeSpan.Zero),
        To = new DateTimeOffset(year + 1, 1, 1, 0, 0, 0, TimeSpan.Zero)
    };
}
