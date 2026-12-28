namespace VinaFlash.Mobile.Components;

public static class FramedEntry
{
    /// <summary>Khung như ô nhập ở các biểu mẫu khác, để nhìn là biết chỗ gõ được.</summary>
    public static Border Framed(this Entry entry)
    {
        entry.SetDynamicResource(VisualElement.StyleProperty, "FormEntryStyle");
        var frame = new Border { Content = entry };
        frame.SetDynamicResource(VisualElement.StyleProperty, "InputWrapperStyle");
        return frame;
    }
}
