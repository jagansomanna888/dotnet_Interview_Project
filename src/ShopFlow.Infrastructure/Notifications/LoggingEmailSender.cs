using Microsoft.Extensions.Logging;
using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Infrastructure.Notifications;

/// <summary>
/// Development implementation of <see cref="IEmailSender"/>: instead of sending a mail it WRITES it to the log.
/// </summary>
/// <remarks>
/// Because Application only knows the <see cref="IEmailSender"/> interface, a production version
/// (SMTP with MailKit, SendGrid, Azure Communication Services …) can replace this class by changing ONE line in
/// <c>DependencyInjection</c> (Open/Closed + Dependency Inversion, Handbook §3.1). For bulk mails the real sender would
/// put messages on a queue instead of sending inside the request (Handbook §20.8).
/// Lifetime: SINGLETON – no state besides the logger (Handbook §11.3).
/// </remarks>
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        // Structured logging (Handbook §11.7): named placeholders, NOT string interpolation, so log systems can search by field.
        logger.LogInformation("EMAIL to {To} | subject: {Subject} | body: {Body}", message.To, message.Subject, message.Body);
        return Task.CompletedTask;
    }
}
