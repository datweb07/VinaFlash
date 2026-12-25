using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

public sealed record InviteData(string Username, string Code);

/// <summary>Mã QR, mã kết bạn và liên kết mời.</summary>
public sealed class InvitePage : VfDataPage<InviteData>
{
    public InvitePage() : base(AppStrings.MoiBan, back: true)
    {
    }

    protected override string CacheName => "invite";

    protected override PageShape Shape => PageShape.Invite;

    protected override async Task<Result<InviteData>> FetchAsync()
    {
        var profile = await Api.GetMyCharacterProfileAsync();
        return profile.IsSuccess && profile.Value is not null
            ? Result<InviteData>.Success(new InviteData(profile.Value.Username, profile.Value.FriendCode))
            : Result<InviteData>.Failure(profile.ErrorCode ?? "ERROR", profile.UserMessage(AppStrings.KhongLayDuocMaKetBan));
    }

    protected override IReadOnlyList<Func<View>> Rows(InviteData data)
    {
        string link = $"{Service<ITokenStorageService>().GetApiBaseUrl().TrimEnd('/')}/invite/{Uri.EscapeDataString(data.Code)}";
        return
        [
            () => QrImage.Card(link, AppStrings.MaQrMoiKetBan),
            () => Centered(data.Code, "VfTitle"),
            () => Centered(string.Format(AppStrings.QuetBangCameraDienThoaiDeFormat, data.Username), "VfCaption"),
            () => Action(AppStrings.ChiaSeLienKet, () => Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = AppStrings.MoiBanHocVinaflash,
                Text = string.Format(AppStrings.HocTiengAnhCungMinhTrenFormat, data.Code, link)
            })),
            () => Action(AppStrings.SaoChepMa, async () =>
            {
                await Clipboard.Default.SetTextAsync(data.Code);
                Toast($"{AppStrings.DaSaoChep}. {AppStrings.GuiMaNayChoBanCua}");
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
}
