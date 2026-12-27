using PMS.Domain.Campaigns;

namespace PMS.Application.Campaigns;

/// <summary>
/// Persistence for campaigns and automation rules. The in-memory implementation backs local runs; an
/// EF Core implementation replaces it without touching the service.
/// </summary>
public interface ICampaignStore
{
    Task<IReadOnlyList<Campaign>> ListCampaignsAsync(CancellationToken cancellationToken);

    Task<Campaign?> FindCampaignAsync(Guid id, CancellationToken cancellationToken);

    Task AddCampaignAsync(Campaign campaign, CancellationToken cancellationToken);

    Task UpdateCampaignAsync(Campaign campaign, CancellationToken cancellationToken);

    Task<bool> RemoveCampaignAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmailAutomationRule>> ListRulesAsync(CancellationToken cancellationToken);

    Task<EmailAutomationRule?> FindRuleAsync(Guid id, CancellationToken cancellationToken);

    Task AddRuleAsync(EmailAutomationRule rule, CancellationToken cancellationToken);

    Task UpdateRuleAsync(EmailAutomationRule rule, CancellationToken cancellationToken);

    Task<bool> RemoveRuleAsync(Guid id, CancellationToken cancellationToken);
}
