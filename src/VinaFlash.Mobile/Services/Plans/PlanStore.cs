using System.Text.Json;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Mobile.Services.Plans;

/// <summary>
/// Quyền của người đang dùng máy, giữ được vài ngày khi mất mạng. Mọi nơi hỏi theo từng quyền chứ không hỏi tên gói,
/// và không có quyền thì thứ gì vốn miễn phí vẫn y như cũ.
/// </summary>
public sealed class PlanStore(IApiClient api, ITokenStorageService tokens)
{
    private const string MineKey = "vf_plan_mine", SellsKey = "vf_plan_sells", SellsMaxKey = "vf_plan_sells_max", AiOpenKey = "vf_ai_open";
    private Entitlements? _mine = Read();

    public Entitlements Mine => _mine is { } mine && mine.ValidUntilUtc > DateTime.UtcNow
        ? mine
        : Entitlements.For(PlanTier.Free, PlanRules.Default, DateTime.UtcNow);

    /// <summary>Máy chủ có đang bán gói nào cho người này không; không thì app không nhắc tới gói ở đâu cả.</summary>
    public bool Sells => ThisDevice.MaySell && Preferences.Default.Get(SellsKey, false);

    /// <summary>AI đang mở, và người này có quyền hỏi: đã có Max, hoặc máy chủ chưa bán Max cho ai.</summary>
    public static bool MayAskAi =>
        Preferences.Default.Get(AiOpenKey, false)
        && IPlatformApplication.Current?.Services.GetService<PlanStore>() is { } store
        && (store.Mine.AiExplain || !Preferences.Default.Get(SellsMaxKey, false));

    public static void HearAi(bool open) => Preferences.Default.Set(AiOpenKey, open);

    public async Task RefreshAsync(CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(await tokens.GetAccessTokenAsync())) return;
            var catalog = await api.GetPlansAsync(ct);
            if (catalog.Value is { } data) Hear(data);
            else if (catalog.ErrorCode == "HTTP_404") Preferences.Default.Set(SellsKey, false);
        }
        catch (OperationCanceledException)
        {
            // Lần mở sau hỏi lại
        }
    }

    public void Hear(PlanCatalogDto catalog)
    {
        Preferences.Default.Set(SellsKey, catalog.Enabled && !catalog.AgeRestricted && catalog.Products.Count > 0);
        Preferences.Default.Set(SellsMaxKey, catalog.Enabled && catalog.Products.Any(p => p.Tier == PlanTier.Max));
        Hear(catalog.Mine);
    }

    public void Hear(Entitlements mine)
    {
        _mine = mine;
        Preferences.Default.Set(MineKey, JsonSerializer.Serialize(mine));
    }

    public void SignOut()
    {
        _mine = null;
        Preferences.Default.Remove(MineKey);
        Preferences.Default.Remove(SellsKey);
        Preferences.Default.Remove(SellsMaxKey);
        Preferences.Default.Remove(AiOpenKey);
    }

    private static Entitlements? Read()
    {
        try
        {
            string json = Preferences.Default.Get(MineKey, "");
            return json.Length == 0 ? null : JsonSerializer.Deserialize<Entitlements>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
