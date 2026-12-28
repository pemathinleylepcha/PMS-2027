using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Authentication;
using PMS.Api.Contracts.Appraisals;
using PMS.Application.Appraisals;
using PMS.Domain.Appraisals;
using PMS.Domain.Identity;

namespace PMS.Api.Controllers;

/// <summary>
/// The appraisal cycle. A faculty member starts an appraisal by submitting the self-appraisal (A); the
/// assigned appraiser then scores it (B); the faculty member agrees or disagrees with B. Oversight roles
/// see every appraisal, an appraiser sees the ones assigned to them, and everyone else sees their own.
/// </summary>
[ApiController]
[Route("api/appraisals")]
[Authorize]
[Tags("Appraisals")]
public sealed class AppraisalsController(IAppraisalService appraisals) : ControllerBase
{
    /// <summary>
    /// Lists appraisals. Oversight roles see every appraisal; anyone else sees their own plus the ones
    /// assigned to them as appraiser.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AppraisalSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AppraisalSummaryResponse>>> ListAsync(
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Unauthorized();
        }

        if (HasOversight())
        {
            var all = await appraisals.ListAsync(null, null, cancellationToken).ConfigureAwait(false);

            return Ok(all.Select(ToResponse).ToArray());
        }

        var own = await appraisals.ListAsync(userId, null, cancellationToken).ConfigureAwait(false);
        var assigned = await appraisals.ListAsync(null, userId, cancellationToken).ConfigureAwait(false);

        var merged = own
            .Concat(assigned)
            .GroupBy(item => item.Id)
            .Select(group => group.First())
            .OrderByDescending(item => item.CreatedAt)
            .ToArray();

        return Ok(merged.Select(ToResponse).ToArray());
    }

    /// <summary>
    /// Everyone below the caller with whether they have submitted, so a Head of Department sees who is
    /// outstanding. Oversight roles see the whole directory.
    /// </summary>
    [HttpGet("team")]
    [ProducesResponseType<IReadOnlyList<TeamAppraisalRowResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeamAppraisalRowResponse>>> ListTeamAsync(
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Unauthorized();
        }

        var rows = await appraisals.ListTeamAsync(userId.Value, cancellationToken).ConfigureAwait(false);

        return Ok(rows.Select(ToResponse).ToArray());
    }

    /// <summary>Returns one appraisal with both submissions' answers.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<AppraisalDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppraisalDetailResponse>> GetAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await appraisals.GetAsync(id, cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        if (!CanSee(result.Value))
        {
            return NotFound();
        }

        return Ok(ToResponse(result.Value));
    }

    /// <summary>
    /// Starts an appraisal by submitting the self-appraisal (A). The appraiser is taken from the
    /// caller's directory profile, so it cannot be chosen by the request.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<AppraisalDetailResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppraisalDetailResponse>> StartAsync(
        StartAppraisalRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = User.GetUserId();
        var email = User.GetEmail();

        if (userId is null || string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized();
        }

        var result = await appraisals.StartAsync(
            new StartAppraisalCommand(request.TemplateId, request.Data, userId.Value, email),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        return Created(
            new Uri($"/api/appraisals/{result.Value.Id}", UriKind.Relative),
            ToResponse(result.Value));
    }

    /// <summary>Submits the appraiser's assessment (B). Only the assigned appraiser may call this.</summary>
    [HttpPost("{id:guid}/appraiser-submission")]
    [ProducesResponseType<AppraisalDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppraisalDetailResponse>> SubmitAssessmentAsync(
        Guid id,
        SubmitAppraiserAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = User.GetUserId();
        var email = User.GetEmail();

        if (userId is null || string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized();
        }

        var result = await appraisals.SubmitAppraiserAssessmentAsync(
            new SubmitAppraiserAssessmentCommand(id, request.Data, userId.Value, email),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        return Ok(ToResponse(result.Value));
    }

    /// <summary>
    /// Records the faculty member's response to B. Agreeing accepts the score; disagreeing requires a
    /// reason and sends the appraisal to the Dean.
    /// </summary>
    [HttpPost("{id:guid}/decision")]
    [ProducesResponseType<AppraisalDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppraisalDetailResponse>> DecideAsync(
        Guid id,
        RecordDecisionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = User.GetUserId();

        if (userId is null)
        {
            return Unauthorized();
        }

        if (!Enum.TryParse<FacultyDecision>(request.Decision, ignoreCase: true, out var decision))
        {
            return Problem(
                title: "Decision is not valid",
                detail: "Decision must be 'Agree' or 'Disagree'.",
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["code"] = "APPRAISAL_DECISION_INVALID"
                });
        }

        var result = await appraisals.RecordDecisionAsync(
            new RecordFacultyDecisionCommand(id, decision, request.Comment, userId.Value),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        return Ok(ToResponse(result.Value));
    }

    /// <summary>
    /// Records the reviewer's resolution of a disputed appraisal, moving it on to HR. Only the reviewer
    /// named on the appraisal may call this, and only while the faculty member's disagreement stands.
    /// </summary>
    [HttpPost("{id:guid}/reviewer-decision")]
    [ProducesResponseType<AppraisalDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppraisalDetailResponse>> ReviewAsync(
        Guid id,
        RecordReviewerDecisionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = User.GetUserId();

        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await appraisals.RecordReviewerDecisionAsync(
            new RecordReviewerDecisionCommand(id, request.Comment, userId.Value, request.Adjustments),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        return Ok(ToResponse(result.Value));
    }

    private static TeamAppraisalRowResponse ToResponse(TeamAppraisalRow row) =>
        new(
            row.UserId,
            row.Email,
            row.FullName,
            row.Initials,
            row.Department,
            row.Designation,
            row.HasSubmitted,
            row.AppraisalId,
            row.Status,
            row.SelfScore,
            row.AppraiserScore,
            row.SubmittedAt);

    private bool HasOversight() =>
        User.IsInRole(PmsRoles.Hr)
        || User.IsInRole(PmsRoles.Administrator)
        || User.IsInRole(PmsRoles.ViceChancellor)
        || User.IsInRole(PmsRoles.Dean);

    private bool CanSee(AppraisalDetail appraisal)
    {
        if (HasOversight())
        {
            return true;
        }

        var userId = User.GetUserId();

        return userId is not null
            && (appraisal.FacultyUserId == userId
                || appraisal.AppraiserUserId == userId
                || appraisal.ReviewerUserId == userId);
    }

    private ObjectResult Failure<T>(AppraisalResult<T> result)
        where T : class
    {
        var (status, code, title) = result.Failure switch
        {
            AppraisalFailureReason.NotFound => (StatusCodes.Status404NotFound, "APPRAISAL_NOT_FOUND", "Appraisal not found"),
            AppraisalFailureReason.Conflict => (StatusCodes.Status409Conflict, "APPRAISAL_EXISTS", "Appraisal already exists"),
            AppraisalFailureReason.Forbidden => (StatusCodes.Status403Forbidden, "APPRAISAL_FORBIDDEN", "Not allowed"),
            AppraisalFailureReason.InvalidSubmission => (StatusCodes.Status400BadRequest, "VALIDATION_FAILED", "Request validation failed"),
            AppraisalFailureReason.InvalidState => (StatusCodes.Status409Conflict, "APPRAISAL_STATE_INVALID", "Appraisal is not in a state that allows this"),
            _ => (StatusCodes.Status400BadRequest, "APPRAISAL_REQUEST_INVALID", "Appraisal request is not valid")
        };

        var extensions = new Dictionary<string, object?>(StringComparer.Ordinal) { ["code"] = code };

        if (result.Errors is { Count: > 0 })
        {
            extensions["errors"] = result.Errors;
        }

        return Problem(title: title, detail: result.Message, statusCode: status, extensions: extensions);
    }

    private static AppraisalSummaryResponse ToResponse(AppraisalSummary appraisal) => new(
        appraisal.Id,
        appraisal.FacultyUserId,
        appraisal.FacultyEmail,
        appraisal.AppraiserUserId,
        appraisal.TemplateKey,
        appraisal.TemplateVersion,
        appraisal.Status,
        appraisal.SelfScore,
        appraisal.AppraiserScore,
        appraisal.Decision,
        appraisal.CreatedAt,
        appraisal.ModifiedAt);

    private static AppraisalDetailResponse ToResponse(AppraisalDetail appraisal) => new(
        appraisal.Id,
        appraisal.FacultyUserId,
        appraisal.FacultyEmail,
        appraisal.AppraiserUserId,
        appraisal.ReviewerUserId,
        appraisal.TemplateId,
        appraisal.TemplateKey,
        appraisal.TemplateVersion,
        appraisal.SelfSubmissionId,
        appraisal.AppraiserSubmissionId,
        appraisal.Status,
        appraisal.SelfScore,
        appraisal.AppraiserScore,
        appraisal.Decision,
        appraisal.DecisionComment,
        appraisal.DecidedAt,
        appraisal.ReviewerComment,
        appraisal.ReviewerAdjustmentsJson is null
            ? null
            : JsonElement.Parse(appraisal.ReviewerAdjustmentsJson),
        appraisal.ReviewedScore,
        JsonElement.Parse(appraisal.SelfDataJson),
        appraisal.AppraiserDataJson is null ? null : JsonElement.Parse(appraisal.AppraiserDataJson),
        appraisal.CreatedAt,
        appraisal.ModifiedAt);
}
