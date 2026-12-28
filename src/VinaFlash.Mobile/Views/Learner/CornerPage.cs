using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services.Learner;

namespace VinaFlash.Mobile.Views;

/// <summary>Mọi cách học thêm ở một chỗ, mỗi mục có một dòng nói rõ nó làm gì. Không giấu mục nào chưa tới ngày mở.</summary>
public sealed class CornerPage : VfPage
{
    public CornerPage() : base(AppStrings.GocHocThem, back: true)
    {
        var gate = Service<LearnerGate>();
        foreach (var entry in LearnerEntries.All.Where(e => gate.IsOn(e.Feature)))
        {
            var about = Styled(entry.About, "VfCaption");
            about.Margin = new Thickness(44, -DesignTokens.Space12, 0, 0);
            Body.Add(Row(entry.Icon, entry.Title, entry.Route));
            Body.Add(about);
        }

        if (Body.Count == 0) Body.Add(new EmptyState { Title = AppStrings.PhanNayDangNghi, Description = AppStrings.PhanNayDangNghiMoTa });
    }
}
