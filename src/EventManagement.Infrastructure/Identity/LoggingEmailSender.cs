using EventManagement.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Identity;

/// <summary>Placeholder e-mail sender: writes the message to the log (visible in Azure Log Stream).
/// Replace with a real provider (Azure Communication Services Email, SendGrid, SMTP) for production.</summary>
public sealed class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;
    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) => _logger = logger;

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        _logger.LogInformation("EMAIL to {To} | {Subject}\n{Body}", to, subject, body);
        return Task.CompletedTask;
    }
}
