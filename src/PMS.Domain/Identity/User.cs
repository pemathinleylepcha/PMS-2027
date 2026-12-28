using PMS.Domain.Common;

namespace PMS.Domain.Identity;

/// <summary>
/// A person who can sign in. There is no password: identity is proven either by a single-use link
/// delivered to <see cref="Email"/> or by an external OAuth/OIDC provider.
/// </summary>
public sealed class User : AuditableEntity
{
    public string Email { get; set; } = string.Empty;

    /// <summary>Upper-invariant form of <see cref="Email"/> used for lookups and uniqueness.</summary>
    public string NormalizedEmail { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string MiddleName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    /// <summary>Payroll or HR identifier. Unique across the directory when set.</summary>
    public string EmployeeNumber { get; set; } = string.Empty;

    public string Department { get; set; } = string.Empty;

    public string Designation { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    /// <summary>
    /// Where the profile photo is stored, relative to the upload root. Null when no photo was supplied;
    /// the bytes never live in the database.
    /// </summary>
    public string? PhotoPath { get; set; }

    /// <summary>The person this account reports to. Null for the top of the hierarchy.</summary>
    public Guid? ReportsToUserId { get; set; }

    /// <summary>The appraiser who scores this person's appraisal. Null until one is assigned.</summary>
    public Guid? AppraiserUserId { get; set; }

    /// <summary>The reviewer who checks the appraiser's marks. Null until one is assigned.</summary>
    public Guid? ReviewerUserId { get; set; }

    /// <summary>The form code this person is assessed with, matching a template key.</summary>
    public string? AssignedFormKey { get; set; }

    /// <summary>
    /// The template the person's appraisal uses. Stored beside the key so an assignment survives a
    /// template being re-versioned, and so a client can link straight to the form.
    /// </summary>
    public Guid? AssignedFormTemplateId { get; set; }

    /// <summary>
    /// The institute form code this person is mapped to, such as <c>NCAP001</c>. It lives on the person
    /// rather than on a role, so a bulk assignment can select people by the code they carry.
    /// </summary>
    public string? MapperCode { get; set; }

    /// <summary>
    /// Where this person's marking data file is stored, relative to the upload root. The file itself is
    /// produced by the appraisal run, so the path is recorded rather than the contents.
    /// </summary>
    public string? MarkingDataPath { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Set the first time the address is proven, by link or by a verified provider claim.</summary>
    public DateTimeOffset? EmailVerifiedAt { get; set; }

    public DateTimeOffset? LastLoginAt { get; set; }

    public List<string> Roles { get; set; } = [];

    /// <summary>
    /// The name to show when the parts are known, falling back to <see cref="DisplayName"/> so an
    /// account created before the profile fields existed still renders.
    /// </summary>
    public string FullName
    {
        get
        {
            var parts = new[] { FirstName, MiddleName, LastName }
                .Where(part => !string.IsNullOrWhiteSpace(part))
                .ToArray();

            return parts.Length > 0 ? string.Join(' ', parts) : DisplayName;
        }
    }

    public bool HasRole(string role) => Roles.Contains(role, StringComparer.Ordinal);
}
