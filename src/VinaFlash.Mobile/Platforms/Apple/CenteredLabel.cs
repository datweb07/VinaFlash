using CoreGraphics;
using Microsoft.Maui.Platform;
using UIKit;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>
/// iOS và macOS dồn hết phần giãn dòng lên trên chữ, nên chữ nằm thấp hơn biểu tượng cùng hàng.
/// Nhãn này kéo chữ lên nửa phần đó để chữ đứng giữa dòng như trên Android và Windows.
/// </summary>
internal sealed class CenteredLabel : MauiLabel
{
    public override void DrawText(CGRect rect)
    {
        rect.Y -= Slack() / 2;
        base.DrawText(rect);
    }

    private nfloat Slack()
    {
        if (AttributedText is not { Length: > 0 } text) return 0;
        if (text.GetAttribute(UIStringAttributeKey.ParagraphStyle, 0, out _) is not NSParagraphStyle { LineHeightMultiple: var multiple } || multiple <= 1) return 0;
        var font = text.GetAttribute(UIStringAttributeKey.Font, 0, out _) as UIFont ?? Font;
        return font.LineHeight * (multiple - 1);
    }
}
