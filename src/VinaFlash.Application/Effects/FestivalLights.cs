namespace VinaFlash.Application.Effects;

/// <summary>Cảnh lễ hội cần thắp thêm gì so với lần xem trước.</summary>
/// <param name="From">Số lớp đã sáng khi cảnh vừa hiện.</param>
/// <param name="To">Số lớp sáng sau khi diễn.</param>
/// <param name="Completes">Vừa đủ mọi mốc: Flashy bước vào cảnh.</param>
public sealed record FestivalLights(int From, int To, bool Completes)
{
    public bool Plays => To > From;

    public static FestivalLights Plan(int seen, int lit, int total)
    {
        lit = Math.Clamp(lit, 0, Math.Max(0, total));
        // Máy chủ trả ít hơn lần trước (đổi tài khoản, sự kiện dựng lại): hiện đúng số thật, không diễn lùi
        int from = Math.Clamp(seen, 0, lit);
        return new(from, lit, total > 0 && lit == total && lit > from);
    }
}
