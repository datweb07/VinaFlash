using System.Text.Json;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner;

namespace VinaFlash.Mobile.Services.Learner;

/// <summary>Tính năng nào đang mở. Nhớ trạng thái máy chủ báo lần cuối nên mất mạng vẫn đúng.</summary>
public sealed class LearnerGate(IApiClient api, ILocalLearningRepository learning)
{
    private const string SwitchKey = "vf_learner_switches", StartKey = "vf_learner_start";
    private Dictionary<string, bool>? _switches = Read();
    private bool _asked;

    /// <summary>Có công tắc vừa đổi: trang đang mở tự vẽ lại.</summary>
    public event EventHandler? Changed;

    public bool IsOn(string feature) => FeatureOpening.IsOn(_switches, feature);

    public bool IsShown(string feature) => IsOn(feature) && FeatureOpening.IsShown(feature, DaysSinceStart);

    private static int DaysSinceStart => Math.Max(0, DateOnly.FromDateTime(DateTime.Now).DayNumber - Preferences.Default.Get(StartKey, DateOnly.FromDateTime(DateTime.Now).DayNumber));

    /// <summary>Gọi mỗi lần mở trang Học. Lần đầu ghi ngày bắt đầu, sau đó hỏi máy chủ một lần cho mỗi lần chạy app.</summary>
    public async Task RefreshAsync()
    {
        if (!Preferences.Default.ContainsKey(StartKey))
        {
            // Người đã học từ bản trước không phải chờ thêm ngày nào
            bool veteran = (await learning.GetProfileStatsAsync()).TotalXp > 0;
            Preferences.Default.Set(StartKey, DateOnly.FromDateTime(DateTime.Now).DayNumber - (veteran ? 30 : 0));
        }

        if (_asked) return;
        var answer = await api.GetAuthFeaturesAsync();
        if (!answer.IsSuccess || answer.Value?.Switches is not { } switches) return;
        _asked = true;
        string json = JsonSerializer.Serialize(switches);
        if (json == Preferences.Default.Get(SwitchKey, string.Empty)) return;
        _switches = new Dictionary<string, bool>(switches);
        Preferences.Default.Set(SwitchKey, json);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static Dictionary<string, bool>? Read()
    {
        try
        {
            return Preferences.Default.Get(SwitchKey, string.Empty) is { Length: > 0 } json ? JsonSerializer.Deserialize<Dictionary<string, bool>>(json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
