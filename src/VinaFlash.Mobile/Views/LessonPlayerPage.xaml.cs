using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class LessonPlayerPage : ContentPage
{
    private const string DragTokenKey = "WordToken";
    private readonly LessonPlayerViewModel _viewModel;
    private WordTokenItem? _activeDraggedToken;

    public LessonPlayerPage(LessonPlayerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        SpeakingWaveformView.Drawable = _viewModel.SpeakingWaveform;
        _viewModel.RequestSpeakingWaveformInvalidate += () => SpeakingWaveformView.Invalidate();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.CleanupSpeakingSession();
    }

    private void OnBankWordTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not VisualElement element) return;
        if (element.BindingContext is not WordTokenItem token) return;

        _viewModel.ToggleWordTokenCommand.Execute(token);
    }

    private void OnSelectedWordTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not VisualElement element) return;
        if (element.BindingContext is not WordTokenItem token) return;

        _viewModel.RemoveWordTokenCommand.Execute(token);
    }

    private void OnSelectedWordDragStarting(object? sender, DragStartingEventArgs e)
    {
        var token = (sender as Element)?.Parent?.BindingContext as WordTokenItem
                    ?? (sender as BindableObject)?.BindingContext as WordTokenItem;
        if (token is null) return;

        _activeDraggedToken = token;
        e.Data.Properties[DragTokenKey] = token;
        e.Data.Text = token.Word;
    }

    private void OnWordDragOver(object? sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy;
    }

    private void OnSelectedWordDropped(object? sender, DropEventArgs e)
    {
        e.Handled = true;
        var target = (sender as Element)?.Parent?.BindingContext as WordTokenItem
                     ?? (sender as BindableObject)?.BindingContext as WordTokenItem;

        var dragged = ResolveDraggedToken(e);
        _activeDraggedToken = null;
        if (dragged is null || target is null) return;

        _viewModel.ReorderWordToken(dragged, target);
    }

    private void OnAnswerAreaDropped(object? sender, DropEventArgs e)
    {
        var dragged = ResolveDraggedToken(e);
        _activeDraggedToken = null;
        if (dragged is null) return;

        var pos = e.GetPosition(AnswerFlexLayout);
        if (pos is null || AnswerFlexLayout.Children.Count == 0)
        {
            _viewModel.MoveWordTokenToIndex(dragged, _viewModel.SelectedWordTokens.Count - 1);
            return;
        }

        // Tìm vị trí chèn chính xác theo tọa độ điểm thả (kể cả khi thả vào khoảng trống giữa các từ)
        int targetIndex = _viewModel.SelectedWordTokens.Count - 1;
        double minDist = double.MaxValue;
        for (int i = 0; i < AnswerFlexLayout.Children.Count; i++)
        {
            if (AnswerFlexLayout.Children[i] is not VisualElement child) continue;
            var cx = child.Bounds.Center.X;
            var cy = child.Bounds.Center.Y;
            var dx = pos.Value.X - cx;
            var dy = (pos.Value.Y - cy) * 2.5;
            var dist = dx * dx + dy * dy;
            if (dist < minDist)
            {
                minDist = dist;
                targetIndex = i;
            }
        }

        _viewModel.MoveWordTokenToIndex(dragged, targetIndex);
    }

    private void OnWordBankDropped(object? sender, DropEventArgs e)
    {
        e.Handled = true;
        var dragged = ResolveDraggedToken(e);
        _activeDraggedToken = null;
        if (dragged is null) return;

        _viewModel.RemoveWordTokenCommand.Execute(dragged);
    }

    private WordTokenItem? ResolveDraggedToken(DropEventArgs e)
    {
        if (e.Data.Properties.TryGetValue(DragTokenKey, out var value) && value is WordTokenItem token)
        {
            return token;
        }

        return _activeDraggedToken;
    }
}
