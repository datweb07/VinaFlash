namespace VinaFlash.Application.AiTutor;

/// <summary>Hai mươi nét mặt của Bông, chuyển từ robot thật, cộng mặt chờ và mặt nghe.</summary>
public enum BongFace
{
    Wait, Listen,
    Happy, Excited, Love, Wink, Laugh, Shy, Proud, Sing, Sad, Cry,
    Scared, Surprised, Angry, Furious, Dizzy, Bored, Sleepy, Think, Eat, Tired
}

public static class BongFaces
{
    /// <summary>Những mặt AI được chọn. Mặt chờ và mặt nghe do app tự đổi.</summary>
    public static IReadOnlyList<BongFace> Feelings { get; } = [.. Enum.GetValues<BongFace>().Where(f => f is not (BongFace.Wait or BongFace.Listen))];

    /// <summary>AI viết sai mã thì dùng mặt vui vẻ.</summary>
    public static BongFace Read(string? code) =>
        Enum.TryParse(code?.Trim().TrimEnd('.', '!', ','), true, out BongFace face) && Feelings.Contains(face) ? face : BongFace.Happy;

    public static string Code(this BongFace face) => face.ToString().ToLowerInvariant();
}
