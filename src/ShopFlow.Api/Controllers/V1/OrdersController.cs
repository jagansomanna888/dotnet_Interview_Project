using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopFlow.Api.Authorization;
using ShopFlow.Api.Contracts;
using ShopFlow.Api.ErrorHandling;
using ShopFlow.Api.Extensions;
using ShopFlow.Api.Filters;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Common;
using ShopFlow.Application.Features;
using ShopFlow.Application.Features.Orders;

namespace ShopFlow.Api.Controllers.V1;

/// <summary>
/// Order workflow: place, read, search, pay, ship, cancel. Every action needs a signed-in user.
/// </summary>
/// <remarks>
/// The customer id is never accepted from the request: handlers read it from the JWT through ICurrentUser,
/// which prevents broken access control (Handbook §13.5).
/// <c>[ServiceFilter]</c> adds the audit filter to every action in this controller (Handbook §12.6).
/// </remarks>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")] // -> api/v1/orders
[Authorize]                                        // default: any authenticated user; actions tighten it with policies
[ServiceFilter(typeof(AuditActionFilter))]
[EnableRateLimiting(ServiceCollectionExtensions.ApiRateLimitPolicy)]
[Produces("application/json")]
public sealed class OrdersController(ISender sender, IAuthorizationService authorizationService) : ControllerBase
{
    /// <summary>Places an order for the signed-in customer. Returns 201 and a Location header.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.CustomerOnly)]
    [ProducesResponseType<PlaceOrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlaceOrderResponse>> Place(PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        var command = new PlaceOrderCommand(request.Items, request.ShippingAddress, request.DiscountCode);
        var result = await sender.SendAsync(command, cancellationToken);
        return result.ToActionResult(this, r => CreatedAtAction(nameof(GetById), new { id = r.OrderId }, r));
    }

    /// <summary>Gets one order. Customers can only read their own; staff can read any.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        (await sender.SendAsync(new GetOrderByIdQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Searches orders with offset paging (Handbook §12.10). Customers are limited to their own orders by the handler.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<OrderSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<OrderSummaryDto>>> Search(
        [FromQuery] Guid? customerId, [FromQuery] string? status, [FromQuery] string? region,
        [FromQuery] DateTimeOffset? fromUtc, [FromQuery] DateTimeOffset? toUtc,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var criteria = new OrderSearchCriteria(customerId, status, region, fromUtc, toUtc, page, pageSize);
        return (await sender.SendAsync(new SearchOrdersQuery(criteria), cancellationToken)).ToActionResult(this);
    }

    /// <summary>
    /// "Infinite scroll" feed of my orders using KEYSET pagination: pass the <c>nextCursor</c> of the previous page
    /// as <c>cursor</c>. Stays fast on deep pages, unlike Skip/Take (Handbook §12.10).
    /// </summary>
    [HttpGet("feed")]
    [ProducesResponseType<KeysetPage<OrderSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<KeysetPage<OrderSummaryDto>>> Feed(
        [FromQuery] string? cursor, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        (await sender.SendAsync(new GetMyOrdersFeedQuery(cursor, pageSize), cancellationToken)).ToActionResult(this);

    /// <summary>Pays an order with the chosen provider ("fakepay" or "simcard").</summary>
    [HttpPost("{id:guid}/pay")]
    [ProducesResponseType<PaymentReceiptDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PaymentReceiptDto>> Pay(Guid id, PayOrderRequest request, CancellationToken cancellationToken) =>
        (await sender.SendAsync(new PayOrderCommand(id, request.Provider), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Ships a paid order. Manager or Admin only, AND a manager must belong to the order's region.
    /// </summary>
    /// <remarks>
    /// RESOURCE-BASED AUTHORIZATION (Handbook §13.3): the attribute checks the ROLE before the action runs, but the
    /// REGION rule needs the order itself. So we load the order first, then ask <c>IAuthorizationService</c> to
    /// evaluate the SameRegion policy against it. Failing gives 403 Forbidden (known user, not allowed),
    /// not 401 (unknown user) (Handbook §13.1).
    /// </remarks>
    [HttpPost("{id:guid}/ship")]
    [Authorize(Policy = Policies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Ship(Guid id, CancellationToken cancellationToken)
    {
        var orderResult = await sender.SendAsync(new GetOrderByIdQuery(id), cancellationToken);
        if (orderResult.IsFailure)
            return orderResult.Error.ToProblem(this);

        var authorization = await authorizationService.AuthorizeAsync(User, orderResult.Value, Policies.SameRegion);
        if (!authorization.Succeeded)
            return Forbid();

        return (await sender.SendAsync(new ShipOrderCommand(id), cancellationToken)).ToActionResult(this);
    }

    /// <summary>Cancels an order with a reason. Allowed rules (owner, state) are enforced by the handler and the Order entity.</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Cancel(Guid id, CancelOrderRequest request, CancellationToken cancellationToken) =>
        (await sender.SendAsync(new CancelOrderCommand(id, request.Reason), cancellationToken)).ToActionResult(this);
}
