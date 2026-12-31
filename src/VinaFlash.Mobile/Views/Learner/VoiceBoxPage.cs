using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Voice;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Learner;

namespace VinaFlash.Mobile.Views;

/// <summary>Hộp giọng nói: thu cùng một lời giới thiệu ở ngày đầu, ngày 30, ngày 90 rồi nghe cạnh nhau.</summary>
public sealed class VoiceBoxPage : RoundPage
{
    private readonly VoiceBoxStore _box = Service<VoiceBoxStore>();
    private CancellationTokenSource? _recording;
    // Bản vừa thu mà chưa bấm Giữ: rời trang là xóa
    private string? _unkept;
    private bool _left;

    public VoiceBoxPage() : base(AppStrings.HopGiongNoi) => Safely.Run(OpenAsync);

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        // Lúc này Shell vẫn báo đang ở trang này, nên phải tự nhớ là đã rời đi
        _left = OperatingSystem.IsWindows();
        _recording?.Cancel();
        if (VoiceBoxStore.Works) _box.StopPlaying();
        if (_left && _recording is null) DropUnkept();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _left = false;
    }

    private void DropUnkept()
    {
        if (_unkept is not { } file) return;
        _unkept = null;
        VoiceBoxStore.Discard(file);
    }

    private async Task OpenAsync()
    {
        if (!VoiceBoxStore.Works || ShowClosed(LearnerFeatures.VoiceBox)) return;
        if (OperatingSystem.IsWindows()) VoiceBoxStore.Sweep(await _box.ListAsync());
        await _box.CountAsync(finished: false);
        await HomeAsync();
    }

    private async Task HomeAsync()
    {
        Progress(0, 0);
        var clips = await _box.ListAsync();
        var views = new List<View>();
        if (clips.Count == 0)
        {
            views.Add(Styled(AppStrings.HopGiongNoiMoTa, "VfHeading"));
        }
        else
        {
            if (VoiceBox.DaysToNext(clips, _box.Today) is { } wait) views.Add(Styled(string.Format(AppStrings.ThuTiepSauFormat, wait), "VfBody"));
        }

        int? due = VoiceBox.Due(clips, _box.Today);
        foreach (int stop in VoiceBox.Slots) views.Add(Stop(stop, clips.FirstOrDefault(c => c.Slot == stop), stop == due));
        views.Add(Note(AppStrings.HopGiongNoiRiengTu));
        if (due is { } slot)
        {
            views.Add(new PrimaryButton { Text = AppStrings.ThuGiong, Command = new Command(() => { VoiceBoxStore.Declined = false; Ready(slot); }) });
            if (clips.Count == 0 && !VoiceBoxStore.Declined) views.Add(new OutlinedButton { Text = AppStrings.KhongCanDau, IsTextOnly = true, Command = new Command(() => { VoiceBoxStore.Declined = true; Go(".."); }) });
        }

        Show([.. views]);
    }

    private static string Name(int slot) => slot == 0 ? AppStrings.NgayDauTien : string.Format(AppStrings.NgayThuFormat, slot);

    /// <summary>Một mốc trên đường: đã thu thì có nút nghe, đang chờ thì sáng, chưa tới thì mờ.</summary>
    private View Stop(int slot, VoiceClip? clip, bool ready)
    {
        var row = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = DesignTokens.Space12 };
        row.Add(new Image { Source = clip is not null ? VfIcons.Done : ready ? VfIcons.Speaking : VfIcons.Locked, WidthRequest = 32, HeightRequest = 32, Opacity = clip is null && !ready ? 0.5 : 1, VerticalOptions = LayoutOptions.Center });
        row.Add(clip is not null ? Card(clip) : new SurfaceCard
        {
            Opacity = ready ? 1 : 0.6,
            Content = new VerticalStackLayout { Spacing = DesignTokens.Space4, Children = { Styled(Name(slot), "VfHeading"), Styled(ready ? AppStrings.SanSangThu : string.Format(AppStrings.MoSauNgayFormat, slot), "VfCaption") } }
        }, 1);
        return row;
    }

    private static View Note(string text)
    {
        var row = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = DesignTokens.Space12 };
        row.Add(new Image { Source = VfIcons.Privacy, WidthRequest = 20, HeightRequest = 20, VerticalOptions = LayoutOptions.Start });
        row.Add(Styled(text, "VfCaption"), 1);
        return row;
    }

    private View Card(VoiceClip clip)
    {
        var tools = new HorizontalStackLayout
        {
            Spacing = DesignTokens.Space8,
            Children =
            {
                new OutlinedButton { Text = AppStrings.Nghe, IsCompact = true, Tone = ComponentTone.Accent, Command = new Command(() => _box.Play(clip.File)) },
                new OutlinedButton { Text = AppStrings.LuuRaNgoai, IsCompact = true, Command = Safely.Command(() => SaveOutsideAsync(clip)) },
                new OutlinedButton { Text = AppStrings.XoaHan, IsCompact = true, Tone = ComponentTone.Error, Command = Safely.Command(() => RemoveAsync(clip)) }
            }
        };
        return new SurfaceCard { Content = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { Styled(Name(clip.Slot), "VfTitle"), Styled(clip.Date.ToString("d/M/yyyy"), "VfCaption"), tools } } };
    }

    private static async Task SaveOutsideAsync(VoiceClip clip)
    {
#if WINDOWS
        // Bảng chia sẻ của Windows không có chỗ nào để lưu thành tệp
        var window = (Microsoft.UI.Xaml.Window)AppShell.Main.Window.Handler!.PlatformView!;
        var picker = new Microsoft.Windows.Storage.Pickers.FileSavePicker(window.AppWindow.Id)
        {
            SuggestedFileName = $"VinaFlash {clip.Date:yyyy-MM-dd}",
            DefaultFileExtension = ".wav"
        };
        picker.FileTypeChoices.Add("WAV", [".wav"]);
        if (await picker.PickSaveFileAsync() is not { } chosen) return;
        File.Copy(VoiceBoxStore.PathOf(clip), chosen.Path, overwrite: true);
        Toast(string.Format(AppStrings.DaLuuTepFormat, Path.GetFileName(chosen.Path)));
#else
        await Share.Default.RequestAsync(new ShareFileRequest { Title = Name(clip.Slot), File = new ShareFile(VoiceBoxStore.PathOf(clip)) });
#endif
    }

    private async Task RemoveAsync(VoiceClip clip)
    {
        if (!await Service<IVfDialogService>().ConfirmAsync(AppStrings.XoaBanThuHoi, AppStrings.XoaBanThuMoTa, AppStrings.XoaHan, AppStrings.Cancel, isDanger: true)) return;
        await _box.RemoveAsync(clip);
        await HomeAsync();
    }

    private void Ready(int slot) =>
        Show(Styled(AppStrings.DocMayCauNay, "VfHeading"), new SurfaceCard { Content = Styled(VoiceBox.Script, "VfTitle") }, Styled(AppStrings.TuDienPhanTrong, "VfBody"),
            new PrimaryButton { Text = AppStrings.BatDauThu, Command = Safely.Command(() => RecordAsync(slot)) });

    private async Task RecordAsync(int slot)
    {
        string file = $"{slot}-{Guid.NewGuid():N}.wav";
        if (!await _box.StartAsync(file))
        {
            Toast(_box.Problem ?? AppStrings.KhongTheKhoiDongGhiAm, ToastTone.Error);
            return;
        }

        _unkept = file;
        var stop = _recording = new CancellationTokenSource();
        bool leaving = false;
        var left = Centered(string.Format(AppStrings.ConGiayFormat, VoiceBox.Seconds), "VfHeading");
        Show(new SurfaceCard { Content = Styled(VoiceBox.Script, "VfTitle") }, left, new PrimaryButton { Text = AppStrings.DungThu, Command = new Command(stop.Cancel) });
        try
        {
            for (int s = VoiceBox.Seconds; s > 0; s--)
            {
                left.Text = string.Format(AppStrings.ConGiayFormat, s);
                Progress(VoiceBox.Seconds - s, VoiceBox.Seconds);
                await Task.Delay(1000, stop.Token);
            }
        }
        catch (OperationCanceledException)
        {
            leaving = _left || AppShell.Main.CurrentPage != this;
        }

        _recording = null;
        await _box.StopAsync();
        if (leaving)
        {
            DropUnkept(); // rời trang giữa chừng thì không giữ bản thu dở
            return;
        }

        Progress(0, 0);
        Show(Styled(AppStrings.NgheLaiXem, "VfTitle"), new OutlinedButton { Text = AppStrings.Nghe, Tone = ComponentTone.Accent, Command = new Command(() => _box.Play(file)) },
            new PrimaryButton
            {
                Text = AppStrings.GiuBanNay,
                Command = Safely.Command(async () =>
                {
                    _unkept = null;
                    await _box.KeepAsync(slot, file);
                    await _box.CountAsync(finished: true);
                    await HomeAsync();
                })
            },
            new OutlinedButton { Text = AppStrings.ThuGiongLai, IsTextOnly = true, Command = new Command(() => { _box.StopPlaying(); VoiceBoxStore.Discard(file); Ready(slot); }) });
    }
}
