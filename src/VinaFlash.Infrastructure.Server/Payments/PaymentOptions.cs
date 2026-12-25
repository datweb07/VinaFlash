namespace VinaFlash.Infrastructure.Server.Payments;

/// <summary>Cấu hình nạp tiền, đọc từ biến môi trường Payment__* và Sepay__*. Xem docs/HUONG_DAN_THANH_TOAN.md.</summary>
public sealed class PaymentOptions
{
    public const string SectionName = "Payment";

    public bool Enabled { get; set; }

    /// <summary>Mã BIN 6 số của ngân hàng, ví dụ 970422.</summary>
    public string BankBin { get; set; } = "";

    /// <summary>Mã ngắn dùng cho liên kết mở app ngân hàng, ví dụ mb.</summary>
    public string BankCode { get; set; } = "";
    public string BankName { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string AccountName { get; set; } = "";

    /// <summary>Chữ bắt buộc đứng trước mã đơn ở vài ngân hàng, ví dụ SEVQR của VietinBank cá nhân.</summary>
    public string ContentPrefix { get; set; } = "";
    public string SupportContact { get; set; } = "";
    public SepayOptions Sepay { get; set; } = new();

    /// <summary>Tên các biến còn thiếu hoặc sai để nhận được tiền. Không bao giờ kèm giá trị.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (BankBin.Trim() is not { Length: 6 } bin || !bin.All(char.IsAsciiDigit)) problems.Add("Payment__BankBin phải là 6 chữ số");
        if (string.IsNullOrWhiteSpace(BankCode)) problems.Add("Payment__BankCode chưa đặt");
        if (string.IsNullOrWhiteSpace(BankName)) problems.Add("Payment__BankName chưa đặt");
        if (AccountNumber.Trim() is not { Length: > 0 and <= 19 } account || !account.All(char.IsAsciiLetterOrDigit)) problems.Add("Payment__AccountNumber phải gồm 1 đến 19 chữ hoặc số, không có dấu cách");
        if (string.IsNullOrWhiteSpace(AccountName)) problems.Add("Payment__AccountName chưa đặt");
        if (Sepay.WebhookSecret.Length < 16) problems.Add("Sepay__WebhookSecret chưa đặt hoặc ngắn hơn 16 ký tự");
        return problems;
    }

    public bool CanSell => Enabled && Problems().Count == 0;

    public string TransferContent(string code) => string.IsNullOrWhiteSpace(ContentPrefix) ? code : $"{ContentPrefix.Trim()} {code}";
}

public sealed class SepayOptions
{
    public const string SectionName = "Sepay";
    public string WebhookSecret { get; set; } = "";
    public string ApiToken { get; set; } = "";
    /// <summary>Bỏ trống thì dùng địa chỉ thật; Sepay__ApiUrl chỉ để trỏ sang môi trường thử.</summary>
    public string ApiUrl { get; set => field = string.IsNullOrWhiteSpace(value) ? field : value.Trim(); } = "https://userapi.sepay.vn/v2";
}
