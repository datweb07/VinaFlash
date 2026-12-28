using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Pair;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Hai người một máy: một người tả tranh bằng tiếng Anh, người kia chọn đúng tranh, rồi đổi vai. Không cần mạng, không xếp hạng.</summary>
public sealed class PairPage : RoundPage
{
    // Người yếu hơn có câu mồi đủ chữ; người khá hơn chỉ được nhắc tả cái gì
    private readonly bool[] _help = [true, true];

    public PairPage() : base(AppStrings.HaiNguoi) => Safely.Run(async () =>
    {
        if (ShowClosed(LearnerFeatures.TwoPlayers)) return;
        await Service<ILearnerStore>().CountAsync(LearnerFeatures.TwoPlayers);
        Home();
    });

    private void Home()
    {
        Progress(0, 0);
        Show(Styled(AppStrings.HaiNguoiMoTa, "VfHeading"), Styled(AppStrings.HaiNguoiCachChoi, "VfBody"), Help(0), Help(1),
            new PrimaryButton { Text = AppStrings.BatDauChoi, IsShiny = true, Command = new Command(() => Hand(0, 0)) });
    }

    private View Help(int player)
    {
        string title = string.Format(AppStrings.CauMoiChoNguoiFormat, player + 1);
        var toggle = new VfToggleSwitch { Label = title, IsToggled = _help[player], VerticalOptions = LayoutOptions.Center };
        toggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == VfToggleSwitch.IsToggledProperty.PropertyName) _help[player] = toggle.IsToggled;
        };
        var row = new Grid { MinimumHeightRequest = 56, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = DesignTokens.Space12 };
        var label = Styled(title, "VfHeading");
        label.VerticalOptions = LayoutOptions.Center;
        row.Add(label);
        row.Add(toggle, 1);
        return row;
    }

    /// <summary>Màn chuyền máy, để người kia không nhìn thấy tranh.</summary>
    private void Hand(int round, int right)
    {
        Progress(round, PairGame.Rounds);
        if (round == PairGame.Rounds)
        {
            Safely.Run(() => FinishAsync(right));
            return;
        }

        int talker = round % 2;
        var (options, answer) = PairGame.Round(Random.Shared);
        Show(Centered(string.Format(AppStrings.DuaMayChoNguoiFormat, talker + 1), "VfTitle"), Centered(AppStrings.NguoiKiaDungNhin, "VfBody"),
            new PrimaryButton { Text = AppStrings.ToiSanSang, Command = new Command(() => Describe(options, answer, round, right)) });
    }

    private void Describe(IReadOnlyList<Scene> options, int answer, int round, int right)
    {
        int talker = round % 2;
        var views = new List<View> { Styled(AppStrings.TaTranhNay, "VfHeading"), new PairPicture(options[answer], 300) { HorizontalOptions = LayoutOptions.Center } };
        if (_help[talker])
        {
            foreach (var part in PairGame.Parts)
            {
                views.Add(new VerticalStackLayout { Children = { Styled(part.Say, "VfHeading"), Styled(string.Join(" / ", part.Values), "VfCaption") } });
            }
        }
        else
        {
            views.Add(Styled(string.Format(AppStrings.HayNoiVeFormat, string.Join(", ", PairGame.Parts.Select(p => p.Name))), "VfBody"));
        }

        views.Add(new PrimaryButton { Text = AppStrings.TaXongRoi, Command = new Command(() => Pick(options, answer, round, right)) });
        Show([.. views]);
    }

    private void Pick(IReadOnlyList<Scene> options, int answer, int round, int right)
    {
        var grid = new Grid { ColumnSpacing = DesignTokens.Space12, RowSpacing = DesignTokens.Space12, HorizontalOptions = LayoutOptions.Center, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Auto)], RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)] };
        bool done = false;
        for (int i = 0; i < options.Count; i++)
        {
            int picked = i;
            grid.Add(VfComponent.Touchable(new ContentView { Content = new PairPicture(options[i], 152, spoken: false) }, $"{i + 1}. {PairGame.Vietnamese(options[i])}", () =>
            {
                if (done) return;
                done = true;
                bool ok = picked == answer;
                Safely.Run(() => RevealAsync(options[answer], options[picked], ok, () => Hand(round + 1, right + (ok ? 1 : 0))));
            }), i % 2, i / 2);
        }

        Show(Styled(string.Format(AppStrings.NguoiChonTranhFormat, 2 - round % 2), "VfTitle"), Styled(AppStrings.CoTheHoiLai, "VfBody"), grid);
    }

    private Task RevealAsync(Scene target, Scene picked, bool right, Action next)
    {
        // Chọn nhầm thì chỉ ra đúng chi tiết khác nhau và câu tiếng Anh của nó
        int part = Enumerable.Range(0, PairGame.Parts.Count).FirstOrDefault(i => target[i] != picked[i]);
        string line = PairGame.English(PairGame.Parts[part], target[part]);
        Show(new PairPicture(target, 300) { HorizontalOptions = LayoutOptions.Center });
        return VerdictAsync(right, right ? AppStrings.HaiBanHieuNhau : line, string.Empty, next);
    }

    private async Task FinishAsync(int right)
    {
        await Service<ILearnerStore>().CountAsync(LearnerFeatures.TwoPlayers, finished: true);
        Sound.Play(SoundEffect.AllDone);
        Haptic.Play(HapticEffect.Milestone);
        Show(new FlashyView(130, FlashyMood.Cheer) { HorizontalOptions = LayoutOptions.Center }, Centered(string.Format(AppStrings.HieuNhauFormat, right, PairGame.Rounds), "VfTitle"),
            new PrimaryButton { Text = AppStrings.ChoiTiep, Command = new Command(Home) }, new OutlinedButton { Text = AppStrings.Xong, IsTextOnly = true, Command = new Command(() => Go("..")) });
    }
}
