using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Contracts.Campaigns;
using PMS.Application.Campaigns;
using PMS.Domain.Campaigns;
using PMS.Domain.Identity;

namespace PMS.Api.Controllers;

/// <summary>
/// Appraisal rounds and the email automation that drives them. Reading is open to the oversight roles;
/// every write needs HR or Administrator, matching who may author a form.
/// </summary>
[ApiController]
[Route("api/campaigns")]
[Authorize(Roles = CampaignRoles)]
[Tags("Campaigns")]
public sealed class CampaignsController(ICampaignService campaigns) : ControllerBase
{
    /// <summary>Lists every campaign, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CampaignResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CampaignResponse>>> ListAsync(
        CancellationToken cancellationToken)
    {
        var all = await campaigns.ListCampaignsAsync(cancellationToken).ConfigureAwait(false);

        return Ok(all.Select(ToResponse).ToArray());
    }

    /// <summary>Counts for the campaign panel.</summary>
    [HttpGet("stats")]
    [ProducesResponseType<CampaignStatsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CampaignStatsResponse>> StatsAsync(CancellationToken cancellationToken)
    {
        var stats = await campaigns.StatsAsync(cancellationToken).ConfigureAwait(false);

        return Ok(new CampaignStatsResponse(
            stats.Total,
            stats.Draft,
            stats.Scheduled,
            stats.Running,
            stats.Completed,
            stats.Cancelled,
            stats.InvitationsSent,
            stats.AutomationRules,
            stats.AutomationEnabled));
    }

    /// <summary>The audience kinds and email triggers a campaign may use.</summary>
    [HttpGet("options")]
    [ProducesResponseType<CampaignOptionsResponse>(StatusCodes.Status200OK)]
    public ActionResult<CampaignOptionsResponse> Options() =>
        Ok(new CampaignOptionsResponse(
            [.. Enum.GetValues<CampaignAudienceKind>()],
            [.. Enum.GetValues<EmailTrigger>().Select(trigger => new EmailTriggerResponse(trigger, trigger.ToString()))],
            PmsRoles.All));

    /// <summary>Returns one campaign.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CampaignResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CampaignResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await campaigns.GetCampaignAsync(id, cancellationToken).ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Creates a draft or scheduled campaign.</summary>
    [HttpPost]
    [Authorize(Roles = CampaignWriteRoles)]
    [ProducesResponseType<CampaignResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CampaignResponse>> CreateAsync(
        CampaignRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await campaigns
            .CreateCampaignAsync(ToDraft(request), cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Created(new Uri($"/api/campaigns/{result.Value.Id}", UriKind.Relative), ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Replaces a campaign that has not run yet.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = CampaignWriteRoles)]
    [ProducesResponseType<CampaignResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CampaignResponse>> UpdateAsync(
        Guid id,
        CampaignRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await campaigns
            .UpdateCampaignAsync(id, ToDraft(request), cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Deletes a campaign that is not running.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = CampaignWriteRoles)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await campaigns.DeleteCampaignAsync(id, cancellationToken).ConfigureAwait(false);

        return result.Succeeded ? NoContent() : Failure(result);
    }

    /// <summary>
    /// Resolves the audience and sends the invitations. The campaign moves to Running and then Completed,
    /// and the per-recipient outcome is recorded.
    /// </summary>
    [HttpPost("{id:guid}/launch")]
    [Authorize(Roles = CampaignWriteRoles)]
    [ProducesResponseType<CampaignLaunchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CampaignLaunchResponse>> LaunchAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await campaigns.LaunchCampaignAsync(id, cancellationToken).ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(new CampaignLaunchResponse(result.Value.Recipients, result.Value.Sent, result.Value.Failed))
            : Failure(result);
    }

    /// <summary>Cancels a campaign that has not completed.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = CampaignWriteRoles)]
    [ProducesResponseType<CampaignResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CampaignResponse>> CancelAsync(
        Guid id,
        CancelCampaignRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await campaigns
            .CancelCampaignAsync(id, request?.Reason, cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Lists the email automation rules.</summary>
    [HttpGet("automation")]
    [ProducesResponseType<IReadOnlyList<EmailRuleResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmailRuleResponse>>> ListRulesAsync(
        CancellationToken cancellationToken)
    {
        var rules = await campaigns.ListRulesAsync(cancellationToken).ConfigureAwait(false);

        return Ok(rules.Select(ToResponse).ToArray());
    }

    /// <summary>Creates an automation rule.</summary>
    [HttpPost("automation")]
    [Authorize(Roles = CampaignWriteRoles)]
    [ProducesResponseType<EmailRuleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EmailRuleResponse>> CreateRuleAsync(
        EmailRuleRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await campaigns.CreateRuleAsync(ToDraft(request), cancellationToken).ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Created(new Uri($"/api/campaigns/automation/{result.Value.Id}", UriKind.Relative), ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Replaces an automation rule.</summary>
    [HttpPut("automation/{id:guid}")]
    [Authorize(Roles = CampaignWriteRoles)]
    [ProducesResponseType<EmailRuleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmailRuleResponse>> UpdateRuleAsync(
        Guid id,
        EmailRuleRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await campaigns
            .UpdateRuleAsync(id, ToDraft(request), cancellationToken)
            .ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Deletes an automation rule.</summary>
    [HttpDelete("automation/{id:guid}")]
    [Authorize(Roles = CampaignWriteRoles)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRuleAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await campaigns.DeleteRuleAsync(id, cancellationToken).ConfigureAwait(false);

        return result.Succeeded ? NoContent() : Failure(result);
    }

    /// <summary>Roles that may read campaigns and automation rules.</summary>
    private const string CampaignRoles =
        PmsRoles.Hr + "," + PmsRoles.Administrator + "," + PmsRoles.Reviewer + "," + PmsRoles.ViceChancellor;

    /// <summary>Roles that may create, launch, cancel and delete.</summary>
    private const string CampaignWriteRoles = PmsRoles.Hr + "," + PmsRoles.Administrator;

    private static CampaignDraft ToDraft(CampaignRequest request) => new(
        request.Name,
        request.Description ?? string.Empty,
        request.TemplateId,
        request.AudienceKind,
        request.AudienceValue,
        request.ScheduledAt,
        request.DueDate);

    private static EmailRuleDraft ToDraft(EmailRuleRequest request) => new(
        request.Name,
        request.Trigger,
        request.DelayDays,
        request.Subject,
        request.BodyTemplate,
        request.IsEnabled);

    private static CampaignResponse ToResponse(CampaignView campaign) => new(
        campaign.Id,
        campaign.Name,
        campaign.Description,
        campaign.TemplateId,
        campaign.AudienceKind,
        campaign.AudienceValue,
        campaign.Status,
        campaign.ScheduledAt,
        campaign.DueDate,
        campaign.RecipientCount,
        campaign.SentCount,
        campaign.FailedCount,
        campaign.LastRunAt,
        campaign.CancellationReason,
        campaign.CreatedAt,
        campaign.ModifiedAt);

    private static EmailRuleResponse ToResponse(EmailRuleView rule) => new(
        rule.Id,
        rule.Name,
        rule.Trigger,
        rule.DelayDays,
        rule.Subject,
        rule.BodyTemplate,
        rule.IsEnabled,
        rule.SentCount,
        rule.LastSentAt,
        rule.CreatedAt,
        rule.ModifiedAt);

    private ObjectResult Failure<T>(CampaignResult<T> result)
        where T : class
    {
        var (status, code, title) = result.Failure switch
        {
            CampaignFailureReason.NotFound => (StatusCodes.Status404NotFound, "CAMPAIGN_NOT_FOUND", "Campaign not found"),
            CampaignFailureReason.Conflict => (StatusCodes.Status409Conflict, "CAMPAIGN_CONFLICT", "Campaign cannot be changed"),
            _ => (StatusCodes.Status400BadRequest, "CAMPAIGN_INVALID", "Campaign is not valid")
        };

        return Problem(
            title: title,
            detail: result.Message,
            statusCode: status,
            extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["code"] = code,
                ["errors"] = result.Errors
            });
    }
}

/// <summary>The audience kinds, email triggers and roles a campaign form needs.</summary>
public sealed record CampaignOptionsResponse(
    IReadOnlyList<CampaignAudienceKind> AudienceKinds,
    IReadOnlyList<EmailTriggerResponse> Triggers,
    IReadOnlyList<string> Roles);
