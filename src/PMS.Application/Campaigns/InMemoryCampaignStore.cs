using System.Collections.Concurrent;
using PMS.Domain.Campaigns;

namespace PMS.Application.Campaigns;

/// <summary>
/// Process-local campaign storage. Registered as a singleton, so the data survives for the life of the
/// host and disappears on restart, matching the other placeholder stores.
/// </summary>
public sealed class InMemoryCampaignStore : ICampaignStore
{
    private readonly ConcurrentDictionary<Guid, Campaign> campaigns = new();
    private readonly ConcurrentDictionary<Guid, EmailAutomationRule> rules = new();

    public Task<IReadOnlyList<Campaign>> ListCampaignsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<Campaign> all =
        [
            .. campaigns.Values.OrderByDescending(campaign => campaign.CreatedAt)
        ];

        return Task.FromResult(all);
    }

    public Task<Campaign?> FindCampaignAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(campaigns.TryGetValue(id, out var campaign) ? campaign : null);
    }

    public Task AddCampaignAsync(Campaign campaign, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        cancellationToken.ThrowIfCancellationRequested();

        campaigns[campaign.Id] = campaign;

        return Task.CompletedTask;
    }

    public Task UpdateCampaignAsync(Campaign campaign, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        cancellationToken.ThrowIfCancellationRequested();

        campaigns[campaign.Id] = campaign;

        return Task.CompletedTask;
    }

    public Task<bool> RemoveCampaignAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(campaigns.TryRemove(id, out _));
    }

    public Task<IReadOnlyList<EmailAutomationRule>> ListRulesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<EmailAutomationRule> all =
        [
            .. rules.Values.OrderBy(rule => rule.Trigger).ThenBy(rule => rule.Name, StringComparer.OrdinalIgnoreCase)
        ];

        return Task.FromResult(all);
    }

    public Task<EmailAutomationRule?> FindRuleAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(rules.TryGetValue(id, out var rule) ? rule : null);
    }

    public Task AddRuleAsync(EmailAutomationRule rule, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rule);
        cancellationToken.ThrowIfCancellationRequested();

        rules[rule.Id] = rule;

        return Task.CompletedTask;
    }

    public Task UpdateRuleAsync(EmailAutomationRule rule, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rule);
        cancellationToken.ThrowIfCancellationRequested();

        rules[rule.Id] = rule;

        return Task.CompletedTask;
    }

    public Task<bool> RemoveRuleAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(rules.TryRemove(id, out _));
    }
}
