using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Common;

namespace ShopFlow.Application.Features.Orders;

// Order use cases. The customer is taken from ICurrentUser (the JWT), never from the request body,
// so a user cannot place or read orders on someone else's behalf (Handbook §13.5 broken access control).

public sealed record PlaceOrderCommand(IReadOnlyList<PlaceOrderItem> Items, AddressDto ShippingAddress, string? DiscountCode)
    : ICommand<PlaceOrderResponse>;

/// <param name="Provider">Payment gateway key, e.g. "fakepay" or "simcard" (keyed services, Handbook §3.4).</param>
public sealed record PayOrderCommand(Guid OrderId, string Provider) : ICommand<PaymentReceiptDto>;

/// <summary>Region check ("SameRegion" policy) is done by the API with IAuthorizationService before sending this.</summary>
public sealed record ShipOrderCommand(Guid OrderId) : ICommand;

public sealed record CancelOrderCommand(Guid OrderId, string Reason) : ICommand;

/// <summary>Customers may only read their own orders; managers/admins may read any.</summary>
public sealed record GetOrderByIdQuery(Guid OrderId) : IQuery<OrderDetailsDto>;

/// <summary>Offset paging. For customers the CustomerId filter is forced to their own id.</summary>
public sealed record SearchOrdersQuery(OrderSearchCriteria Criteria) : IQuery<PagedResult<OrderSummaryDto>>;

/// <summary>Keyset ("infinite scroll") paging of the current customer's orders (Handbook §12.10).</summary>
public sealed record GetMyOrdersFeedQuery(string? Cursor, int PageSize = 20) : IQuery<KeysetPage<OrderSummaryDto>>;
