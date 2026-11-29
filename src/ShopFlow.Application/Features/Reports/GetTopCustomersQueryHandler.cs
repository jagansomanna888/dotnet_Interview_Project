using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Reports;

/// <summary>Top spenders; SQL uses DENSE_RANK() so customers with equal spend share a rank (Handbook §15.3).</summary>
internal sealed class GetTopCustomersQueryHandler(IReportQueries reports)
    : IQueryHandler<GetTopCustomersQuery, IReadOnlyList<TopCustomerDto>>
{
    public async Task<Result<IReadOnlyList<TopCustomerDto>>> HandleAsync(GetTopCustomersQuery query, CancellationToken cancellationToken)
    {
        // Clamp: "Top = 1000000" must not turn into a huge query (Handbook §12.10).
        var top = Math.Clamp(query.Top, 1, 100);

        IReadOnlyList<TopCustomerDto> rows = await reports.GetTopCustomersAsync(top, cancellationToken);
        return Result.Success(rows);
    }
}
