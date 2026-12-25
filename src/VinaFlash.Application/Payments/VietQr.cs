using System.Text;

namespace VinaFlash.Application.Payments;

/// <summary>Chuỗi mã VietQR chuyển nhanh tới tài khoản, theo chuẩn EMVCo và quy ước của NAPAS. Tự tạo nên không cần trang vẽ ảnh ngoài.</summary>
public static class VietQr
{
    private const string NapasId = "A000000727";
    private const string ToAccount = "QRIBFTTA";

    public static string Build(string bankBin, string accountNumber, long amountVnd, string content)
    {
        string receiver = Field("00", bankBin) + Field("01", accountNumber);
        string body =
            Field("00", "01") +
            Field("01", "12") + // 12 = mã dùng một lần, có sẵn số tiền
            Field("38", Field("00", NapasId) + Field("01", receiver) + Field("02", ToAccount)) +
            Field("53", "704") +
            Field("54", amountVnd.ToString(System.Globalization.CultureInfo.InvariantCulture)) +
            Field("58", "VN") +
            Field("62", Field("08", content)) +
            "6304";
        return body + Crc(body);
    }

    private static string Field(string id, string value) =>
        value.Length is > 0 and <= 99
            ? $"{id}{value.Length:00}{value}"
            : throw new ArgumentException($"Trường {id} của mã VietQR trống hoặc quá dài.");

    /// <summary>CRC-16/CCITT-FALSE.</summary>
    public static string Crc(string text)
    {
        int crc = 0xFFFF;
        foreach (byte b in Encoding.ASCII.GetBytes(text))
        {
            crc ^= b << 8;
            for (int i = 0; i < 8; i++) crc = ((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1) & 0xFFFF;
        }

        return crc.ToString("X4");
    }
}
