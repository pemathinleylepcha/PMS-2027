using Microsoft.Extensions.Logging;
using PMS.Application.Common.Abstractions;

namespace PMS.Infrastructure.Email;

/// <summary>
/// Development email sender: writes the message to the log instead of delivering it. The sign-in link is
/// therefore visible in the API console, which is what makes local passwordless login usable without a
/// provider. Never register this outside Development.
/// </summary>
public sealed partial class DevelopmentEmailSender(ILogger<DevelopmentEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        LogEmail(logger, message.To, message.Subject, message.PlainTextBody);

        return Task.CompletedTask;
    }

    [LoggerMessage(
        EventId = 1200,
        Level = LogLevel.Warning,
        Message = "Development email to {To} — {Subject}\n{Body}")]
    private static partial void LogEmail(ILogger logger, string to, string subject, string body);
}
