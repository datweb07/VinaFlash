using EnglishFlash.Application.Interfaces;

namespace EnglishFlash.Application.Services;

public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}
