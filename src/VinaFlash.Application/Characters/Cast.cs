namespace VinaFlash.Application.Characters;

/// <summary>Tâm trạng của một bạn đồng hành. Nói thì miệng mở theo tiếng, không phải một tâm trạng riêng.</summary>
public enum CastMood { Idle, Happy, Sad, Listen, Think }

/// <param name="Pitch">Cao độ giọng đọc, 1 là bình thường.</param>
/// <param name="Rate">Tốc độ đọc, 1 là bình thường.</param>
/// <param name="Nature">Tính cách bằng tiếng Anh, dùng để dặn AI khi nhập vai.</param>
public sealed record CastMember(string Code, string Name, string About, double Pitch, double Rate, string Nature);

/// <summary>Các bạn đồng hành của Flashy, do dự án tự nghĩ và tự vẽ. Mỗi bạn một giọng để nghe là biết ai đang nói.</summary>
public static class Cast
{
    public static readonly CastMember Nghe = new("nghe", "Nghé",
        "Chú trâu con chậm mà chắc, lúc nào cũng quàng khăn rằn. Sai thì cười rồi làm lại.",
        0.86, 0.9, "a patient, good-humoured water buffalo calf from the Mekong Delta who speaks slowly and never minds repeating himself");

    public static readonly CastMember Com = new("com", "Cốm",
        "Cô ếch đội lá sen, tò mò và hay hỏi. Nói nhanh, đi đâu cũng muốn thử món mới.",
        1.28, 1.04, "a curious, cheerful little frog from a lotus pond who loves food and asks lots of short questions");

    public static readonly CastMember Co = new("co", "Bác Cò",
        "Bác cò đội nón lá, đeo kính, đi nhiều biết rộng. Giảng ngắn, hay kể chuyện đường xa.",
        0.74, 0.96, "a kind, well-travelled old stork with glasses and a conical hat who explains things briefly and calmly");

    public static IReadOnlyList<CastMember> All { get; } = [Nghe, Com, Co];

    public static CastMember? Find(string? code) => All.FirstOrDefault(c => c.Code == code);

    /// <summary>Cùng một tên hay cùng một câu thì luôn gặp cùng một bạn.</summary>
    public static CastMember For(string? name)
    {
        int sum = 0;
        foreach (char c in name ?? string.Empty) sum = (sum * 31 + c) & 0x7fffffff;
        return All[sum % All.Count];
    }

    /// <summary>
    /// Phân vai cho một đoạn hội thoại: mỗi người nói một bạn, người thứ tư trở đi mới dùng lại.
    /// </summary>
    public static IReadOnlyDictionary<string, CastMember> Assign(IEnumerable<string> speakers) =>
        speakers.Distinct().Select((name, i) => (name, Member: All[i % All.Count])).ToDictionary(p => p.name, p => p.Member);
}
