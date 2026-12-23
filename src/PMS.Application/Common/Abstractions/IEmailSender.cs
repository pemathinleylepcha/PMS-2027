namespace PMS.Application.Common.Abstractions;

/// <summary>An outbound transactional email. Bodies are plain text; HTML is added when a template exists.</summary>
public sealed record EmailMessage(string To, string Subject, string PlainTextBody);

/// <summary>
/// Sends transactional email. Implementations must never block a request on delivery: a submission or
/// sign-in link request should not fail because the provider is slow.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
