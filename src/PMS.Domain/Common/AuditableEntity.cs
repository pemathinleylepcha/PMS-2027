namespace PMS.Domain.Common;

/// <summary>
/// Entity that records who created and last changed it, and when.
/// Populated by the persistence layer from the authenticated principal — never from request payloads.
/// </summary>
public abstract class AuditableEntity : Entity
{
    public DateTimeOffset CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAt { get; set; }
    public string? ModifiedBy { get; set; }
}
