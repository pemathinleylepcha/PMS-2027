namespace PMS.Infrastructure.Email;

/// <summary>
/// SendGrid delivery settings. The API key is supplied through configuration or a secret store —
/// never committed to the repository.
/// </summary>
public sealed class SendGridOptions
{
    public const string SectionName = "SendGrid";

    public string? ApiKey { get; set; }

    public string FromEmail { get; set; } = string.Empty;

    public string FromName { get; set; } = "PMS";

    /// <summary>Messages per second the worker is allowed to dispatch.</summary>
    public int MaxSendRatePerSecond { get; set; } = 10;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(FromEmail);
}
