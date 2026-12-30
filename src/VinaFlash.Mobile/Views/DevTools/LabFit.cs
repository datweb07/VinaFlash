#if VF_LAB || DEBUG
using System.Runtime.CompilerServices;

namespace VinaFlash.Mobile.Views.DevTools;

/// <summary>
/// Soi trang đang mở: chữ nào bị cắt, phần tử nào tràn ra ngoài cửa sổ. Phóng chữ ngay trên trang,
/// vì đổi cỡ chữ thật thì phải đổi cài đặt của máy.
/// </summary>
internal static class LabFit
{
    private static readonly ConditionalWeakTable<Label, object> Scaled = [];

    public static async Task<List<string>> CheckAsync(double scale)
    {
        var page = Shell.Current.Navigation.ModalStack.LastOrDefault() ?? Shell.Current.CurrentPage;
        if (scale != 1)
        {
            foreach (var label in All(page).OfType<Label>().Where(l => l.FontAutoScalingEnabled && !Scaled.TryGetValue(l, out _)))
            {
                Scaled.Add(label, label);
                label.FontSize *= scale;
            }

            await Task.Delay(500);
        }

        var found = new List<string>();
        Walk(page, 0, false);
        return found;

        void Walk(IVisualTreeElement element, double left, bool sideways)
        {
            if (element is VisualElement view)
            {
                if (!view.IsVisible || view.Opacity == 0) return;
                if (element is not Page) left += view.X + view.TranslationX;
                sideways |= element is ScrollView { Orientation: ScrollOrientation.Horizontal or ScrollOrientation.Both }
                    or CollectionView { ItemsLayout: LinearItemsLayout { Orientation: ItemsLayoutOrientation.Horizontal } };
                if (element is Label { Text.Length: > 0, Width: > 0 } label)
                {
                    var room = label.Measure(label.Width, double.PositiveInfinity);
                    var line = label.Measure(double.PositiveInfinity, double.PositiveInfinity);
                    bool oneLine = label.MaxLines == 1 || label.LineBreakMode is LineBreakMode.NoWrap or LineBreakMode.TailTruncation;
                    string name = label.Text.Length > 50 ? label.Text[..50] + "…" : label.Text;
                    if (room.Height > label.Height + 2) found.Add($"CẮT DỌC {label.Height:0}/{room.Height:0} | {name}");
                    else if (oneLine && line.Width > label.Width + 2) found.Add($"CẮT ĐUÔI {label.Width:0}/{line.Width:0} | {name}");
                    if (!sideways && (left < -2 || left + label.Width > page.Width + 2)) found.Add($"TRÀN {left:0}..{left + label.Width:0}/{page.Width:0} | {name}");
                }
            }

            foreach (var child in element.GetVisualChildren()) Walk(child, left, sideways);
        }
    }

    private static IEnumerable<IVisualTreeElement> All(IVisualTreeElement root) => root.GetVisualChildren().SelectMany(All).Prepend(root);
}
#endif
