namespace PMS.Application.Common.Abstractions;

/// <summary>
/// Abstraction over the system clock so time-dependent behaviour is testable.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
