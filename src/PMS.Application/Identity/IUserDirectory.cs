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

    /// <summary>
    /// Assigns one form to everyone matching the filter, so thousands of profiles do not have to be
    /// edited one at a time. Returns how many changed and how many already had it.
    /// </summary>
    Task<AssignFormResult> AssignFormAsync(
        AssignFormCommand command,
        string? actor,
        CancellationToken cancellationToken);

    /// <summary>
    /// Applies a bulk assignment sheet. Each row names a person by email and the form code they carry;
    /// a row that cannot be applied is reported and the rest of the sheet still runs.
    /// </summary>
    Task<BulkAssignResult> AssignFromSheetAsync(
        IReadOnlyList<AssignmentSheetRow> rows,
        IReadOnlyDictionary<string, Guid> templateIdsByKey,
        string? actor,
        CancellationToken cancellationToken);

    /// <summary>
    /// Creates or updates people from an import sheet. A person is matched by email, so the same sheet
    /// can be run again without duplicating anybody, and a refused row never stops the rest.
    /// </summary>
    Task<UserImportResult> ImportFromSheetAsync(
        IReadOnlyList<UserImportRow> rows,
        string? actor,
        CancellationToken cancellationToken);

    /// <summary>The reporting tree, rooted at everyone who has no manager.</summary>
    Task<IReadOnlyList<OrgNode>> OrgTreeAsync(CancellationToken cancellationToken);

    /// <summary>The people who report directly to <paramref name="userId"/>.</summary>
    Task<IReadOnlyList<UserProfile>> DirectReportsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Everyone below <paramref name="userId"/> at any depth, so a head of department sees the whole
    /// branch rather than only the first level.
    /// </summary>
    Task<IReadOnlyList<UserProfile>> SubtreeAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Directory-wide counts, for the administration and oversight dashboards.</summary>
    Task<UserStats> StatsAsync(CancellationToken cancellationToken);
}
