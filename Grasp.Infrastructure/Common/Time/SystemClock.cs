using Grasp.Application.Common.Abstractions;

namespace Grasp.Infrastructure.Common.Time;

internal sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
