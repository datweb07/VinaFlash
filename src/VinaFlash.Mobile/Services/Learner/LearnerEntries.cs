using VinaFlash.Application.Learner;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Learner;

/// <param name="Works">Máy này làm được không; không làm được thì không hiện ở đâu cả.</param>
public sealed record LearnerEntry(string Feature, string Icon, string Title, string About, string Route, bool Works = true);

/// <summary>Lối vào của các tính năng học kiểu mới. Một chỗ duy nhất, để trang Luyện tập và trang Xem tất cả không lệch nhau.</summary>
public static class LearnerEntries
{
    public static IReadOnlyList<LearnerEntry> All { get; } = new LearnerEntry[]
    {
        new(LearnerFeatures.Teach, VfIcons.Teach, AppStrings.DayNghe, AppStrings.DayNgheNgan, "teach"),
        new(LearnerFeatures.GrowingStory, VfIcons.GrowingStory, AppStrings.TruyenLonDan, AppStrings.TruyenLonDanNgan, "growing-stories"),
        new(LearnerFeatures.RealEvent, VfIcons.RealEvent, AppStrings.ChuyenThat, AppStrings.ChuyenThatNgan, "events"),
        new(LearnerFeatures.RealEvent, VfIcons.Rescue, AppStrings.Phao, AppStrings.PhaoNgan, "phao"),
        new(LearnerFeatures.CanDo, VfIcons.CanDo, AppStrings.SoLamDuoc, AppStrings.SoLamDuocNgan, "cando"),
        new(LearnerFeatures.Capture, VfIcons.Capture, AppStrings.BatChu, AppStrings.BatChuNgan, "capture"),
        new(LearnerFeatures.FirstMinute, VfIcons.FirstMinute, AppStrings.TuBanDaBiet, AppStrings.TuBanDaBietNgan, "first-minute"),
        new(LearnerFeatures.HeardAs, VfIcons.HeardAs, AppStrings.MayNgheBan, AppStrings.MayNgheBanNgan, "heard-as"),
        new(LearnerFeatures.RealEar, VfIcons.RealEar, AppStrings.TaiThat, AppStrings.TaiThatNgan, "real-ear"),
        new(LearnerFeatures.VoiceBox, VfIcons.VoiceBox, AppStrings.HopGiongNoi, AppStrings.HopGiongNoiNgan, "voice-box", VoiceBoxStore.Works),
        new(LearnerFeatures.TwoPlayers, VfIcons.TwoPlayers, AppStrings.HaiNguoi, AppStrings.HaiNguoiNgan, "pair")
    }.Where(e => e.Works).ToList();
}
