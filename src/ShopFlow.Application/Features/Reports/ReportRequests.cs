using ShopFlow.Application.Abstractions.Messaging;

namespace ShopFlow.Application.Features.Reports;

// Read-only reporting queries, served by Dapper with hand-written SQL (Handbook §14.8, §15.3).

public sealed record GetSalesByRegionQuery(int Year) : IQuery<IReadOnlyList<SalesByRegionDto>>;

/// <summary>Uses DENSE_RANK() in SQL to rank customers by spend.</summary>
public sealed record GetTopCustomersQuery(int Top = 10) : IQuery<IReadOnlyList<TopCustomerDto>>;

/// <summary>Uses SUM() OVER (ORDER BY ...) for a running total.</summary>
public sealed record GetMonthlyRevenueQuery(int Year) : IQuery<IReadOnlyList<MonthlyRevenueDto>>;
