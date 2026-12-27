using VinaFlash.Application.Common;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Máy đang chạy làm được gì. Màn hình hỏi theo từng khả năng ở đây chứ không hỏi tên nền tảng;
/// thứ gì máy không có thì ẩn đi, không để nút bấm vào không có gì xảy ra.
/// </summary>
public static class ThisDevice
{
    /// <summary>Máy tính có chuột và bàn phím.</summary>
    public static bool IsDesktop { get; } = OperatingSystem.IsWindows() || OperatingSystem.IsMacCatalyst() || OperatingSystem.IsLinux();

    /// <summary>iPhone, iPad hoặc Mac. <c>IsIOS()</c> trả về true cả trên Mac nên không dùng để phân biệt hai loại.</summary>
    public static bool IsApple { get; } = OperatingSystem.IsIOS() || OperatingSystem.IsMacCatalyst();

    public static bool IsPhone { get; } = OperatingSystem.IsAndroid() || (OperatingSystem.IsIOS() && !OperatingSystem.IsMacCatalyst());

    /// <summary>Có bộ rung. iPad và máy tính không có.</summary>
    public static bool CanVibrate => IsPhone && !(IsApple && DeviceInfo.Current.Idiom == DeviceIdiom.Tablet);

    /// <summary>Tự hẹn được lời nhắc kể cả khi app đã đóng.</summary>
    public static bool CanRemind => IsPhone || IsApple;

    /// <summary>Có tiện ích chuỗi ngày ngoài màn hình chính.</summary>
    public static bool HasWidget { get; } = OperatingSystem.IsAndroid();

    /// <summary>Màn hình rộng: nội dung gom vào giữa cho dễ đọc. Windows giữ bố cục đang có.</summary>
    public static bool IsWide => OperatingSystem.IsMacCatalyst() || (IsApple && DeviceInfo.Current.Idiom == DeviceIdiom.Tablet);

    /// <summary>Có được bán kim cương và gói bằng chuyển khoản không. App Store buộc dùng cách mua của Apple nên bản đó phải ẩn hết.</summary>
    public static bool MaySell =>
#if VF_APPSTORE
        false;
#else
        true;
#endif

    /// <summary>Tên nền tảng theo cách gọi của máy chủ và trang tải.</summary>
    public static string Platform { get; } =
        OperatingSystem.IsAndroid() ? AppPlatform.Android
        : OperatingSystem.IsMacCatalyst() ? AppPlatform.MacOS
        : OperatingSystem.IsIOS() ? AppPlatform.IOS
        : OperatingSystem.IsWindows() ? AppPlatform.Windows
        : AppPlatform.Linux;

    /// <summary>Dòng chú thích dưới mục Nhắc học hằng ngày.</summary>
    public static string ReminderNote => CanRemind ? AppStrings.MayNayTuNhacDungGio : AppStrings.NhacHocTrenMayHienChi;
}

/// <summary>Nơi app cất tệp. Trên macOS thư mục mặc định dùng chung với mọi app khác nên phải có ngăn riêng.</summary>
public static class AppFolders
{
    public static string Data { get; } = Own(FileSystem.AppDataDirectory, "Application Support");

    public static string Cache { get; } = Own(FileSystem.CacheDirectory);

    private static string Own(string root, string inside = "") =>
        OperatingSystem.IsMacCatalyst() ? Directory.CreateDirectory(Path.Combine(root, inside, "VinaFlash")).FullName : root;
}
