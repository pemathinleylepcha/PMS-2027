using PMS.Application.Appraisals.Abstractions;
using PMS.Application.Common.Abstractions;
using PMS.Application.Forms;
using PMS.Application.Identity;
using PMS.Domain.Appraisals;
using PMS.Domain.Forms;
using PMS.Domain.Identity;
using System.Text.Json;

namespace PMS.Application.Appraisals;

/// <summary>
/// Drives the appraisal cycle. A is submitted through the same form service the API uses, so the
/// answers are validated and stored once; the appraisal only references the submission. B is scored
/// with the same weighted rule, and the faculty member's decision is the only way out of
/// <see cref="AppraisalStatus.HodAssessmentCompleted"/>.
/// </summary>
public sealed class AppraisalService(
    IAppraisalStore appraisals,
    IFormService forms,
    IUserDirectory directory,
    IClock clock) : IAppraisalService
{
    public async Task<AppraisalResult<AppraisalDetail>> StartAsync(
        StartAppraisalCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var faculty = await directory.GetAsync(command.FacultyUserId, cancellationToken).ConfigureAwait(false);

        if (!faculty.Succeeded || faculty.Value is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.NotFound,
                "No directory profile exists for the signed-in user, so an appraisal cannot be started.");
        }

        var appraiserUserId = await ResolveAppraiserAsync(faculty.Value, cancellationToken).ConfigureAwait(false);

        if (appraiserUserId is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidState,
                "No appraiser is assigned to this person and no Dean is available to appraise them. An administrator must set one before an appraisal can start.");
        }

        var existing = await appraisals
            .ListAsync(command.FacultyUserId, null, cancellationToken)
            .ConfigureAwait(false);

        if (existing.Any(item => item.TemplateId == command.TemplateId && item.IsOpen))
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.Conflict,
                "An open appraisal already exists for this form. Finish it before starting another.");
        }

        var submitted = await forms.SubmitAsync(
            new SubmitFormCommand(
                command.TemplateId,
                command.Data,
                command.FacultyUserId,
                command.FacultyEmail),
            cancellationToken).ConfigureAwait(false);

        if (!submitted.Succeeded || submitted.Value is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidSubmission,
                submitted.Message ?? "The self-appraisal could not be stored.",
                submitted.Errors);
        }

        var score = await ScoreAsync(command.TemplateId, command.Data, cancellationToken).ConfigureAwait(false);

        if (score is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidSubmission,
                "The form configuration could not be scored.");
        }

        var now = clock.UtcNow;

        var appraisal = new Appraisal
        {
            FacultyUserId = command.FacultyUserId,
            FacultyEmail = command.FacultyEmail,
            AppraiserUserId = appraiserUserId.Value,
            ReviewerUserId = faculty.Value.ReviewerUserId,
            TemplateId = submitted.Value.TemplateId,
            TemplateKey = submitted.Value.TemplateKey,
            TemplateVersion = submitted.Value.TemplateVersion,
            SelfSubmissionId = submitted.Value.Id,
            Status = AppraisalStatus.SubmittedToHod,
            SelfScore = score.Value,
            CreatedAt = now,
            ModifiedAt = now
        };

        await appraisals.AddAsync(appraisal, cancellationToken).ConfigureAwait(false);

        return new AppraisalResult<AppraisalDetail>(await ToDetailAsync(appraisal, cancellationToken).ConfigureAwait(false));
    }

    public async Task EnsureForSubmissionAsync(
        Guid submissionId,
        Guid facultyUserId,
        string facultyEmail,
        CancellationToken cancellationToken)
    {
        var faculty = await directory.GetAsync(facultyUserId, cancellationToken).ConfigureAwait(false);

        if (!faculty.Succeeded || faculty.Value is null)
        {
            return;
        }

        var appraiserUserId = await ResolveAppraiserAsync(faculty.Value, cancellationToken).ConfigureAwait(false);

        if (appraiserUserId is null)
        {
            return;
        }

        var submission = await forms.GetSubmissionAsync(submissionId, cancellationToken).ConfigureAwait(false);

        if (!submission.Succeeded || submission.Value is null)
        {
            return;
        }

        var existing = await appraisals
            .ListAsync(facultyUserId, null, cancellationToken)
            .ConfigureAwait(false);

        if (existing.Any(item => item.TemplateId == submission.Value.TemplateId && item.IsOpen))
        {
            return;
        }

        var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(submission.Value.DataJson)
            ?? [];

        var score = await ScoreAsync(submission.Value.TemplateId, data, cancellationToken).ConfigureAwait(false);

        var now = clock.UtcNow;

        var appraisal = new Appraisal
        {
            FacultyUserId = facultyUserId,
            FacultyEmail = facultyEmail,
            AppraiserUserId = appraiserUserId.Value,
            ReviewerUserId = faculty.Value.ReviewerUserId,
            TemplateId = submission.Value.TemplateId,
            TemplateKey = submission.Value.TemplateKey,
            TemplateVersion = submission.Value.TemplateVersion,
            SelfSubmissionId = submission.Value.Id,
            Status = AppraisalStatus.SubmittedToHod,
            SelfScore = score ?? 0m,
            CreatedAt = now,
            ModifiedAt = now
        };

        await appraisals.AddAsync(appraisal, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppraisalResult<AppraisalDetail>> SubmitAppraiserAssessmentAsync(
        SubmitAppraiserAssessmentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var appraisal = await appraisals.FindByIdAsync(command.AppraisalId, cancellationToken).ConfigureAwait(false);

        if (appraisal is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.NotFound,
                "No appraisal with that id exists.");
        }

        if (appraisal.AppraiserUserId != command.ActorUserId)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.Forbidden,
                "Only the appraiser assigned to this appraisal can submit its assessment.");
        }

        if (appraisal.Status != AppraisalStatus.SubmittedToHod)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidState,
                $"The appraisal is {appraisal.Status} and is not waiting for an appraiser.");
        }

        var submitted = await forms.SubmitAsync(
            new SubmitFormCommand(
                appraisal.TemplateId,
                command.Data,
                command.ActorUserId,
                command.ActorEmail,
                RequireProof: false),
            cancellationToken).ConfigureAwait(false);

        if (!submitted.Succeeded || submitted.Value is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidSubmission,
                submitted.Message ?? "The assessment could not be stored.",
                submitted.Errors);
        }

        var score = await ScoreAsync(appraisal.TemplateId, command.Data, cancellationToken).ConfigureAwait(false);

        if (score is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidSubmission,
                "The form configuration could not be scored.");
        }

        if (!appraisal.TryRecordAppraiserAssessment(submitted.Value.Id, score.Value, clock.UtcNow))
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidState,
                "The appraisal is no longer waiting for an appraiser.");
        }

        await appraisals.UpdateAsync(appraisal, cancellationToken).ConfigureAwait(false);

        return new AppraisalResult<AppraisalDetail>(await ToDetailAsync(appraisal, cancellationToken).ConfigureAwait(false));
    }

    public async Task<AppraisalResult<AppraisalDetail>> RecordDecisionAsync(
        RecordFacultyDecisionCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var appraisal = await appraisals.FindByIdAsync(command.AppraisalId, cancellationToken).ConfigureAwait(false);

        if (appraisal is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.NotFound,
                "No appraisal with that id exists.");
        }

        if (appraisal.FacultyUserId != command.ActorUserId)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.Forbidden,
                "Only the faculty member being appraised can accept or dispute the assessment.");
        }

        if (command.Decision == FacultyDecision.Disagree && string.IsNullOrWhiteSpace(command.Comment))
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidSubmission,
                "A reason is required when disputing the assessment.",
                new Dictionary<string, string[]>(StringComparer.Ordinal)
                {
                    ["comment"] = ["Say why the assessment is disputed."]
                });
        }

        if (!appraisal.TryRecordDecision(command.Decision, command.Comment, clock.UtcNow))
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidState,
                $"The appraisal is {appraisal.Status} and is not waiting for a decision.");
        }

        await appraisals.UpdateAsync(appraisal, cancellationToken).ConfigureAwait(false);

        return new AppraisalResult<AppraisalDetail>(await ToDetailAsync(appraisal, cancellationToken).ConfigureAwait(false));
    }

    public async Task<AppraisalResult<AppraisalDetail>> RecordReviewerDecisionAsync(
        RecordReviewerDecisionCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var appraisal = await appraisals.FindByIdAsync(command.AppraisalId, cancellationToken).ConfigureAwait(false);

        if (appraisal is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.NotFound,
                "No appraisal with that id exists.");
        }

        if (appraisal.ReviewerUserId != command.ActorUserId)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.Forbidden,
                "Only the reviewer named on this appraisal can settle the dispute.");
        }

        var adjustments = command.Adjustments is { Count: > 0 } given
            ? new Dictionary<string, decimal>(given, StringComparer.Ordinal)
            : null;

        var reviewedScore = adjustments is null
            ? appraisal.AppraiserScore
            : Math.Clamp(
                (appraisal.AppraiserScore ?? 0m) + adjustments.Values.Sum(),
                0m,
                100m);

        var adjustmentsJson = adjustments is null
            ? null
            : JsonSerializer.Serialize(adjustments);

        if (!appraisal.TryRecordReviewerDecision(command.Comment, adjustmentsJson, reviewedScore, clock.UtcNow))
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.InvalidState,
                $"The appraisal is {appraisal.Status} and is not awaiting a reviewer.");
        }

        await appraisals.UpdateAsync(appraisal, cancellationToken).ConfigureAwait(false);

        return new AppraisalResult<AppraisalDetail>(await ToDetailAsync(appraisal, cancellationToken).ConfigureAwait(false));
    }

    public async Task<IReadOnlyList<AppraisalSummary>> ListAsync(
        Guid? facultyUserId,
        Guid? appraiserUserId,
        CancellationToken cancellationToken)
    {
        var items = await appraisals
            .ListAsync(facultyUserId, appraiserUserId, cancellationToken)
            .ConfigureAwait(false);

        return items.Select(ToSummary).ToArray();
    }

    public async Task<IReadOnlyList<TeamAppraisalRow>> ListTeamAsync(
        Guid appraiserUserId,
        CancellationToken cancellationToken)
    {
        var people = await directory.SubtreeAsync(appraiserUserId, cancellationToken).ConfigureAwait(false);

        var assigned = await appraisals
            .ListAsync(null, appraiserUserId, cancellationToken)
            .ConfigureAwait(false);

        var byFaculty = assigned
            .GroupBy(item => item.FacultyUserId)
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(item => item.CreatedAt).First());

        return people
            .OrderBy(person => person.FullName, StringComparer.OrdinalIgnoreCase)
            .Select(person =>
            {
                byFaculty.TryGetValue(person.Id, out var appraisal);

                return new TeamAppraisalRow(
                    person.Id,
                    person.Email,
                    person.FullName,
                    person.Initials,
                    person.Department,
                    person.Designation,
                    appraisal is not null,
                    appraisal?.Id,
                    appraisal?.Status.ToString(),
                    appraisal?.SelfScore,
                    appraisal?.AppraiserScore,
                    appraisal?.Decision?.ToString(),
                    appraisal?.CreatedAt);
            })
            .ToArray();
    }

    /// <summary>
    /// The person who scores B: the appraiser named on the profile, or the Dean when nobody is named so
    /// a faculty member without a Head of Department is still appraised.
    /// </summary>
    private async Task<Guid?> ResolveAppraiserAsync(UserProfile faculty, CancellationToken cancellationToken)
    {
        if (faculty.AppraiserUserId is { } named)
        {
            return named;
        }

        var everyone = await directory.ListAsync(cancellationToken).ConfigureAwait(false);

        return everyone
            .FirstOrDefault(person => person.Roles.Contains(PmsRoles.Dean, StringComparer.Ordinal))?
            .Id;
    }

    public async Task<AppraisalResult<AppraisalDetail>> GetAsync(Guid appraisalId, CancellationToken cancellationToken)
    {
        var appraisal = await appraisals.FindByIdAsync(appraisalId, cancellationToken).ConfigureAwait(false);

        if (appraisal is null)
        {
            return new AppraisalResult<AppraisalDetail>(
                AppraisalFailureReason.NotFound,
                "No appraisal with that id exists.");
        }

        return new AppraisalResult<AppraisalDetail>(await ToDetailAsync(appraisal, cancellationToken).ConfigureAwait(false));
    }

    private async Task<decimal?> ScoreAsync(
        Guid templateId,
        IReadOnlyDictionary<string, System.Text.Json.JsonElement> data,
        CancellationToken cancellationToken)
    {
        var template = await forms.GetTemplateAsync(templateId, cancellationToken).ConfigureAwait(false);

        if (!template.Succeeded || template.Value is null)
        {
            return null;
        }

        var parsed = FormSchema.Parse(template.Value.SchemaJson);

        if (!parsed.IsValid || parsed.Schema is null)
        {
            return null;
        }

        return FormScoring.Score(parsed.Schema, data).Total;
    }

    private async Task<AppraisalDetail> ToDetailAsync(Appraisal appraisal, CancellationToken cancellationToken)
    {
        var self = await forms.GetSubmissionAsync(appraisal.SelfSubmissionId, cancellationToken).ConfigureAwait(false);

        string? appraiserData = null;

        if (appraisal.AppraiserSubmissionId is { } appraiserSubmissionId)
        {
            var appraiser = await forms.GetSubmissionAsync(appraiserSubmissionId, cancellationToken).ConfigureAwait(false);

            appraiserData = appraiser.Succeeded ? appraiser.Value?.DataJson : null;
        }

        return new AppraisalDetail(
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
            appraisal.Status.ToString(),
            appraisal.SelfScore,
            appraisal.AppraiserScore,
            appraisal.Decision?.ToString(),
            appraisal.DecisionComment,
            appraisal.DecidedAt,
            appraisal.ReviewerComment,
            appraisal.ReviewerAdjustmentsJson,
            appraisal.ReviewedScore,
            self.Succeeded ? self.Value?.DataJson ?? "{}" : "{}",
            appraiserData,
            appraisal.CreatedAt,
            appraisal.ModifiedAt);
    }

    private static AppraisalSummary ToSummary(Appraisal appraisal) => new(
        appraisal.Id,
        appraisal.FacultyUserId,
        appraisal.FacultyEmail,
        appraisal.AppraiserUserId,
        appraisal.TemplateKey,
        appraisal.TemplateVersion,
        appraisal.Status.ToString(),
        appraisal.SelfScore,
        appraisal.AppraiserScore,
        appraisal.Decision?.ToString(),
        appraisal.CreatedAt,
        appraisal.ModifiedAt);
}
