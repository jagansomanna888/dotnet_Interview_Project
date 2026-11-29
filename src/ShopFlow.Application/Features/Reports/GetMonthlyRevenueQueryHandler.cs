using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Reports;

/// <summary>Revenue per month with a running total; SQL uses SUM() OVER (ORDER BY ...) (Handbook §15.3).</summary>
internal sealed class GetMonthlyRevenueQueryHandler(IReportQueries reports)
    : IQueryHandler<GetMonthlyRevenueQuery, IReadOnlyList<MonthlyRevenueDto>>
{
    public async Task<Result<IReadOnlyList<MonthlyRevenueDto>>> HandleAsync(GetMonthlyRevenueQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<MonthlyRevenueDto> rows = await reports.GetMonthlyRevenueAsync(query.Year, cancellationToken);
        return Result.Success(rows);
    }
}
