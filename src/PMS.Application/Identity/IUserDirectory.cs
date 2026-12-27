namespace PMS.Application.Identity;

/// <summary>
/// Use cases for the people directory: profiles, roles, the reporting hierarchy and the appraisal
/// assignment. Every write validates the hierarchy so a cycle can never be stored.
/// </summary>
public interface IUserDirectory
{
    Task<IReadOnlyList<UserProfile>> ListAsync(CancellationToken cancellationToken);

    Task<UserResult<UserProfile>> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task<UserResult<UserProfile>> CreateAsync(
        CreateUserCommand command,
        string? actor,
        CancellationToken cancellationToken);

    Task<UserResult<UserProfile>> UpdateAsync(
        Guid userId,
        UpdateUserCommand command,
        string? actor,
        CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The reporting tree, rooted at everyone who has no manager.</summary>
    Task<IReadOnlyList<OrgNode>> OrgTreeAsync(CancellationToken cancellationToken);

    /// <summary>The people who report directly to <paramref name="userId"/>.</summary>
    Task<IReadOnlyList<UserProfile>> DirectReportsAsync(Guid userId, CancellationToken cancellationToken);
}
