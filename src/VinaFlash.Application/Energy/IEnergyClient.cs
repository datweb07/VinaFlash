using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Energy;

/// <summary>Số mili giây kể từ lúc máy khởi động, tính cả lúc máy ngủ. Người dùng không chỉnh được.</summary>
public interface IBootClock
{
    long Milliseconds { get; }
}

/// <param name="Allowed">Sai nghĩa là chưa đủ năng lượng và chưa trừ gì.</param>
public sealed record LessonPass(bool Allowed, int Charged, EnergyDto Energy);

/// <summary>Năng lượng phía app: đọc được ngay từ máy, mất mạng vẫn trừ và đầy lại đúng, có mạng thì nghe theo máy chủ.</summary>
public interface IEnergyClient
{
    /// <summary>Có thể gọi từ luồng nền.</summary>
    event EventHandler<EnergyDto>? Changed;

    /// <summary>Chỉ đọc bản trên máy, không chờ mạng.</summary>
    Task<EnergyDto> GetAsync(CancellationToken ct = default);

    /// <summary>Gửi những gì đã làm lúc mất mạng rồi lấy số mới nhất. Không bao giờ ném lỗi mạng.</summary>
    Task<EnergyDto> RefreshAsync(CancellationToken ct = default);

    /// <summary>Gọi đúng một lần khi vào bài. Lỗi mạng thì tính tạm trên máy, không chặn người học.</summary>
    Task<LessonPass> StartLessonAsync(Guid lessonId, CancellationToken ct = default);

    /// <summary>Vào rồi mà chưa trả lời câu nào, hoặc bài lỗi: trả lại. Đúng khi thật sự có hoàn.</summary>
    Task<bool> RefundAsync(Guid lessonId, CancellationToken ct = default);

    Task<Result<EnergyDto>> BuyAsync(CurrencyType currency, Guid key, CancellationToken ct = default);

    /// <summary>Quà đúng liên tiếp khi lượt học chưa tới được máy chủ. Trả về số thật sự được cộng.</summary>
    Task<int> AddComboAsync(int won, CancellationToken ct = default);

    /// <summary>Thưởng ôn tập cho người chưa đăng nhập; đã đăng nhập thì máy chủ thưởng nên trả 0.</summary>
    Task<int> RewardGuestPracticeAsync(CancellationToken ct = default);

    /// <summary>Đăng xuất: số trong bình ở lại máy, phần của tài khoản thì bỏ.</summary>
    Task SignOutAsync(CancellationToken ct = default);
}
