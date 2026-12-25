using VinaFlash.Domain.Enums;

namespace VinaFlash.Mobile.Components;

/// <summary>Huy hiệu tĩnh: đế theo hạng (trơn, cánh, vòng lá, pha lê) và hình ở giữa theo nhóm thành tích.</summary>
public sealed class MedalView : Grid
{
    public MedalView(MedalTier tier, AchievementRuleType rule, double size)
    {
        WidthRequest = HeightRequest = size;
        InputTransparent = true;
        bool locked = tier == MedalTier.None;
        Add(new Image { Source = $"badge_{(locked ? MedalTier.Bronze : tier).ToString().ToLowerInvariant()}.png", WidthRequest = size, HeightRequest = size });
        // Tâm mặt huy hiệu nằm ở 61% chiều cao ảnh
        var glyph = VfGlyphs.Draw(VfGlyphs.Of(rule), size * 0.25, ThemeTokenHelper.Get("OnColor"));
        glyph.TranslationY = size * 0.112;
        Add(glyph);
        Opacity = locked ? 0.35 : 1;
    }
}
