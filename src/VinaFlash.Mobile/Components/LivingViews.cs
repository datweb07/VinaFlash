using System.Runtime.CompilerServices;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Danh sách component đang chờ nghe một việc, không giữ trang đã đóng lại trong bộ nhớ.
/// </summary>
/// <remarks>
/// Không duyệt thẳng <see cref="ConditionalWeakTable{TKey, TValue}"/>: nó còn trả về cả component đã bị thu hồi,
/// phần gốc của hệ điều hành đã mất, và chỉ cần hỏi IsLoaded là app Windows sập.
/// <see cref="WeakReference{T}"/> thì buông ngay khi component không còn ai dùng.
/// </remarks>
internal sealed class LivingViews<T> where T : class, new()
{
    private readonly ConditionalWeakTable<VisualElement, T> _values = new();
    private readonly List<WeakReference<VisualElement>> _views = [];

    public T Of(VisualElement view)
    {
        lock (_views)
        {
            if (_values.TryGetValue(view, out var value)) return value;
            _values.Add(view, value = new T());
            _views.Add(new WeakReference<VisualElement>(view));
            return value;
        }
    }

    /// <summary>Bản chép những component đang hiện, nên người nghe được phép đăng ký thêm trong lúc duyệt.</summary>
    public IReadOnlyList<T> Shown()
    {
        var alive = new List<(VisualElement View, T Value)>();
        lock (_views)
        {
            _views.RemoveAll(weak =>
            {
                if (!weak.TryGetTarget(out var view) || !_values.TryGetValue(view, out var value)) return true;
                alive.Add((view, value));
                return false;
            });
        }

        return alive.Where(entry => entry.View.IsLoaded).Select(entry => entry.Value).ToList();
    }
}
