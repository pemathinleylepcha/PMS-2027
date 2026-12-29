namespace PMS.Application.Identity;

/// <summary>Why a directory operation did not succeed. Mapped to a status code by the API.</summary>
public enum UserFailureReason
{
    NotFound = 0,
    Conflict = 1,
    InvalidProfile = 2,
    InvalidHierarchy = 3
}

/// <summary>
/// Outcome of a directory operation: either a value or a failure with a message and, for validation
/// failures, per-field errors keyed by the request property name.
/// </summary>
public sealed class UserResult<T>
    where T : class
{
    public UserResult(T value)
    {
        ArgumentNullException.ThrowIfNull(value);

        Value = value;
    }

    public UserResult(UserFailureReason failure, string message, IReadOnlyDictionary<string, string[]>? errors = null)
    {
        ArgumentNullException.ThrowIfNull(message);

        Failure = failure;
        Message = message;
        Errors = errors;
    }

    public T? Value { get; }

    public UserFailureReason? Failure { get; }

    public string? Message { get; }

    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    public bool Succeeded => Failure is null;
}

/// <summary>
/// Everything the directory knows about one person, including the hierarchy links and the appraisal
/// assignment. Names are split so a report can print them in order.
/// </summary>
public sealed record UserProfile(
    Guid Id,
    string Email,
    string DisplayName,
    string FirstName,
    string MiddleName,
    string LastName,
    string FullName,
    string Initials,
    string EmployeeNumber,
    string Department,
    string Designation,
    string Phone,
    string? PhotoPath,
    Guid? ReportsToUserId,
    Guid? AppraiserUserId,
    Guid? ReviewerUserId,
    string? AssignedFormKey,
    Guid? AssignedFormTemplateId,
    string? MapperCode,
    string? MarkingDataPath,
    bool IsActive,
    IReadOnlyList<string> Roles,
    DateTimeOffset? EmailVerifiedAt,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ModifiedAt);

/// <summary>Creates a person. Email is the natural key and cannot be changed afterwards.</summary>
public sealed record CreateUserCommand(
    string Email,
    string FirstName,
    string MiddleName,
    string LastName,
    string EmployeeNumber,
    string Department,
    string Designation,
    string Phone,
    string? PhotoPath,
    Guid? ReportsToUserId,
    Guid? AppraiserUserId,
    Guid? ReviewerUserId,
    string? AssignedFormKey,
    Guid? AssignedFormTemplateId,
    string? MapperCode,
    string? MarkingDataPath,
    bool IsActive,
    IReadOnlyList<string> Roles);

/// <summary>Replaces the editable parts of a person. Email is immutable, so it is absent by design.</summary>
public sealed record UpdateUserCommand(
    string FirstName,
    string MiddleName,
    string LastName,
    string EmployeeNumber,
    string Department,
    string Designation,
    string Phone,
    string? PhotoPath,
    Guid? ReportsToUserId,
    Guid? AppraiserUserId,
    Guid? ReviewerUserId,
    string? AssignedFormKey,
    Guid? AssignedFormTemplateId,
    string? MapperCode,
    string? MarkingDataPath,
    bool IsActive,
    IReadOnlyList<string> Roles);

/// <summary>
/// Assigns one form to many people at once. Everyone matching the filter is updated, so an
/// administrator does not have to edit thousands of profiles one at a time. A null filter matches
/// everyone; the filters combine, so a mapper code plus department narrows to that group.
/// </summary>
public sealed record AssignFormCommand(
    Guid? TemplateId,
    string? FormKey,
    IReadOnlyList<Guid>? UserIds,
    string? MapperCode,
    string? Department);

/// <summary>How many people an assignment touched, and how many already had that form.</summary>
public sealed record AssignFormResult(int Assigned, int Unchanged, int Matched);

/// <summary>One import row that was refused, or applied with a link left unset, and why.</summary>
public sealed record ImportFailure(int Row, string Email, string Reason);

/// <summary>
/// Outcome of a user import: how many people were created, updated or already matched the sheet, and
/// every row that was refused or only partly applied.
/// </summary>
public sealed record UserImportResult(
    int Created,
    int Updated,
    int Unchanged,
    IReadOnlyList<ImportFailure> Failures);

/// <summary>One row of a bulk assignment sheet that could not be applied, with the reason.</summary>
public sealed record BulkAssignFailure(int Row, string Email, string Reason);

/// <summary>
/// Outcome of a bulk assignment: how many people changed, how many already had the form, and every
/// row that was refused. A refused row never stops the rest of the sheet.
/// </summary>
public sealed record BulkAssignResult(
    int Assigned,
    int Unchanged,
    int Matched,
    IReadOnlyList<BulkAssignFailure> Failures);

/// <summary>One node of the reporting tree, with the people who report to it.</summary>
public sealed record OrgNode(
    Guid Id,
    string FullName,
    string Email,
    string Designation,
    string Department,
    IReadOnlyList<string> Roles,
    IReadOnlyList<OrgNode> Reports);

/// <summary>
/// Directory-wide counts. Roles are keyed by role name and departments by department name, both ordered
/// so a dashboard renders the same way on every call.
/// </summary>
public sealed record UserStats(
    int Total,
    int Active,
    int Inactive,
    int WithManager,
    int WithoutManager,
    int EmailVerified,
    int NeverSignedIn,
    IReadOnlyDictionary<string, int> ByRole,
    IReadOnlyDictionary<string, int> ByDepartment);
