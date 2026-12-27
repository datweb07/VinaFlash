using System.Globalization;

namespace VinaFlash.Application.Services;

/// <summary>Số trên thanh đầu trang phải ngắn: từ 10.000 thì rút gọn. Luôn làm tròn xuống để không báo nhiều hơn số đang có.</summary>
public static class CompactNumber
{
    private static readonly CultureInfo Vietnam = CultureInfo.GetCultureInfo("vi-VN");

    public static string Format(long value) => value switch
    {
        >= 1_000_000 => Cut(value, 1_000_000) + "M",
        >= 10_000 => Cut(value, 1_000) + "K",
        _ => value.ToString(CultureInfo.InvariantCulture)
    };

    // Dưới 100 thì giữ một chữ số lẻ: 12,5K; từ 100 trở lên thì bỏ
    private static string Cut(long value, long unit) => value >= 100 * unit
        ? (value / unit).ToString(CultureInfo.InvariantCulture)
        : (Math.Floor(value * 10m / unit) / 10m).ToString("0.#", Vietnam);
}
