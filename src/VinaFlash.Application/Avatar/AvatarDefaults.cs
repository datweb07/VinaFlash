namespace VinaFlash.Application.Avatar;

/// <summary>
/// Ảnh đại diện cho người chưa tự chọn: suy ra từ mã người dùng nên ở máy nào, màn nào cũng ra cùng một gương mặt.
/// Chỉ dùng món miễn phí, không bao giờ mặc sẵn đồ phải mua hay đồ sự kiện.
/// </summary>
public static class AvatarDefaults
{
    private static readonly string[] Backgrounds = ["bg_sky", "bg_mint", "bg_sunset", "bg_lavender", "bg_peach"];
    private static readonly string[] Bodies = ["body_hoodie_green", "body_polo_blue", "body_sweater_gold", "body_stripe_red", "body_overalls_denim", "body_hoodie_purple"];
    private static readonly string[] Faces = ["face_happy", "face_wink", "face_happy_honey", "face_grin_fair", "face_grin_honey", "face_happy_tan"];
    private static readonly string[] Hairs = ["hair_short_dark", "hair_bob_brown", "hair_spiky_indigo", "hair_long_dark", "hair_curly_brown", "hair_bun_dark", "hair_side_dark", "hair_pony_brown"];
    private static readonly string[] Accessories = ["acc_none", "acc_none", "acc_none", "acc_glasses_round"];

    public static AvatarConfigDto For(Guid userId)
    {
        // FNV-1a trên 16 byte: GetHashCode của Guid không được hứa là giống nhau giữa các phiên bản .NET
        uint hash = 2166136261;
        foreach (byte b in userId.ToByteArray()) hash = (hash ^ b) * 16777619;

        return new AvatarConfigDto(Next(Backgrounds), Next(Bodies), Next(Faces), Next(Hairs), "hat_none", Next(Accessories), "frame_none");

        string Next(string[] options)
        {
            string pick = options[(hash >> 8) % (uint)options.Length];
            hash = (hash ^ 0x9E) * 16777619;
            return pick;
        }
    }

    /// <summary>Người không có mã (khách, dữ liệu cũ trong máy) thì suy từ tên.</summary>
    public static AvatarConfigDto For(string name)
    {
        Span<byte> bytes = stackalloc byte[16];
        int i = 0;
        foreach (char c in name)
        {
            bytes[i % 16] = (byte)(bytes[i % 16] * 31 + c);
            i++;
        }

        return For(new Guid(bytes));
    }
}
