using Microsoft.Extensions.Logging;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Products;

namespace ShopFlow.Application.EventHandlers;

/// <summary>
/// Warns the purchasing team when stock runs low. The entity raised <see cref="ProductStockLowDomainEvent"/>;
/// this handler decides what to DO about it. The domain stays free of email and logging code (Handbook §18.1, §3.7).
/// </summary>
internal sealed class ProductStockLowHandler(
    IEmailSender emailSender,
    ILogger<ProductStockLowHandler> logger) : IDomainEventHandler<ProductStockLowDomainEvent>
{
    // const (compile-time) – the purchasing mailbox. In a real system this would come from options (Handbook §11.5).
    private const string PurchasingMailbox = "purchasing@shopflow.local";

    public async Task HandleAsync(ProductStockLowDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogWarning("Low stock for {Sku} (id {ProductId}): {RemainingStock} left",
            domainEvent.Sku, domainEvent.ProductId, domainEvent.RemainingStock);

        await emailSender.SendAsync(
            new EmailMessage(
                PurchasingMailbox,
                $"Low stock: {domainEvent.Sku}",
                $"Product {domainEvent.Sku} has only {domainEvent.RemainingStock} unit(s) left. Please reorder."),
            cancellationToken);
    }
}
