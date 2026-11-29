using System.Globalization;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopFlow.Api.Contracts;
using ShopFlow.Api.ErrorHandling;
using ShopFlow.Api.Extensions;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Features.Products;

namespace ShopFlow.Api.Controllers.V2;

/// <summary>
/// Version 2 of the product read endpoint.
/// </summary>
/// <remarks>
/// WHY VERSION? (Handbook §12.9) Published clients depend on the v1 JSON shape. When the response must change in a
/// way that could break them, we add v2 beside v1 instead of editing v1. Both stay live until v1 is retired.
/// Strategy used here: version in the URL (<c>/api/v2/products</c>). Alternatives: query string or header.
/// The explicit route is needed because the class name is "ProductsV2", so <c>[controller]</c> would give "productsv2".
/// </remarks>
[ApiController]
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/products")]
[EnableRateLimiting(ServiceCollectionExtensions.ApiRateLimitPolicy)]
[Produces("application/json")]
public sealed class ProductsV2Controller(ISender sender) : ControllerBase
{
    /// <summary>Gets one product, including <c>inStock</c> and a ready-to-show <c>displayPrice</c>.</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<ProductV2Response>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductV2Response>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(new GetProductByIdQuery(id), cancellationToken);

        // Map the v1 DTO to the richer v2 response. Invariant culture keeps "1,234.50" the same on every server.
        if (result.IsFailure)
            return result.Error.ToProblem(this);

        var p = result.Value;
        return Ok(new ProductV2Response(
            p.Id, p.Name, p.Sku, p.Category, p.Description, p.Price, p.Currency, p.StockQuantity, p.RowVersion,
            InStock: p.StockQuantity > 0,
            DisplayPrice: string.Create(CultureInfo.InvariantCulture, $"{p.Currency} {p.Price:N2}")));
    }
}
