using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Contracts.Users;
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
public sealed class UsersController(IUserDirectory directory) : ControllerBase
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
            user.EmployeeNumber,
            user.Department,
            user.Designation,
            user.Phone,
            user.PhotoPath,
            user.ReportsToUserId,
            user.AppraiserUserId,
            user.ReviewerUserId,
            user.AssignedFormKey,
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
