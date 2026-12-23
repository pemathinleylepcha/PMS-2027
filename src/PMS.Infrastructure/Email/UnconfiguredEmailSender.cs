using PMS.Application.Common.Abstractions;

namespace PMS.Infrastructure.Email;

/// <summary>
/// Placeholder sender for environments with no email provider wired yet. It fails loudly rather than
/// silently dropping mail, so a missing SendGrid configuration surfaces at the first send instead of
/// looking like a delivered sign-in link.
/// </summary>
public sealed class UnconfiguredEmailSender : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        throw new InvalidOperationException(
            "No email sender is configured for this environment. Register a SendGrid-backed IEmailSender "
            + "before relying on emailed sign-in links outside Development.");
    }
}
