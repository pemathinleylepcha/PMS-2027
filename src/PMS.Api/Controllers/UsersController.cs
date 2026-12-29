using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Contracts.Users;
using PMS.Application.Forms;
using PMS.Application.Identity;
using PMS.Domain.Identity;

namespace PMS.Api.Controllers;

/// <summary>
/// The people directory: profiles, roles, the reporting hierarchy and the appraisal assignment. Reads are
/// open to any signed-in user because a reviewer needs to see who reports to whom; writes are restricted
/// to the Administrator role. Every write goes through <see cref="IUserDirectory"/>, which validates the
/// hierarchy, so a cycle cannot be stored through this surface.
/// </summary>
[ApiController]
[Route("api/users")]
[Authorize]
[Tags("Users")]
public sealed class UsersController(IUserDirectory directory, IFormService forms) : ControllerBase
{
    /// <summary>Lists every person in the directory, ordered by name.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<UserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> ListAsync(CancellationToken cancellationToken)
    {
        var all = await directory.ListAsync(cancellationToken).ConfigureAwait(false);

        return Ok(all.Select(ToResponse).ToArray());
    }

    /// <summary>Returns one person.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await directory.GetAsync(id, cancellationToken).ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Creates a person. The email and the employee number must each be unique.</summary>
    [HttpPost]
    [Authorize(Roles = PmsRoles.Administrator)]
    [ProducesResponseType<UserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> CreateAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await directory.CreateAsync(
            new CreateUserCommand(
                request.Email,
                request.FirstName,
                request.MiddleName ?? string.Empty,
                request.LastName,
                request.EmployeeNumber ?? string.Empty,
                request.Department ?? string.Empty,
                request.Designation ?? string.Empty,
                request.Phone ?? string.Empty,
                request.PhotoPath,
                request.ReportsToUserId,
                request.AppraiserUserId,
                request.ReviewerUserId,
                request.AssignedFormKey,
                request.AssignedFormTemplateId,
                request.MapperCode,
                request.MarkingDataPath,
                request.IsActive,
                request.Roles ?? []),
            User.Identity?.Name,
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        return Created(new Uri($"/api/users/{result.Value.Id}", UriKind.Relative), ToResponse(result.Value));
    }

    /// <summary>Replaces the editable parts of a person. The email cannot be changed.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = PmsRoles.Administrator)]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserResponse>> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await directory.UpdateAsync(
            id,
            new UpdateUserCommand(
                request.FirstName,
                request.MiddleName ?? string.Empty,
                request.LastName,
                request.EmployeeNumber ?? string.Empty,
                request.Department ?? string.Empty,
                request.Designation ?? string.Empty,
                request.Phone ?? string.Empty,
                request.PhotoPath,
                request.ReportsToUserId,
                request.AppraiserUserId,
                request.ReviewerUserId,
                request.AssignedFormKey,
                request.AssignedFormTemplateId,
                request.MapperCode,
                request.MarkingDataPath,
                request.IsActive,
                request.Roles ?? []),
            User.Identity?.Name,
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        return Ok(ToResponse(result.Value));
    }

    /// <summary>
    /// Assigns one form to many people at once. A null filter matches everyone; the filters combine, so
    /// mapper code plus department narrows to that group. Returns how many changed and how many already
    /// had it.
    /// </summary>
    [HttpPost("assign-form")]
    [Authorize(Roles = PmsRoles.Administrator)]
    [ProducesResponseType<AssignFormResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AssignFormResponse>> AssignFormAsync(
        AssignFormRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.TemplateId is null && string.IsNullOrWhiteSpace(request.FormKey))
        {
            return Problem(
                title: "A form is required",
                detail: "Supply either templateId or formKey.",
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["code"] = "USER_FORM_REQUIRED"
                });
        }

        var result = await directory.AssignFormAsync(
            new AssignFormCommand(
                request.TemplateId,
                request.FormKey,
                request.UserIds,
                request.MapperCode,
                request.Department),
            User.Identity?.Name,
            cancellationToken).ConfigureAwait(false);

        return Ok(new AssignFormResponse(result.Assigned, result.Unchanged, result.Matched));
    }

    /// <summary>
    /// Downloads the bulk assignment sheet as CSV: a header row plus two example lines. The same columns
    /// are what the upload endpoint reads, so a client can fill it in and post it straight back.
    /// </summary>
    [HttpGet("assign-form/template")]
    [Authorize(Roles = PmsRoles.Administrator)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult AssignmentTemplate()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(AssignmentSheet.Template());

        return File(bytes, "text/csv", "form-assignments.csv");
    }

    /// <summary>
    /// Applies a bulk assignment sheet. Each row names a person by email, the mapper code they carry and
    /// optionally the form key; a row that cannot be applied is reported and the rest of the sheet still
    /// runs. Accepts .csv and .xlsx.
    /// </summary>
    [HttpPost("assign-form/bulk")]
    [Authorize(Roles = PmsRoles.Administrator)]
    [ProducesResponseType<BulkAssignResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkAssignResponse>> AssignFormBulkAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);

        IReadOnlyList<AssignmentSheetRow> rows;

        try
        {
            await using var stream = file.OpenReadStream();

            rows = AssignmentSheet.Parse(stream, file.FileName);
        }
        catch (SheetException exception)
        {
            return Problem(
                title: "The sheet could not be read",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["code"] = "USER_ASSIGNMENT_SHEET_INVALID"
                });
        }

        var templates = await forms
            .ListTemplatesAsync(includeUnpublished: true, cancellationToken)
            .ConfigureAwait(false);

        var templateIdsByKey = templates
            .GroupBy(template => template.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Id, StringComparer.Ordinal);

        var result = await directory.AssignFromSheetAsync(
            rows,
            templateIdsByKey,
            User.Identity?.Name,
            cancellationToken).ConfigureAwait(false);

        return Ok(new BulkAssignResponse(
            result.Assigned,
            result.Unchanged,
            result.Matched,
            [.. result.Failures.Select(failure => new BulkAssignFailureResponse(failure.Row, failure.Email, failure.Reason))]));
    }

    /// <summary>
    /// Downloads the user import sheet as CSV: a header row plus one example line. The same columns are
    /// what the import endpoint reads, so a client can fill it in and post it straight back.
    /// </summary>
    [HttpGet("import/template")]
    [Authorize(Roles = PmsRoles.Administrator)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult ImportTemplate()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(UserImportSheet.Template());

        return File(bytes, "text/csv", "user-import.csv");
    }

    /// <summary>
    /// Creates or updates people from an import sheet. A person is matched by email, so the same sheet
    /// can be run again without duplicating anybody; a refused row is reported and the rest still apply.
    /// Accepts .csv and .xlsx.
    /// </summary>
    [HttpPost("import/bulk")]
    [Authorize(Roles = PmsRoles.Administrator)]
    [ProducesResponseType<UserImportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserImportResponse>> ImportBulkAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);

        IReadOnlyList<UserImportRow> rows;

        try
        {
            await using var stream = file.OpenReadStream();

            rows = UserImportSheet.Parse(stream, file.FileName);
        }
        catch (SheetException exception)
        {
            return Problem(
                title: "The sheet could not be read",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["code"] = "USER_IMPORT_SHEET_INVALID"
                });
        }

        var result = await directory
            .ImportFromSheetAsync(rows, User.Identity?.Name, cancellationToken)
            .ConfigureAwait(false);

        return Ok(new UserImportResponse(
            result.Created,
            result.Updated,
            result.Unchanged,
            [.. result.Failures.Select(failure => new ImportFailureResponse(failure.Row, failure.Email, failure.Reason))]));
    }

    /// <summary>Deletes a person. Sessions already issued for them are not revoked by this call.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = PmsRoles.Administrator)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await directory.DeleteAsync(id, cancellationToken).ConfigureAwait(false);

        return deleted ? NoContent() : NotFound();
    }

    /// <summary>The reporting tree, rooted at everyone who has no manager.</summary>
    [HttpGet("org-tree")]
    [ProducesResponseType<IReadOnlyList<OrgNodeResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OrgNodeResponse>>> OrgTreeAsync(CancellationToken cancellationToken)
    {
        var roots = await directory.OrgTreeAsync(cancellationToken).ConfigureAwait(false);

        return Ok(roots.Select(ToResponse).ToArray());
    }

    /// <summary>The people who report directly to one person.</summary>
    [HttpGet("{id:guid}/reports")]
    [ProducesResponseType<IReadOnlyList<UserResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> ReportsAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var reports = await directory.DirectReportsAsync(id, cancellationToken).ConfigureAwait(false);

        return Ok(reports.Select(ToResponse).ToArray());
    }

    /// <summary>The role names the platform recognises, for populating a picker.</summary>
    [HttpGet("roles")]
    [ProducesResponseType<IReadOnlyList<string>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<string>> Roles() => Ok(PmsRoles.All);

    /// <summary>
    /// Directory-wide counts. Restricted to the roles that oversee the institution rather than one
    /// department, so a head of department uses <c>me/team</c> instead.
    /// </summary>
    [HttpGet("stats")]
    [Authorize(Roles = StatsRoles)]
    [ProducesResponseType<UserStatsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<UserStatsResponse>> StatsAsync(CancellationToken cancellationToken)
    {
        var stats = await directory.StatsAsync(cancellationToken).ConfigureAwait(false);

        return Ok(new UserStatsResponse(
            stats.Total,
            stats.Active,
            stats.Inactive,
            stats.WithManager,
            stats.WithoutManager,
            stats.EmailVerified,
            stats.NeverSignedIn,
            stats.ByRole,
            stats.ByDepartment));
    }

    /// <summary>
    /// Everyone below the caller at any depth. This is how a head of department sees their subordinates
    /// without needing the administrator role, and it works for a reviewer or vice chancellor too.
    /// </summary>
    [HttpGet("me/team")]
    [ProducesResponseType<IReadOnlyList<UserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> MyTeamAsync(CancellationToken cancellationToken)
    {
        if (CurrentUserId() is not { } userId)
        {
            return Unauthorized();
        }

        var team = await directory.SubtreeAsync(userId, cancellationToken).ConfigureAwait(false);

        return Ok(team.Select(ToResponse).ToArray());
    }

    /// <summary>The caller's own profile, so a client does not have to know its id.</summary>
    [HttpGet("me")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserResponse>> MeAsync(CancellationToken cancellationToken)
    {
        if (CurrentUserId() is not { } userId)
        {
            return Unauthorized();
        }

        var result = await directory.GetAsync(userId, cancellationToken).ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Roles allowed to read the directory-wide counts.</summary>
    private const string StatsRoles =
        PmsRoles.Hr + "," + PmsRoles.Administrator + "," + PmsRoles.Reviewer + "," + PmsRoles.ViceChancellor;

    /// <summary>Reads the subject claim the token service writes, which holds the user id.</summary>
    private Guid? CurrentUserId() =>
        Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null;

    private ObjectResult Failure<T>(UserResult<T> result)
        where T : class
    {
        var (status, code, title) = result.Failure switch
        {
            UserFailureReason.NotFound => (StatusCodes.Status404NotFound, "USER_NOT_FOUND", "User not found"),
            UserFailureReason.Conflict => (StatusCodes.Status409Conflict, "USER_EXISTS", "User already exists"),
            UserFailureReason.InvalidHierarchy => (StatusCodes.Status400BadRequest, "USER_HIERARCHY_INVALID", "Hierarchy is not valid"),
            _ => (StatusCodes.Status400BadRequest, "USER_INVALID", "Profile is not valid")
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

    private static UserResponse ToResponse(UserProfile user) =>
        new(
            user.Id,
            user.Email,
            user.DisplayName,
            user.FirstName,
            user.MiddleName,
            user.LastName,
            user.FullName,
            user.Initials,
            user.EmployeeNumber,
            user.Department,
            user.Designation,
            user.Phone,
            user.PhotoPath,
            user.ReportsToUserId,
            user.AppraiserUserId,
            user.ReviewerUserId,
            user.AssignedFormKey,
            user.AssignedFormTemplateId,
            user.MapperCode,
            user.MarkingDataPath,
            user.IsActive,
            user.Roles,
            user.EmailVerifiedAt,
            user.LastLoginAt,
            user.CreatedAt,
            user.ModifiedAt);

    private static OrgNodeResponse ToResponse(OrgNode node) =>
        new(
            node.Id,
            node.FullName,
            node.Email,
            node.Designation,
            node.Department,
            node.Roles,
            node.Reports.Select(ToResponse).ToArray());
}
