using System.Globalization;

namespace VinaFlash.Application.Privacy;

/// <summary>
/// Đã yêu cầu xóa tài khoản trên máy này. Máy chủ ẩn danh dữ liệu sau thời gian chờ, còn bản sao nằm trong máy thì app phải tự xóa.
/// </summary>
public sealed record LocalErasure(Guid UserId, DateTime DueAtUtc)
{
    /// <summary>Máy chủ chạy việc xóa mỗi ngày một lần, nên đợi thêm một ngày rồi mới coi là đã xóa.</summary>
    public static readonly TimeSpan Slack = TimeSpan.FromDays(1);

    public enum Step { Wait, Ask, Erase }

    /// <param name="signedInAs">Tài khoản đang đăng nhập trên máy, null là khách.</param>
    /// <returns>
    /// Còn đăng nhập đúng tài khoản đó thì phải hỏi máy chủ, vì có thể đã hủy yêu cầu ở máy khác. Phiên bị từ chối (tài khoản không còn)
    /// hoặc đã đăng xuất thì xóa được.
    /// </returns>
    public Step Next(DateTime utcNow, Guid? signedInAs) =>
        utcNow < DueAtUtc + Slack ? Step.Wait : signedInAs == UserId ? Step.Ask : Step.Erase;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{UserId:N}|{DueAtUtc.Ticks}");

    public static LocalErasure? Parse(string? text) =>
        text?.Split('|') is [var id, var ticks] && Guid.TryParseExact(id, "N", out var user) && long.TryParse(ticks, NumberStyles.None, CultureInfo.InvariantCulture, out long due)
            && due <= DateTime.MaxValue.Ticks - Slack.Ticks
            ? new LocalErasure(user, new DateTime(due, DateTimeKind.Utc)) : null;
}
