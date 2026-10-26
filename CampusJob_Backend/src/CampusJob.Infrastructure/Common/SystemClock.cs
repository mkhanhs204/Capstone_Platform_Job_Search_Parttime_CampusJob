using CampusJob.Application.Abstractions.Common;

namespace CampusJob.Infrastructure.Common;

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
