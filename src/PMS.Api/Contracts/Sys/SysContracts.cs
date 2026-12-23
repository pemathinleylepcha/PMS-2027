using System.ComponentModel.DataAnnotations;

namespace PMS.Api.Contracts.Sys;

/// <summary>What the administration surface reports about the running process.</summary>
public sealed record SysStatusResponse(
    string Environment,
    string SeedProvider,
    bool SeedEnabled,
    bool EnsureSchema,
    string IdentityStore,
    int UserCount,
    IReadOnlyList<string> Roles,
    string? Warning);

/// <summary>Result of a seeding run triggered from the browser.</summary>
public sealed record SysSeedResponse(int UsersCreated, int UsersSkipped, string Provider);

/// <summary>A user as the administration surface exposes it.</summary>
public sealed record SysUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    bool IsActive,
    IReadOnlyList<string> Roles,
    DateTimeOffset? EmailVerifiedAt,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset CreatedAt);

/// <summary>Creates a user. Email is the natural key and cannot be changed afterwards.</summary>
public sealed record CreateSysUserRequest(
    [Required, EmailAddress, MaxLength(320)] string Email,
    [Required, MaxLength(200)] string DisplayName,
    bool IsActive,
    string[] Roles);

/// <summary>Updates a user. Email is immutable, so it is absent by design.</summary>
public sealed record UpdateSysUserRequest(
    [Required, MaxLength(200)] string DisplayName,
    bool IsActive,
    string[] Roles);
