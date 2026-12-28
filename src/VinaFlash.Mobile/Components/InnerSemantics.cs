namespace VinaFlash.Mobile.Components;

/// <summary>
/// Nút của app là một khung bọc nút thật. Đặt lời mô tả lên khung thì Windows coi cả khung là chữ tĩnh và giấu nút bên trong:
/// trình đọc màn hình đọc được mà không bấm được. Vì vậy lời mô tả luôn được chuyển vào nút thật.
/// </summary>
public static class InnerSemantics
{
    public static void Forward(View frame, View button) => frame.PropertyChanged += (_, e) =>
    {
        if (e.PropertyName != SemanticProperties.DescriptionProperty.PropertyName || SemanticProperties.GetDescription(frame) is not { Length: > 0 } text) return;
        frame.ClearValue(SemanticProperties.DescriptionProperty);
        SemanticProperties.SetDescription(button, text);
    };
}
