using Microsoft.Maui.Layouts;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.CanDo;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Sổ làm được: những việc cụ thể đã làm được, trong app và ngoài đời. Người học tự ghi, không đổi lấy phần thưởng.</summary>
public sealed class CanDoPage : RoundPage
{
    private readonly CanDoService _book = Service<CanDoService>();
    private bool _counted;

    public CanDoPage() : base(AppStrings.SoLamDuoc) => Safely.Run(LoadAsync);

    private async Task LoadAsync()
    {
        if (ShowClosed(LearnerFeatures.CanDo)) return;
        if (!_counted) await Service<ILearnerStore>().CountAsync(LearnerFeatures.CanDo);
        _counted = true;
        Progress(0, 0);
        var rows = await _book.ListAsync();
        int real = await _book.RealUsesAsync();
        int can = rows.Count(r => r.Level >= CanDoLevel.InApp);
        var summary = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space12,
            Children =
            {
                Styled(string.Format(AppStrings.SoLamDuocMoTaFormat, can, real), "VfHeading"),
                new VfProgressBar { Progress = rows.Count == 0 ? 0 : (double)can / rows.Count, Tone = ComponentTone.Success },
                Styled($"{can} / {rows.Count}", "VfCaption")
            }
        };
        var views = new List<View> { new SurfaceCard { Content = summary } };
        if (real > 0) summary.Add(new OutlinedButton { Text = AppStrings.KhoeAnh, Tone = ComponentTone.Accent, Command = Safely.Command(() => StreakShareCard.ShareUsesAsync(real)) });
        foreach (var level in new[] { CanDoLevel.InLife, CanDoLevel.InApp, CanDoLevel.Learned, CanDoLevel.None })
        {
            var group = rows.Where(r => r.Level == level).ToList();
            if (group.Count == 0) continue;
            views.Add(new SectionHeader { Title = Name(level) });
            var list = new VerticalStackLayout();
            foreach (var row in group)
            {
                if (list.Count > 0) list.Add(new BoxView { HeightRequest = 2, Color = ThemeTokenHelper.Themed("Border") });
                list.Add(Card(row));
            }

            views.Add(new SurfaceCard { CardPadding = new Thickness(DesignTokens.Space12, 0), Content = list });
        }

        Show([.. views]);
    }

    private static string Name(CanDoLevel level) => level switch
    {
        CanDoLevel.InLife => AppStrings.DaDungNgoaiDoi, CanDoLevel.InApp => AppStrings.LamDuocTrongApp, CanDoLevel.Learned => AppStrings.MucDaHoc, _ => AppStrings.ChuaHocToi
    };

    private static string Icon(CanDoLevel level) => level switch
    {
        CanDoLevel.InLife => VfIcons.RealUse, CanDoLevel.InApp => VfIcons.Done, CanDoLevel.Learned => VfIcons.Guide, _ => VfIcons.CanDo
    };

    private View Card(CanDoRow row)
    {
        string state = row.Uses > 0 ? string.Format(AppStrings.DaDungLanFormat, row.Uses) : row.Item.Example;
        var line = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = DesignTokens.Space12, Padding = new Thickness(0, DesignTokens.Space12) };
        line.Add(new Image { Source = Icon(row.Level), WidthRequest = 28, HeightRequest = 28, Opacity = row.Level == CanDoLevel.None ? 0.4 : 1, VerticalOptions = LayoutOptions.Center });
        line.Add(new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { Styled(row.Item.Title, "VfHeading"), Styled(state, "VfCaption") } }, 1);
        line.Add(new Image { Source = VfIcons.Open, WidthRequest = 18, HeightRequest = 18, VerticalOptions = LayoutOptions.Center }, 2);
        return VfComponent.Touchable(line, $"{row.Item.Title}. {Name(row.Level)}. {state}", () => Safely.Run(() => OpenAsync(row)));
    }

    private async Task OpenAsync(CanDoRow row)
    {
        var overlay = Service<IVfOverlayService>();
        bool test = false;
        var stack = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space12,
            Children =
            {
                Styled(row.Item.Example, "VfTitle"), SpeakButton(row.Item.Example),
                new PrimaryButton
                {
                    Text = AppStrings.ToiDaDung,
                    Command = Safely.Command(async () =>
                    {
                        await _book.UsedAsync(row.Item.Id);
                        await overlay.CloseSheetAsync();
                        Toast(AppStrings.GhiMotLan);
                    })
                },
                new OutlinedButton
                {
                    Text = AppStrings.ThuTrongApp, Tone = ComponentTone.Accent,
                    Command = Safely.Command(async () =>
                    {
                        test = true;
                        await overlay.CloseSheetAsync();
                    })
                }
            }
        };
        if (row.Uses > 0)
        {
            stack.Add(new OutlinedButton
            {
                Text = AppStrings.GoLanGhi, IsTextOnly = true,
                Command = Safely.Command(async () =>
                {
                    await _book.UndoUseAsync(row.Item.Id);
                    await overlay.CloseSheetAsync();
                })
            });
        }

        await overlay.SheetAsync(row.Item.Title, null, stack);
        if (test) Pick(row.Item);
        else
        {
            SyncSoon();
            await LoadAsync();
        }
    }

    // ----- Thử trong app: chọn đúng câu rồi tự xếp lại câu đó -----

    private void Pick(CanDoItem item)
    {
        Progress(0, 2);
        var (options, answer) = CanDoList.Question(item, Random.Shared.Next());
        Show(Styled(item.Title, "VfTitle"), Styled(AppStrings.BanNoiCauNao, "VfHeading"), Choices(options, answer, async right =>
        {
            Safely.Run(() => Speech.SpeakAsync(item.Example));
            await VerdictAsync(right, right ? string.Empty : item.Example, string.Empty, () => Build(item, right));
        }));
    }

    private void Build(CanDoItem item, bool picked)
    {
        Progress(1, 2);
        string[] words = item.Example.Split(' ');
        var order = Enumerable.Range(0, words.Length).OrderBy(_ => Random.Shared.Next()).ToList();
        var chosen = new List<int>();
        var line = Styled(" ", "VfTitle");
        var bank = new FlexLayout { Wrap = FlexWrap.Wrap };
        foreach (int i in order)
        {
            OutlinedButton tile = null!;
            tile = new OutlinedButton
            {
                Text = words[i], IsContent = true, IsCompact = true, Margin = new Thickness(0, 0, DesignTokens.Space8, DesignTokens.Space8),
                Command = Safely.Command(async () =>
                {
                    if (chosen.Contains(i)) return;
                    chosen.Add(i);
                    tile.IsEnabled = false;
                    Sound.Play(SoundEffect.WordSnap);
                    line.Text = string.Join(' ', chosen.Select(c => words[c]));
                    if (chosen.Count < words.Length) return;
                    bool right = line.Text == item.Example;
                    await VerdictAsync(right, right ? string.Empty : item.Example, string.Empty, () => Safely.Run(() => DoneAsync(item, picked, right)));
                })
            };
            bank.Add(tile);
        }

        Show(Styled(item.Title, "VfTitle"), Styled(AppStrings.XepLaiCau, "VfHeading"), new SurfaceCard { MinimumHeightRequest = 72, Content = line }, bank);
        if (words.Length == 1) Safely.Run(() => DoneAsync(item, picked, true));
    }

    private async Task DoneAsync(CanDoItem item, bool picked, bool built)
    {
        if (!picked || !built)
        {
            // Chưa chắc thì xem lại câu rồi thử lại, không chê
            await LoadAsync();
            return;
        }

        await _book.DidInAppAsync(item.Id);
        SyncSoon();
        Sound.Play(SoundEffect.AllDone);
        Haptic.Play(HapticEffect.Milestone);
        Progress(2, 2);
        Show(new FlashyView(150, FlashyMood.Cheer) { HorizontalOptions = LayoutOptions.Center }, Centered(AppStrings.LamDuocRoi, "VfTitle"), Centered(item.Title, "VfHeading"),
            Centered(AppStrings.LamDuocRoiMoTa, "VfBody"), new PrimaryButton { Text = AppStrings.Xong, Command = Safely.Command(LoadAsync) });
    }
}
