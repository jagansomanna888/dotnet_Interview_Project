using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Reports;

/// <summary>Delegates to the Dapper-based report query (raw SQL: GROUP BY region, Handbook §14.8, §15.3).</summary>
internal sealed class GetSalesByRegionQueryHandler(IReportQueries reports)
    : IQueryHandler<GetSalesByRegionQuery, IReadOnlyList<SalesByRegionDto>>
{
    public async Task<Result<IReadOnlyList<SalesByRegionDto>>> HandleAsync(GetSalesByRegionQuery query, CancellationToken cancellationToken)
    {
        // Thin handler on purpose: the SQL is the logic. Result.Success<T> picks the generic overload so the
        // interface type IReadOnlyList<T> is kept as the result type.
        IReadOnlyList<SalesByRegionDto> rows = await reports.GetSalesByRegionAsync(query.Year, cancellationToken);
        return Result.Success(rows);
    }
}
