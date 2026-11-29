using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopFlow.Api.Authorization;
using ShopFlow.Api.Contracts;
using ShopFlow.Api.ErrorHandling;
using ShopFlow.Api.Extensions;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Common;
using ShopFlow.Application.Features;
using ShopFlow.Application.Features.Products;

namespace ShopFlow.Api.Controllers.V1;

/// <summary>
/// Product catalogue. Reading is public; changing products needs the Admin role.
/// REST basics (Handbook §12.1): GET = safe + idempotent, PUT = idempotent, POST = not idempotent, DELETE = idempotent.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")] // -> api/v1/products
[EnableRateLimiting(ServiceCollectionExtensions.ApiRateLimitPolicy)]
[Produces("application/json")]
public sealed class ProductsController(ISender sender) : ControllerBase
{
    /// <summary>Lists products with filtering, sorting and offset paging.</summary>
    /// <remarks>Each [FromQuery] parameter binds from the query string, e.g. <c>?category=Books&amp;page=2</c> (Handbook §12.4).</remarks>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<PagedResult<ProductDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ProductDto>>> List(
        [FromQuery] string? search, [FromQuery] string? category,
        [FromQuery] decimal? minPrice, [FromQuery] decimal? maxPrice,
        [FromQuery] string sortBy = "name", [FromQuery] bool descending = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var filter = new ProductFilter(search, category, minPrice, maxPrice, sortBy, descending, page, pageSize);
        return (await sender.SendAsync(new ListProductsQuery(filter), cancellationToken)).ToActionResult(this);
    }

    /// <summary>Gets one product. <c>{id:guid}</c> is a route constraint: a non-GUID gives 404 (Handbook §12.3).</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        (await sender.SendAsync(new GetProductByIdQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Gets the price converted to another currency using the external exchange-rate API.</summary>
    [HttpGet("{id:guid}/price")]
    [AllowAnonymous]
    [ProducesResponseType<ConvertedPriceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConvertedPriceDto>> GetPrice(
        Guid id, [FromQuery] string currency = "USD", CancellationToken cancellationToken = default) =>
        (await sender.SendAsync(new GetProductPriceInCurrencyQuery(id, currency), cancellationToken)).ToActionResult(this);

    /// <summary>Creates a product (Admin only). Returns 201 with a Location header pointing to the new product.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<Guid>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Guid>> Create(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(command, cancellationToken);
        return result.ToActionResult(this, id => CreatedAtAction(nameof(GetById), new { id }, id));
    }

    /// <summary>
    /// Changes the price. The body carries the <c>RowVersion</c> the client last saw; if someone else changed the
    /// product meanwhile the update fails with 409 (optimistic concurrency, Handbook §14.7).
    /// </summary>
    [HttpPut("{id:guid}/price")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> UpdatePrice(Guid id, UpdatePriceRequest request, CancellationToken cancellationToken) =>
        (await sender.SendAsync(new UpdateProductPriceCommand(id, request.NewPrice, request.RowVersion), cancellationToken))
            .ToActionResult(this);

    /// <summary>Adds (positive) or removes (negative) stock. POST because repeating it changes the result again (not idempotent).</summary>
    [HttpPost("{id:guid}/stock")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> AdjustStock(Guid id, AdjustStockRequest request, CancellationToken cancellationToken) =>
        (await sender.SendAsync(new AdjustStockCommand(id, request.Quantity), cancellationToken)).ToActionResult(this);

    /// <summary>Soft-deletes a product (it is hidden by a global query filter, Handbook §14.9).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        (await sender.SendAsync(new DeleteProductCommand(id), cancellationToken)).ToActionResult(this);
}
