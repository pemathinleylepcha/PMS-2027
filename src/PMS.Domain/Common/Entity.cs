namespace PMS.Domain.Common;

/// <summary>
/// Base type for persisted aggregates. Identity is assigned by the store, never by callers.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; protected init; } = Guid.CreateVersion7();
}
