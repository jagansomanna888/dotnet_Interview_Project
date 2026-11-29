using ShopFlow.Application.Common;
using ShopFlow.Application.Features;

namespace ShopFlow.Application.Abstractions.Queries;

// =====================================================================================
//  READ side of CQRS (Handbook §18.3).
//
//  Queries skip the domain model entirely: Infrastructure projects straight from SQL
//  into DTOs using AsNoTracking + Select (EF Core) or Dapper. That is faster than loading
//  full entities and mapping them (Handbook §14.3, §14.4, §14.8).
// =====================================================================================

public interface IProductQueries
{
    Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<ProductDto>> ListAsync(ProductFilter filter, CancellationToken cancellationToken = default);
}

public interface IOrderQueries
{
    Task<OrderDetailsDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Offset pagination with filters.</summary>
    Task<PagedResult<OrderSummaryDto>> SearchAsync(OrderSearchCriteria criteria, CancellationToken cancellationToken = default);

    /// <summary>
    /// Keyset pagination: returns orders older than (<paramref name="beforeCreatedAtUtc"/>, <paramref name="beforeId"/>),
    /// newest first. Pass nulls for the first page.
    /// </summary>
    Task<IReadOnlyList<OrderSummaryDto>> GetFeedAsync(
        Guid customerId, DateTimeOffset? beforeCreatedAtUtc, Guid? beforeId, int pageSize,
        CancellationToken cancellationToken = default);
}

/// <summary>Reporting queries written in raw SQL with Dapper (Handbook §14.8, §15.3).</summary>
public interface IReportQueries
{
    Task<IReadOnlyList<SalesByRegionDto>> GetSalesByRegionAsync(int year, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TopCustomerDto>> GetTopCustomersAsync(int top, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MonthlyRevenueDto>> GetMonthlyRevenueAsync(int year, CancellationToken cancellationToken = default);
}
