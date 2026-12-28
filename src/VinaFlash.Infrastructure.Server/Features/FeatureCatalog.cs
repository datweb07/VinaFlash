using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Notifications;
using VinaFlash.Application.Speaking;

namespace VinaFlash.Infrastructure.Server.Features;

/// <summary>Mã các chức năng tắt được. Bảng giải thích từng dòng nằm ở docs/web-admin/TINH_NANG.md.</summary>
public static class FeatureCodes
{
    public const string AiTutor = "ai.tutor";
    public const string AiExplain = "ai.explain";
    public const string AiSpeaking = "ai.speaking";
    public const string Energy = "energy";
    public const string Hearts = "hearts";
    public const string TopUp = "money.topup";
    public const string Plans = "money.plans";
    public const string Trial = "money.trial";
    public const string ShopItems = "shop.items";
    public const string ShopEvents = "shop.events";
    public const string Invites = "social.invites";
    public const string Gifts = "social.gifts";
    public const string Nudges = "social.nudges";
    public const string Reactions = "social.reactions";
    public const string Push = "push";
    public const string SignUp = "signup";
    public const string WebFeedback = "web.feedback";
    public const string WebTrial = "web.trial";
}

/// <summary>Công tắc bật tắt đã có từ trước nằm ở khóa nào, để không sinh ra khóa thứ hai cho cùng một việc.</summary>
/// <param name="Property">Tên trường bên trong khi khóa cũ chứa cả bộ cấu hình; null khi cả khóa chỉ là true hoặc false.</param>
public sealed record ExistingSwitch(string Key, string? Property, string Description);

/// <param name="DefaultOn">Giá trị khi chưa ai đụng tới hoặc khi giá trị đã lưu bị hỏng.</param>
/// <param name="PerPerson">Chặn được theo từng người. Chỉ đúng với việc cần đăng nhập và máy chủ biết ai đang gọi.</param>
/// <param name="OffMessage">Câu app hiện cho người học khi bị chặn. App chỉ hiện nguyên văn câu tiếng Việt ngắn, không có từ kỹ thuật.</param>
public sealed record FeatureDefinition(string Code, string Group, bool DefaultOn, bool PerPerson, string OffMessage, ExistingSwitch? Existing = null)
{
    public string RuleKey => RulePrefix + Code;
    public const string RulePrefix = "feature.";
}

/// <summary>
/// Danh mục nằm trong mã vì mỗi công tắc phải nối với một chỗ chặn thật. Không có công tắc cho bài học, đồng bộ,
/// đăng nhập, xóa tài khoản, xuất dữ liệu, chặn và báo cáo người dùng, nhận tiền SePay: tắt chúng là mất dữ liệu hoặc khóa app.
/// </summary>
public static class FeatureCatalog
{
    public static readonly IReadOnlyList<FeatureDefinition> All =
    [
        new(FeatureCodes.AiTutor, "ai", false, true, "Gia sư đang tạm nghỉ. Bạn quay lại sau nhé.",
            new(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, null, "Bật AI Gia sư")),
        new(FeatureCodes.AiExplain, "ai", true, true, "Phần giải thích câu sai đang tạm nghỉ. Bạn xem lại đáp án trong bài nhé."),
        new(FeatureCodes.AiSpeaking, "ai", false, true, "Chấm phát âm nâng cao đang tạm nghỉ. App vẫn chấm ngay trên điện thoại.",
            new(SpeakingFeatureSettings.AppSettingKey, "cloudPronunciationEnabled", "Cấu hình luyện nói")),

        new(FeatureCodes.Energy, "learning", true, false, "Năng lượng đang tắt.", new(EnergyRules.SettingKey, "enabled", "Luật năng lượng")),
        new(FeatureCodes.Hearts, "learning", false, false, "Tim đang tắt.", new("heartsEnabled", null, "Bật tim trong bài học")),

        new(LearnerFeatures.Teach, "learning", true, false, "Dạy Nghé đang tạm nghỉ. Những gì Nghé đã học vẫn còn nguyên."),
        new(LearnerFeatures.GrowingStory, "learning", true, false, "Truyện lớn theo bạn đang tạm nghỉ."),
        new(LearnerFeatures.RealEvent, "learning", true, false, "Chuyện thật sắp tới đang tạm nghỉ. Việc bạn đã ghi vẫn còn nguyên."),
        new(LearnerFeatures.CanDo, "learning", true, false, "Sổ làm được đang tạm nghỉ. Sổ của bạn vẫn còn nguyên."),
        new(LearnerFeatures.Capture, "learning", true, false, "Tra nhanh đang tạm nghỉ. Từ đã lưu vẫn ở trong thẻ ôn."),
        new(LearnerFeatures.FirstMinute, "learning", true, false, "Phần từ bạn đã biết đang tạm nghỉ."),
        new(LearnerFeatures.HeardAs, "learning", true, false, "Máy nghe thành gì đang tạm nghỉ."),
        new(LearnerFeatures.RealEar, "learning", true, false, "Tai thật đang tạm nghỉ."),
        new(LearnerFeatures.Comeback, "learning", true, false, "Phần ôn khi trở lại đang tạm nghỉ."),
        new(LearnerFeatures.VoiceBox, "learning", true, false, "Hộp giọng nói đang tạm nghỉ. Bản ghi vẫn ở trên máy của bạn."),
        new(LearnerFeatures.TwoPlayers, "learning", true, false, "Hai người một máy đang tạm nghỉ."),
        new(LearnerFeatures.MixedChat, "ai", true, false, "Gõ chen tiếng Việt đang tạm nghỉ."),

        new(FeatureCodes.TopUp, "money", true, true, "Nạp kim cương đang tạm đóng. Đơn đã chuyển tiền vẫn được cộng đủ."),
        new(FeatureCodes.Plans, "money", true, true, "Pro và Max đang tạm ngừng bán. Gói bạn đang có vẫn dùng bình thường."),
        new(FeatureCodes.Trial, "money", true, true, "Hiện chưa mở dùng thử."),

        new(FeatureCodes.ShopItems, "shop", true, true, "Cửa hàng đang tạm nghỉ. Xu và kim cương của bạn vẫn còn nguyên."),
        new(FeatureCodes.ShopEvents, "shop", true, true, "Quầy đổi quà sự kiện đang tạm nghỉ. Điểm sự kiện của bạn vẫn còn nguyên."),

        new(FeatureCodes.Invites, "social", true, true, "Kết bạn mới đang tạm nghỉ. Bạn bè hiện có không thay đổi."),
        new(FeatureCodes.Gifts, "social", true, true, "Tặng quà đang tạm nghỉ. Quà đã nhận vẫn mở được."),
        new(FeatureCodes.Nudges, "social", true, true, "Nhắc bạn học đang tạm nghỉ. Bạn quay lại sau nhé."),
        new(FeatureCodes.Reactions, "social", true, true, "Thả cảm xúc đang tạm nghỉ. Bạn quay lại sau nhé."),

        new(FeatureCodes.Push, "notify", false, false, "Thông báo đẩy đang tắt.", new(NotificationPolicyEngine.FcmFeatureFlagKey, null, "Đẩy thông báo qua Firebase (FCM)")),
        new(FeatureCodes.SignUp, "account", true, false, "Đăng ký mới đang tạm đóng. Bạn vẫn học được mà chưa cần tài khoản."),

        new(FeatureCodes.WebFeedback, "web", true, false, "Form góp ý đang tắt. Bạn gửi qua email giúp nhé."),
        new(FeatureCodes.WebTrial, "web", true, false, "Câu học thử đang tắt.")
    ];

    private static readonly Dictionary<string, FeatureDefinition> ByCode = All.ToDictionary(f => f.Code);

    public static FeatureDefinition? Find(string code) => ByCode.GetValueOrDefault(code);
}
