using System.Reflection;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

/// <summary>Component mà lời mô tả của nút bên trong có ghép thêm trạng thái ("Âm thanh, đang bật") thì nói tên gốc ở đây.</summary>
internal interface ITestName
{
    string? TestName { get; }
}

/// <summary>
/// Mã định danh cho kiểm thử, đặt ở đúng một chỗ: mọi thứ chạm được trong app đều có một nút hay ô nhập thật bên trong.
/// Cách đặt tên: <c>nut_</c> cho nút, <c>o_</c> cho ô nhập, sau đó là khóa của chữ trong AppStrings, ví dụ <c>nut_Continue</c>.
/// Nhờ vậy đổi ngôn ngữ thì mã vẫn thế. Nút mang chữ của dữ liệu (tên bài, tên bạn) thì lấy tên component: <c>nut_RoadCell</c>.
/// Trình đọc màn hình không đọc mã này.
/// </summary>
internal static class TestId
{
    public static void Attach()
    {
        Microsoft.Maui.Handlers.ButtonHandler.Mapper.AppendToMapping("vf_id", (_, view) => Name(view as View, "nut_"));
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("vf_id", (_, view) => Name(view as View, "o_"));
        Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("vf_id", (_, view) => Name(view as View, "o_"));
        Microsoft.Maui.Handlers.SearchBarHandler.Mapper.AppendToMapping("vf_id", (_, view) => Name(view as View, "o_"));
    }

    private static void Name(View? view, string kind)
    {
        // MAUI chỉ cho đặt một lần; nơi nào tự đặt rồi thì giữ nguyên
        if (view is null || view.AutomationId is not null) return;
        string? key = AppStrings.KeyOf(SemanticProperties.GetDescription(view)) ?? AppStrings.KeyOf((view as Button)?.Text) ?? AppStrings.KeyOf((view as InputView)?.Placeholder);
        string? owner = null;
        for (Element? e = view.Parent; e is not null && key is null; e = e.Parent)
        {
            if (e is ITestName named) key = AppStrings.KeyOf(named.TestName);
            if (e.GetType().Assembly != Assembly.GetExecutingAssembly()) continue;
            owner ??= e.GetType().Name;
            if (e is Page || owner is not (nameof(TouchArea) or nameof(SurfaceCard))) break;
            owner = null;
        }

        view.AutomationId = kind + (key ?? owner ?? view.GetType().Name);
    }
}
