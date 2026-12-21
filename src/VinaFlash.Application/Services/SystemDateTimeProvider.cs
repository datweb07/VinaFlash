using VinaFlash.Application.Interfaces;

namespace VinaFlash.Application.Services;

public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}
