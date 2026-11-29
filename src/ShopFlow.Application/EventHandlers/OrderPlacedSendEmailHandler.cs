using Microsoft.Extensions.Logging;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Orders;

namespace ShopFlow.Application.EventHandlers;

/// <summary>
/// Sends the "order received" email when <see cref="OrderPlacedDomainEvent"/> is published (Observer pattern, Handbook §3.7).
/// </summary>
/// <remarks>
/// It runs from the outbox worker AFTER the order was committed (Handbook §18.6). So a slow or broken mail server can never
/// make "place order" fail or slow down: the HTTP request is already finished. The worker retries on exception, which can send
/// the mail twice, an acceptable trade-off for a confirmation mail (at-least-once delivery).
/// </remarks>
internal sealed class OrderPlacedSendEmailHandler(
    IUserRepository users,
    IEmailSender emailSender,
    ILogger<OrderPlacedSendEmailHandler> logger) : IDomainEventHandler<OrderPlacedDomainEvent>
{
    public async Task HandleAsync(OrderPlacedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        var customer = await users.GetByIdAsync(domainEvent.CustomerId, cancellationToken);
        if (customer is null)
        {
            // Nothing to retry: the user is gone. Log and finish instead of throwing (a throw would make the outbox retry forever).
            logger.LogWarning("Customer {CustomerId} not found; skipping confirmation email for order {OrderNumber}",
                domainEvent.CustomerId, domainEvent.OrderNumber);
            return;
        }

        // Raw string literal (C# 11, Handbook §9.7): multi-line text without escape characters.
        var body = $"""
            Hi {customer.FullName},

            Thank you for your order {domainEvent.OrderNumber}.
            Total: {domainEvent.Total:0.00} {domainEvent.Currency}

            We will email you again when it ships.
            """;

        await emailSender.SendAsync(
            new EmailMessage(customer.Email.Value, $"Order {domainEvent.OrderNumber} received", body),
            cancellationToken);
    }
}
