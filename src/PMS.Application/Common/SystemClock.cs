using PMS.Application.Common.Abstractions;

namespace PMS.Application.Common;

/// <inheritdoc />
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
