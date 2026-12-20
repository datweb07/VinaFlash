namespace EnglishFlash.Application.Interfaces;

/// <summary>
/// Trừu tượng hóa thời gian UTC để dễ dàng giả lập (mock) trong unit test.
/// </summary>
public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}
