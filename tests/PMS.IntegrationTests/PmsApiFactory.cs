using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PMS.Application.Common.Abstractions;

namespace PMS.IntegrationTests;

/// <summary>
/// Test host for the API. Replaces the email sender with a capture so tests can read the sign-in link
/// that a real user would click, and raises the email rate limit so a test run does not trip it.
/// </summary>
public sealed class PmsApiFactory : WebApplicationFactory<Program>
{
    public CapturingEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseSetting("RateLimiting:EmailLogin:PermitLimit", "10000");
        builder.UseSetting("RateLimiting:EmailLogin:WindowSeconds", "1");

        // The test host runs on the in-memory stores, so the seeder must write to them too. Pinned
        // explicitly so a change to the default cannot silently point tests at a database.
        builder.UseSetting("Seed:Provider", "InMemory");
        builder.UseSetting("Seed:EnsureSchema", "false");

        // Forms default to the in-memory store too, so the API tests need no database.
        builder.UseSetting("Forms:Provider", "InMemory");

        // A SPA shell in a temp folder, so the client-route fallback is exercised deterministically
        // instead of depending on whether a web build happens to exist beside the solution.
        var spaRoot = Path.Combine(Path.GetTempPath(), $"pms-spa-{Guid.CreateVersion7():N}");

        Directory.CreateDirectory(spaRoot);
        File.WriteAllText(
            Path.Combine(spaRoot, "index.html"),
            "<!doctype html><html><body><div id=\"root\"></div></body></html>");

        builder.UseSetting("Spa:Root", spaRoot);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
        });
    }
}

/// <summary>Captures outbound email in memory so tests can assert on what was sent.</summary>
public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public IReadOnlyList<EmailMessage> All => _messages.ToArray();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        _messages.Enqueue(message);

        return Task.CompletedTask;
    }

    /// <summary>The most recent message sent to <paramref name="to"/>, or <see langword="null"/>.</summary>
    public EmailMessage? LastFor(string to) =>
        _messages.LastOrDefault(message => string.Equals(message.To, to, StringComparison.OrdinalIgnoreCase));
}
