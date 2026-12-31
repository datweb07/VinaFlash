using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Events;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Một việc sắp tới: học câu của hôm nay, tổng dượt, mở Phao, rồi hỏi thăm sau khi xong.</summary>
public sealed class EventPage : RoundPage, IQueryAttributable
{
    private readonly EventService _events = Service<EventService>();
    private string _id = string.Empty;
    private PlannedEvent _event = new();
    private Situation _situation = Situations.All[0];
    private bool _busy;

    public EventPage() : base(AppStrings.ChuyenThat)
    {
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (_id.Length > 0 || !query.TryGetValue("id", out object? id)) return;
        _id = id?.ToString() ?? string.Empty;
        Safely.Run(OpenAsync);
    }

    private async Task OpenAsync()
    {
        if (ShowClosed(LearnerFeatures.RealEvent)) return;
        if (await _events.FindAsync(_id) is not { } found || Situations.Find(found.Situation) is not { } situation)
        {
            Go("..");
            return;
        }

        (_event, _situation) = (found, situation);
        Rename(situation.Title);
        await Service<ILearnerStore>().CountAsync(LearnerFeatures.RealEvent);
        Home();
    }

    private void Home()
    {
        _busy = false;
        Progress(0, 0);
        int left = EventPlanner.DaysLeft(_event, _events.Today);
        var step = EventPlanner.StepOf(_event, _situation, _events.Today);
        if (step == EventStep.Ask)
        {
            AskHow();
            return;
        }

        var today = EventPlanner.Today(_event, _situation, _events.Today);
        var views = new List<View>
        {
            Styled(EventsPage.Left(left), "VfDisplay"),
            Styled(string.Format(AppStrings.CauDaHocFormat, _situation.Lines.Count(l => _event.Learned.Contains(l.Id)), _situation.Lines.Count), "VfBody"),
            new VfProgressBar { Progress = (double)_event.Learned.Count / _situation.Lines.Count, Tone = ComponentTone.Accent }
        };
        if (_situation.Note.Length > 0) views.Add(Styled(_situation.Note, "VfCaption"));
        switch (step)
        {
            case EventStep.Learn:
                views.Add(new PrimaryButton { Text = string.Format(AppStrings.HocCauFormat, today.Count), IsShiny = true, Command = new Command(() => Learn(today, 0)) });
                break;
            case EventStep.DoneToday:
                views.Add(Styled(AppStrings.HomNayDuRoi, "VfHeading"));
                views.Add(Styled(AppStrings.HomNayDuRoiMoTa, "VfBody"));
                views.Add(new OutlinedButton { Text = AppStrings.HocTruoc, Tone = ComponentTone.Accent, Command = new Command(() => Learn(today, 0)) });
                break;
            case EventStep.Rehearse:
                views.Add(Styled(AppStrings.TongDuotMoTa, "VfBody"));
                views.Add(new PrimaryButton { Text = AppStrings.TongDuot, IsShiny = true, Command = new Command(StartRehearsal) });
                break;
            case EventStep.Ready:
                views.Add(Styled(AppStrings.SanSangRoi, "VfHeading"));
                views.Add(Styled(AppStrings.SanSangRoiMoTa, "VfBody"));
                views.Add(new OutlinedButton { Text = AppStrings.DuotLai, Tone = ComponentTone.Accent, Command = new Command(StartRehearsal) });
                break;
        }

        if (step != EventStep.Closed) views.Add(new OutlinedButton { Text = AppStrings.MoPhao, IconSource = VfIcons.Rescue, Tone = ComponentTone.Accent, Command = new Command(() => Go($"phao?id={_id}")) });
        if (step != EventStep.Closed && ThisDevice.CanRemind && left > 0) views.Add(Remind());

        views.Add(new SectionHeader { Title = AppStrings.CauCuaBan });
        foreach (var line in _situation.Lines) views.Add(Line(line.English, line.Vietnamese));
        foreach (var line in _event.Own) views.Add(Line(line.English, line.Vietnamese));
        views.Add(new OutlinedButton { Text = AppStrings.ThemCauRieng, IsTextOnly = true, Command = Safely.Command(AddOwnAsync) });
        views.Add(new OutlinedButton { Text = AppStrings.XoaViecNay, IsTextOnly = true, Tone = ComponentTone.Error, Command = Safely.Command(RemoveAsync) });
        Show([.. views]);
    }

    private View Line(string english, string vietnamese)
    {
        var text = new VerticalStackLayout { Padding = new Thickness(0, DesignTokens.Space8), Children = { Styled(english, "VfHeading"), Styled(vietnamese, "VfCaption") } };
        return VfComponent.Touchable(text, $"{english} {vietnamese}", () => Safely.Run(() => Speech.SpeakAsync(english)));
    }

    private View Remind()
    {
        var toggle = new VfToggleSwitch { Label = AppStrings.NhacTruocMotHom, IsToggled = MyEvents.Reminds, VerticalOptions = LayoutOptions.Center };
        toggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != VfToggleSwitch.IsToggledProperty.PropertyName) return;
            Safely.Run(async () =>
            {
                bool on = toggle.IsToggled && await NotificationPermission.AskAsync();
                if (toggle.IsToggled != on) toggle.IsToggled = on;
                await MyEvents.RemindAsync(on, _events);
            });
        };
        var row = new Grid { MinimumHeightRequest = 56, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = DesignTokens.Space12 };
        var label = Styled(AppStrings.NhacTruocMotHom, "VfHeading");
        label.VerticalOptions = LayoutOptions.Center;
        row.Add(label);
        row.Add(toggle, 1);
        return row;
    }

    // ----- Học câu của hôm nay: nghe, đọc theo, rồi nhớ lại -----

    private void Learn(IReadOnlyList<EventLine> lines, int at)
    {
        int steps = lines.Count * 2;
        Progress(at, steps);
        if (at >= steps)
        {
            Safely.Run(async () =>
            {
                _event = await _events.LearnedAsync(_id, _event, lines);
                SyncSoon();
                Sound.Play(SoundEffect.AllDone);
                Home();
            });
            return;
        }

        if (at < lines.Count)
        {
            var line = lines[at];
            Show(Styled(line.When, "VfBody"), new SurfaceCard { Content = new VerticalStackLayout { Spacing = DesignTokens.Space12, Children = { Styled(line.English, "VfTitle"), Styled(line.Vietnamese, "VfBody"), SpeakButton(line.English) } } },
                Styled(AppStrings.NgheVaNhacLai, "VfCaption"), new PrimaryButton { Text = AppStrings.Continue, Command = new Command(() => Learn(lines, at + 1)) });
            Safely.Run(() => Speech.SpeakAsync(line.English));
            return;
        }

        Ask(EventPlanner.Recall(lines[at - lines.Count], _situation, Random.Shared), _ => Learn(lines, at + 1));
    }

    private void Ask(EventQuestion question, Action<bool> next)
    {
        var views = new List<View>();
        if (question.Heard is { } heard)
        {
            views.Add(Styled(AppStrings.NguoiTaNoi, "VfCaption"));
            views.Add(new SurfaceCard { Content = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { Styled(heard, "VfTitle"), Styled(question.Prompt, "VfCaption"), SpeakButton(heard) } } });
            views.Add(Styled(AppStrings.BanDapThe, "VfHeading"));
            Safely.Run(() => Speech.SpeakAsync(heard));
        }
        else
        {
            views.Add(Styled(question.Prompt, "VfTitle"));
            views.Add(Styled(AppStrings.LucNayBanNoi, "VfHeading"));
        }

        string right = question.Options[question.Answer];
        views.Add(Choices(question.Options, question.Answer, async ok =>
        {
            Safely.Run(() => Speech.SpeakAsync(right));
            await VerdictAsync(ok, right, question.Explain, () => next(ok));
        }));
        Show([.. views]);
    }

    // ----- Tổng dượt -----

    private void StartRehearsal()
    {
        if (_busy) return;
        _busy = true;
        Rehearse(EventPlanner.Rehearsal(_situation, Random.Shared.Next()), 0, 0);
    }

    private void Rehearse(IReadOnlyList<EventQuestion> questions, int at, int right)
    {
        Progress(at, questions.Count);
        if (at < questions.Count)
        {
            Ask(questions[at], ok => Rehearse(questions, at + 1, right + (ok ? 1 : 0)));
            return;
        }

        Safely.Run(async () =>
        {
            _event = _event with { Rehearsed = true };
            await _events.SaveAsync(_id, _event);
            await Service<ILearnerStore>().CountAsync(LearnerFeatures.RealEvent, finished: true);
            SyncSoon();
            Sound.Play(SoundEffect.AllDone);
            Haptic.Play(HapticEffect.Milestone);
            Show(new FlashyView(150, FlashyMood.Cheer) { HorizontalOptions = LayoutOptions.Center }, Centered(AppStrings.TongDuotXong, "VfTitle"),
                Centered(string.Format(AppStrings.TongDuotDungFormat, right, questions.Count), "VfBody"), Centered(AppStrings.SanSangRoiMoTa, "VfBody"),
                new PrimaryButton { Text = AppStrings.Xong, Command = new Command(Home) });
        });
    }

    // ----- Sau khi xong -----

    private void AskHow()
    {
        var used = new HashSet<string>();
        var views = new List<View> { Styled(AppStrings.TheNaoRoi, "VfDisplay"), Styled(AppStrings.TheNaoRoiMoTa, "VfBody") };
        foreach (var line in _situation.Lines.Concat(Situations.Rescue))
        {
            AnswerOption option = null!;
            option = new AnswerOption
            {
                Text = line.English,
                Command = new Command(() =>
                {
                    bool on = used.Add(line.Id) || !used.Remove(line.Id);
                    option.State = on ? AnswerOptionState.Selected : AnswerOptionState.Default;
                })
            };
            views.Add(option);
        }

        views.Add(new PrimaryButton { Text = AppStrings.LuuLai, Command = Safely.Command(() => CloseAsync(used)) });
        views.Add(new OutlinedButton { Text = AppStrings.BoQuaCauNay, IsTextOnly = true, Command = Safely.Command(() => CloseAsync([])) });
        Show([.. views]);
    }

    private async Task CloseAsync(IReadOnlyCollection<string> used)
    {
        await _events.SaveAsync(_id, _event with { Closed = true, Used = [.. used] });
        SyncSoon();
        // Về rồi mới báo: dòng báo đi theo trang đang mở
        await AppShell.Main.GoToAsync("..");
        if (used.Count > 0) Toast(string.Format(AppStrings.DungDuocFormat, used.Count));
    }

    // ----- Câu riêng và xóa -----

    private async Task AddOwnAsync()
    {
        Entry english = Box(AppStrings.CauTiengAnh), vietnamese = Box(AppStrings.NghiaTiengVietGoi);
        var overlay = Service<IVfOverlayService>();
        await overlay.SheetAsync(AppStrings.ThemCauRieng, null, new VerticalStackLayout
        {
            Spacing = DesignTokens.Space12,
            Children =
            {
                english.Framed(), vietnamese.Framed(),
                new PrimaryButton
                {
                    Text = AppStrings.LuuLai,
                    Command = Safely.Command(async () =>
                    {
                        if (english.Text?.Trim() is not { Length: > 0 } text) return;
                        _event = _event with { Own = [.. _event.Own, new OwnLine(text, vietnamese.Text?.Trim() ?? string.Empty)] };
                        await _events.SaveAsync(_id, _event);
                        SyncSoon();
                        await overlay.CloseSheetAsync();
                        Home();
                    })
                }
            }
        });

        static Entry Box(string hint)
        {
            var entry = new Entry { Placeholder = hint, MaxLength = 160, FontSize = DesignTokens.FontBody, MinimumHeightRequest = 48 };
            SemanticProperties.SetDescription(entry, hint);
            return entry;
        }
    }

    private async Task RemoveAsync()
    {
        if (!await Service<IVfDialogService>().ConfirmAsync(AppStrings.XoaViecNayHoi, AppStrings.XoaViecNayMoTa, AppStrings.XoaHan, AppStrings.Cancel, isDanger: true)) return;
        await _events.RemoveAsync(_id);
        await MyEvents.RefreshAsync(_events);
        SyncSoon();
        Go("..");
    }
}
