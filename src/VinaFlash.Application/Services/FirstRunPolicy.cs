namespace VinaFlash.Application.Services;

/// <summary>Quy tắc của lần đầu mở app (mục 4.3).</summary>
public static class FirstRunPolicy
{
    /// <summary>Người đang dùng bản cũ (đã đăng nhập hoặc đã có XP) không phải xem lại phần chào mừng.</summary>
    public static bool ShouldShowOnboarding(bool onboardingCompleted, bool isLoggedIn, int totalXp) =>
        !onboardingCompleted && !isLoggedIn && totalXp <= 0;

    /// <summary>Mời tạo tài khoản và hỏi quyền thông báo chỉ sau khi đã học xong bài đầu tiên.</summary>
    public static bool ShouldShowAfterFirstLesson(bool pending, int totalXp) => pending && totalXp > 0;
}
