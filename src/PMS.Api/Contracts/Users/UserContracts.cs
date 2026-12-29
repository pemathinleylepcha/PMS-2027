namespace PMS.Api.Contracts.Users;

/// <summary>
/// One person as the directory returns them. The name is sent both split and composed so a client can
/// print either form without re-deriving it.
/// </summary>
public sealed record UserResponse(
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

/// <summary>Creates a person. The email is the natural key and cannot be changed later.</summary>
public sealed record CreateUserRequest(
    string Email,
    string FirstName,
    string? MiddleName,
    string LastName,
    string? EmployeeNumber,
    string? Department,
    string? Designation,
    string? Phone,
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
public sealed record UpdateUserRequest(
    string FirstName,
    string? MiddleName,
    string LastName,
    string? EmployeeNumber,
    string? Department,
    string? Designation,
    string? Phone,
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
/// Assigns one form to many people at once. A null filter matches everyone; the filters combine, so
/// mapper code plus department narrows to that group.
/// </summary>
public sealed record AssignFormRequest(
    Guid? TemplateId,
    string? FormKey,
    IReadOnlyList<Guid>? UserIds,
    string? MapperCode,
    string? Department);

/// <summary>How many people an assignment touched.</summary>
public sealed record AssignFormResponse(int Assigned, int Unchanged, int Matched);

/// <summary>One sheet row that could not be applied, with the reason it was refused.</summary>
public sealed record BulkAssignFailureResponse(int Row, string Email, string Reason);

/// <summary>Outcome of a bulk assignment sheet, including every row that was refused.</summary>
public sealed record BulkAssignResponse(
    int Assigned,
    int Unchanged,
    int Matched,
    IReadOnlyList<BulkAssignFailureResponse> Failures);

/// <summary>One import row that was refused, or applied with a link left unset, and why.</summary>
public sealed record ImportFailureResponse(int Row, string Email, string Reason);

/// <summary>Outcome of a user import sheet, including every row that was refused.</summary>
public sealed record UserImportResponse(
    int Created,
    int Updated,
    int Unchanged,
    IReadOnlyList<ImportFailureResponse> Failures);

/// <summary>One node of the reporting tree, with the people who report to it.</summary>
public sealed record OrgNodeResponse(
    Guid Id,
    string FullName,
    string Email,
    string Designation,
    string Department,
    IReadOnlyList<string> Roles,
    IReadOnlyList<OrgNodeResponse> Reports);

/// <summary>Directory-wide counts for the oversight dashboards.</summary>
public sealed record UserStatsResponse(
    int Total,
    int Active,
    int Inactive,
    int WithManager,
    int WithoutManager,
    int EmailVerified,
    int NeverSignedIn,
    IReadOnlyDictionary<string, int> ByRole,
    IReadOnlyDictionary<string, int> ByDepartment);
