using VinaFlash.Application.Characters;
using VinaFlash.Application.Common;
using VinaFlash.Application.Payments;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Payments;
using VinaFlash.Mobile.Services.Plans;

namespace VinaFlash.Mobile.Views;

/// <summary>
/// Giới thiệu Pro và Max. Giá tháng đi kèm tổng phải trả, không đếm ngược, không giảm giá giả,
/// nói rõ bản miễn phí vẫn có gì. Máy chủ chưa bán thì chỉ nói mọi thứ đang miễn phí.
/// </summary>
public sealed class PlansPage : VfDataPage<PlanCatalogDto>
{
    private readonly Dictionary<Guid, string> _keys = [];
    private bool _busy;

    public PlansPage() : base(AppStrings.GoiHoc, back: true)
    {
    }

    protected override (string Title, string Text, IEnumerable<View> Peek, FlashyMood Mood) Guest => (AppStrings.GoiHoc, AppStrings.DangNhapXemGoi, GuestPeek.Shop(), FlashyMood.Wave);

    protected override string CacheName => "plans";

    protected override PageShape Shape => PageShape.Payment;

    protected override async Task<Result<PlanCatalogDto>> FetchAsync()
    {
        var result = await Api.GetPlansAsync();
        if (result.Value is { } catalog) Service<PlanStore>().Hear(catalog);
        return result;
    }

    protected override IReadOnlyList<Func<View>> Rows(PlanCatalogDto data)
    {
        var rows = new List<Func<View>>();
        if (data.Mine is { Tier: not PlanTier.Free, EndsAtUtc: { } end })
        {
            rows.Add(() => Note(string.Format(AppStrings.GoiDangDungFormat, NameOf(data.Mine.Tier), end.ToLocalTime().ToString("dd/MM/yyyy")), AppStrings.KhongTuDongTruTien, FlashyMood.Cheer));
        }

        if (data.AgeRestricted)
        {
            rows.Add(() => Note(AppStrings.NhoPhuHuynh, AppStrings.NhoPhuHuynhMoTa, FlashyMood.Wave));
            return rows;
        }

        if (!data.Enabled || data.Products.Count == 0)
        {
            if (rows.Count == 0) rows.Add(() => Note(AppStrings.GoiChuaBan, AppStrings.GoiChuaBanMoTa, FlashyMood.Cheer));
            return rows;
        }

        rows.Add(Hero);
        if (data.TrialAvailable) rows.Add(() => Card(Action(AppStrings.DungThuPro, TryAsync), Styled(string.Format(AppStrings.DungThuMoTaFormat, data.TrialDays), "VfCaption")));
        foreach (var tier in data.Products.GroupBy(p => p.Tier).OrderBy(g => g.Key))
        {
            rows.Add(() => TierCard(tier.Key, [.. tier.OrderBy(p => p.DurationDays)], data));
        }

        bool sellsMax = data.Products.Any(p => p.Tier == PlanTier.Max);
        rows.Add(() => Compare(data, sellsMax));
        rows.Add(() => Card(
            Styled(AppStrings.HoiDap, "VfHeading"),
            Question(AppStrings.HdTuDong, AppStrings.HdTuDongTraLoi),
            Question(AppStrings.HdHetHan, AppStrings.HdHetHanTraLoi),
            Question(AppStrings.HdHoanTien, AppStrings.HdHoanTienTraLoi)));
        rows.Add(() => Action(AppStrings.LichSuNap, () => Shell.Current.GoToAsync("topup-history"), ComponentTone.Neutral));
        return rows;
    }

    private static string NameOf(PlanTier tier) => tier == PlanTier.Max ? "Max" : "Pro";

    /// <summary>Bìa: ba bạn đồng hành đứng cùng Flashy và chiếc bình không cạn, trên nền trời sáng.</summary>
    private static View Hero()
    {
        var jar = new GraphicsView { Drawable = new JarArt { IsUnlimited = true }, WidthRequest = 84, HeightRequest = 84, VerticalOptions = LayoutOptions.End };
        var friends = new HorizontalStackLayout { Spacing = -6, HorizontalOptions = LayoutOptions.Center };
        var cast = Cast.All.Select(m => new CastView(m, 104) { VerticalOptions = LayoutOptions.End }).ToList();
        friends.Add(cast[0]);
        friends.Add(cast[1]);
        friends.Add(jar);
        friends.Add(cast[2]);
        var title = Styled(AppStrings.GoiLoiMo, "VfTitle");
        var text = Styled(AppStrings.GoiLoiMoMoTa, "VfBody");
        foreach (var label in new[] { title, text })
        {
            label.HorizontalTextAlignment = TextAlignment.Center;
            label.TextColor = ThemeTokenHelper.Get("OnGold");
        }

        var face = new Border
        {
            StrokeThickness = 0, Padding = new Thickness(DesignTokens.Space16, DesignTokens.Space24),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusOverlay },
            Background = new LinearGradientBrush(
                [new(ThemeTokenHelper.Get("SecondaryLight"), 0f), new(ThemeTokenHelper.Get("GoldLight"), 0.62f), new(ThemeTokenHelper.Get("WarningLight"), 1f)],
                new Point(0, 0), new Point(1, 1)),
            Content = new VerticalStackLayout { Spacing = DesignTokens.Space12, Children = { friends, title, text } }
        };
        face.Loaded += (_, _) => Safely.Run(async () =>
        {
            foreach (var member in cast)
            {
                _ = member.ReactAsync(CastMood.Happy, 1800);
                await Motion.Delay(160);
            }
        });
        return face;
    }

    private View TierCard(PlanTier tier, IReadOnlyList<PlanProductDto> products, PlanCatalogDto data)
    {
        var views = new List<View>
        {
            Styled(NameOf(tier), "VfTitle"),
            Styled(tier == PlanTier.Max
                ? $"{AppStrings.QlAiGiaiThich}. {AppStrings.QlAiTroChuyen}: {string.Format(AppStrings.QlLuotNgayFormat, data.AiTurnsPerDay)}."
                : $"{AppStrings.QlNangLuong}: {AppStrings.QlKhongGioiHan.ToLowerInvariant()}. {AppStrings.QlLoiTheoChuDe}. {AppStrings.QlNoiChuoi}.", "VfBody")
        };
        foreach (var product in products)
        {
            views.Add(Column(
                Styled(product.Name, "VfHeading"),
                Styled(product.DurationDays > 31
                    ? $"{string.Format(AppStrings.TongTraFormat, Vnd.Format(product.PriceVnd), product.DurationDays)}, {string.Format(AppStrings.MoiThangFormat, Vnd.Format(product.PerMonthVnd))}"
                    : string.Format(AppStrings.TongTraFormat, Vnd.Format(product.PriceVnd), product.DurationDays), "VfCaption")));
            views.Add(Action(string.Format(AppStrings.MuaFormat, Vnd.Format(product.PriceVnd)), () => BuyAsync(product, data.Mine.Tier),
                tier == PlanTier.Max ? ComponentTone.Warning : ComponentTone.Accent));
        }

        views.Add(Styled(AppStrings.KhongTuDongTruTien, "VfCaption"));
        return Card([.. views]);
    }

    private static View Compare(PlanCatalogDto data, bool sellsMax)
    {
        var grid = new Grid { RowSpacing = DesignTokens.Space12, ColumnSpacing = DesignTokens.Space8, ColumnDefinitions = [new(new GridLength(1.5, GridUnitType.Star)), new(GridLength.Star), new(GridLength.Star)] };
        if (sellsMax) grid.ColumnDefinitions.Add(new(GridLength.Star));
        AddRow("VfLabel", string.Empty, AppStrings.MienPhi, "Pro", "Max");
        AddRow("VfCaption", AppStrings.QlMoiBaiHoc, AppStrings.QlCo, AppStrings.QlCo, AppStrings.QlCo);
        AddRow("VfCaption", AppStrings.QlNangLuong, AppStrings.QlCoDay, AppStrings.QlKhongGioiHan, AppStrings.QlKhongGioiHan);
        AddRow("VfCaption", AppStrings.QlLoiTheoChuDe, AppStrings.QlKhong, AppStrings.QlCo, AppStrings.QlCo);
        AddRow("VfCaption", AppStrings.QlNoiChuoi, AppStrings.QlKhong, AppStrings.QlCo, AppStrings.QlCo);
        AddRow("VfCaption", AppStrings.QlAoFlashy, AppStrings.QlKhong, AppStrings.QlCo, AppStrings.QlCo);
        if (sellsMax)
        {
            AddRow("VfCaption", AppStrings.QlAiGiaiThich, AppStrings.QlKhong, AppStrings.QlKhong, AppStrings.QlCo);
            AddRow("VfCaption", AppStrings.QlAiTroChuyen, AppStrings.QlKhong, AppStrings.QlKhong, string.Format(AppStrings.QlLuotNgayFormat, data.AiTurnsPerDay));
        }

        return Card(Styled(AppStrings.SoSanhGoi, "VfHeading"), grid);

        void AddRow(string style, params string[] cells)
        {
            int row = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new(GridLength.Auto));
            for (int i = 0; i < grid.ColumnDefinitions.Count; i++)
            {
                var label = Styled(cells[i], style);
                if (i > 0) label.HorizontalTextAlignment = TextAlignment.Center;
                grid.Add(label, i, row);
            }
        }
    }

    private static View Question(string question, string answer) => Column(Styled(question, "VfLabel"), Styled(answer, "VfCaption"));

    private async Task TryAsync()
    {
        var trial = await Api.StartPlanTrialAsync();
        if (trial.Value is not { } mine)
        {
            await Dialogs.AlertAsync(AppStrings.ChuaMoDuocDungThu, trial.UserMessage(AppStrings.BanThuLaiSau));
            return;
        }

        Service<PlanStore>().Hear(mine);
        Cheer(SoundEffect.EnergyFill);
        Toast(AppStrings.DungThuXong);
        await Service<VinaFlash.Application.Energy.IEnergyClient>().RefreshAsync();
        await ReloadAsync();
    }

    private async Task BuyAsync(PlanProductDto product, PlanTier current)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            // Nâng từ Pro lên Max: nói rõ số ngày đổi được trước khi có đơn nào
            if (product.Tier == PlanTier.Max && current == PlanTier.Pro)
            {
                var quote = await Api.GetPlanQuoteAsync(product.Id);
                if (quote.Value is not { } q)
                {
                    await Dialogs.AlertAsync(AppStrings.ChuaTaoDuocDon, quote.UserMessage(AppStrings.BanThuLaiSau));
                    return;
                }

                if (q.ConvertedFromDays > 0 && !await Dialogs.ConfirmAsync(AppStrings.NangCapHoi,
                        string.Format(AppStrings.NangCapMoTaFormat, q.ConvertedFromDays, q.ConvertedToDays, q.EndsAtUtc.ToLocalTime().ToString("dd/MM/yyyy")),
                        AppStrings.NangCap, AppStrings.Later)) return;
            }

            await OrderFlow.CreateAsync(Api, Dialogs, product.Id, _keys);
        }
        finally
        {
            _busy = false;
        }
    }
}
