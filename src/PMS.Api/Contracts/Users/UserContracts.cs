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
    string EmployeeNumber,
    string Department,
    string Designation,
    string Phone,
    string? PhotoPath,
    Guid? ReportsToUserId,
    Guid? AppraiserUserId,
    Guid? ReviewerUserId,
    string? AssignedFormKey,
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
    string? MarkingDataPath,
    bool IsActive,
    IReadOnlyList<string> Roles);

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
