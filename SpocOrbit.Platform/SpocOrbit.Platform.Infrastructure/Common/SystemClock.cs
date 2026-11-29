using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Infrastructure.Common;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
