using QRCoder;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

public sealed record InviteData(string Username, string Code);

/// <summary>Mã QR, mã kết bạn và liên kết mời.</summary>
public sealed class InvitePage : VfDataPage<InviteData>
{
    public InvitePage() : base("Mời bạn", back: true)
    {
    }

    protected override string CacheName => "invite";

    protected override async Task<Result<InviteData>> FetchAsync()
    {
        var profile = await Api.GetMyCharacterProfileAsync();
        return profile.IsSuccess && profile.Value is not null
            ? Result<InviteData>.Success(new InviteData(profile.Value.Username, profile.Value.FriendCode))
            : Result<InviteData>.Failure(profile.ErrorCode ?? "ERROR", profile.ErrorMessage ?? "Không lấy được mã kết bạn.");
    }

    protected override IReadOnlyList<Func<View>> Rows(InviteData data)
    {
        string link = $"{Service<ITokenStorageService>().GetApiBaseUrl().TrimEnd('/')}/invite/{Uri.EscapeDataString(data.Code)}";
        return
        [
            () => Qr(link),
            () => Centered(data.Code, "VfTitle"),
            () => Centered($"@{data.Username} · Quét bằng camera điện thoại để kết bạn", "VfCaption"),
            () => Action("CHIA SẺ LIÊN KẾT", () => Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = "Mời bạn học VinaFlash",
                Text = $"Học tiếng Anh cùng mình trên VinaFlash nhé! Mã kết bạn: {data.Code}\n{link}"
            })),
            () => Action("SAO CHÉP MÃ", async () =>
            {
                await Clipboard.Default.SetTextAsync(data.Code);
                await Dialogs.AlertAsync("Đã sao chép", "Gửi mã này cho bạn của bạn nhé.");
            }, ComponentTone.Neutral)
        ];
    }

    private static Label Centered(string text, string style)
    {
        var label = Styled(text, style);
        label.HorizontalTextAlignment = TextAlignment.Center;
        label.HorizontalOptions = LayoutOptions.Center;
        return label;
    }

    private static View Qr(string link)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M);
        byte[] png = new PngByteQRCode(data).GetGraphic(12);
        var image = new Image
        {
            Source = ImageSource.FromStream(() => new MemoryStream(png)),
            WidthRequest = 240,
            HeightRequest = 240,
            HorizontalOptions = LayoutOptions.Center
        };
        SemanticProperties.SetDescription(image, "Mã QR mời kết bạn");

        // Máy quét cần nền trắng cả khi đang ở chế độ tối
        return new Border
        {
            Content = image,
            BackgroundColor = Colors.White,
            StrokeThickness = 0,
            Padding = 8,
            HorizontalOptions = LayoutOptions.Center,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 20 }
        };
    }
}
