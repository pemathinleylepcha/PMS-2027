using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Contracts.Sys;
using PMS.Application.Common.Abstractions;
using PMS.Application.Identity.Abstractions;
using PMS.Application.Seeding;
using PMS.Domain.Identity;

namespace PMS.Api.Controllers;

/// <summary>
/// Administration surface for the running process: seeding control and user CRUD. Every action requires
/// the Administrator role, and seeding is additionally refused outside Development unless it is enabled
/// in configuration, so this cannot become an unauthenticated way to write data.
/// </summary>
[ApiController]
[Route("api/sys")]
[Authorize(Roles = PmsRoles.Administrator)]
[Tags("Administration")]
public sealed class SysController(
    IUserStore users,
    IDataSeeder seeder,
    IClock clock,
    IConfiguration configuration,
    IHostEnvironment environment) : ControllerBase
{
    /// <summary>Reports the environment, the configured seeder and the store the API actually reads.</summary>
    [HttpGet("status")]
    [ProducesResponseType<SysStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<SysStatusResponse>> StatusAsync(CancellationToken cancellationToken)
    {
        var options = CurrentSeedOptions();
        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        return Ok(new SysStatusResponse(
            environment.EnvironmentName,
            options.Provider,
            options.Enabled,
            options.EnsureSchema,
            users.GetType().Name,
            all.Count,
            PmsRoles.All,
            MismatchWarning(options)));
    }

    /// <summary>Runs the configured seeder. Idempotent, so pressing it twice creates nothing new.</summary>
    [HttpPost("seed")]
    [ProducesResponseType<SysSeedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<SysSeedResponse>> SeedAsync(CancellationToken cancellationToken)
    {
        var options = CurrentSeedOptions();

        if (!options.Enabled && !environment.IsDevelopment())
        {
            return Problem(
                title: "Seeding is disabled",
                detail: $"Seeding is not enabled in {environment.EnvironmentName}. Set Seed:Enabled to allow it.",
                statusCode: StatusCodes.Status403Forbidden,
                extensions: new Dictionary<string, object?> { ["code"] = "SEEDING_DISABLED" });
        }

        var result = await seeder.SeedAsync(cancellationToken).ConfigureAwait(false);

        return Ok(new SysSeedResponse(result.UsersCreated, result.UsersSkipped, options.Provider));
    }

    /// <summary>Lists every user in the active identity store.</summary>
    [HttpGet("users")]
    [ProducesResponseType<IReadOnlyList<SysUserResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SysUserResponse>>> ListUsersAsync(CancellationToken cancellationToken)
    {
        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        return Ok(all.Select(ToResponse).ToArray());
    }

    /// <summary>Returns one user.</summary>
    [HttpGet("users/{id:guid}")]
    [ProducesResponseType<SysUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SysUserResponse>> GetUserAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);

        return user is null ? NotFound() : Ok(ToResponse(user));
    }

    /// <summary>Creates a user. The email must be unique across the store.</summary>
    [HttpPost("users")]
    [ProducesResponseType<SysUserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SysUserResponse>> CreateUserAsync(
        CreateSysUserRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (ValidateRoles(request.Roles) is { } roleError)
        {
            return roleError;
        }

        var normalizedEmail = Normalize(request.Email);
        var existing = await users
            .FindByNormalizedEmailAsync(normalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            return ConflictProblem($"A user with the address {request.Email} already exists.");
        }

        var user = new User
        {
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            DisplayName = request.DisplayName.Trim(),
            IsActive = request.IsActive,
            Roles = [.. request.Roles],
            CreatedAt = clock.UtcNow,
            CreatedBy = User.Identity?.Name
        };

        await users.AddAsync(user, cancellationToken).ConfigureAwait(false);

        return Created(new Uri($"/api/sys/users/{user.Id}", UriKind.Relative), ToResponse(user));
    }

    /// <summary>Updates display name, active flag and roles. Email is immutable.</summary>
    [HttpPut("users/{id:guid}")]
    [ProducesResponseType<SysUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SysUserResponse>> UpdateUserAsync(
        Guid id,
        UpdateSysUserRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (ValidateRoles(request.Roles) is { } roleError)
        {
            return roleError;
        }

        var user = await users.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);

        if (user is null)
        {
            return NotFound();
        }

        user.DisplayName = request.DisplayName.Trim();
        user.IsActive = request.IsActive;
        user.Roles = [.. request.Roles];
        user.ModifiedAt = clock.UtcNow;
        user.ModifiedBy = User.Identity?.Name;

        await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);

        return Ok(ToResponse(user));
    }

    /// <summary>Deletes a user. Sessions already issued for it are not revoked by this call.</summary>
    [HttpDelete("users/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUserAsync(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await users.DeleteAsync(id, cancellationToken).ConfigureAwait(false);

        return deleted ? NoContent() : NotFound();
    }

    private SeedOptions CurrentSeedOptions() =>
        configuration.GetSection(SeedOptions.SectionName).Get<SeedOptions>() ?? new SeedOptions();

    /// <summary>
    /// The seeder and the identity store are configured independently, so they can disagree. Surfacing
    /// that is the difference between "seeding did nothing" and a silent no-op.
    /// </summary>
    private string? MismatchWarning(SeedOptions options)
    {
        var storeIsSql = users.GetType().Name.Contains("Sql", StringComparison.OrdinalIgnoreCase);

        if (SeedProviders.IsSql(options.Provider) == storeIsSql)
        {
            return null;
        }

        return $"Seed:Provider is '{options.Provider}' but the API reads from {users.GetType().Name}. "
            + "Seeded rows will not be visible to the running API.";
    }

    private ObjectResult? ValidateRoles(string[] roles)
    {
        var unknown = roles.Where(role => !PmsRoles.IsKnown(role)).ToArray();

        return unknown.Length == 0
            ? null
            : Problem(
                title: "Unknown role",
                detail: $"Unknown role(s): {string.Join(", ", unknown)}. Known roles: {string.Join(", ", PmsRoles.All)}.",
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { ["code"] = "UNKNOWN_ROLE" });
    }

    private ObjectResult ConflictProblem(string detail) =>
        Problem(
            title: "User already exists",
            detail: detail,
            statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?> { ["code"] = "USER_EXISTS" });

    private static SysUserResponse ToResponse(User user) =>
        new(
            user.Id,
            user.Email,
            user.DisplayName,
            user.IsActive,
            user.Roles,
            user.EmailVerifiedAt,
            user.LastLoginAt,
            user.CreatedAt);

    private static string Normalize(string email) => email.Trim().ToUpperInvariant();
}
