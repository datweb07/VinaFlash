using System.Globalization;

namespace VinaFlash.Application.Avatar;

/// <summary>Một mảng hình trong khung 200x200. <paramref name="Over"/>: được vẽ tràn ra ngoài vòng tròn nền.</summary>
public sealed record AvatarShape(string Path, string? Fill, string? Stroke = null, float Width = 0, float Alpha = 1, bool Over = false);

/// <summary>
/// Toàn bộ nét vẽ của nhân vật, chỉ là dữ liệu nên kiểm thử được và dùng chung mọi cỡ.
/// Mã món tự nói nó vẽ gì: <c>face_{nét mặt}_{màu da}</c>, <c>hair_{kiểu}_{màu}</c>, <c>body_{áo}_{màu}</c>.
/// Mã lạ (máy chủ mới hơn app) rơi về món cơ bản, không bao giờ để trống.
/// </summary>
public static class AvatarArt
{
    public const float Size = 200;

    /// <summary>Vòng tròn nền; mọi thứ trừ khung đều nằm gọn trong này.</summary>
    public static readonly string Disc = Circle(100, 100, 96);

    private const string Ink = "#33404A";
    private const string Head = "M62 88 C62 60 78 46 100 46 C122 46 138 60 138 88 C138 116 122 134 100 134 C78 134 62 116 62 88 Z";
    private const string Torso = "M34 206 C34 170 58 154 86 149 C92 159 108 159 114 149 C142 154 166 170 166 206 Z";

    /// <summary>Màu da: sáng nhất đến sẫm nhất, kèm màu bóng.</summary>
    public static readonly IReadOnlyDictionary<string, (string Base, string Shade)> Skins = new Dictionary<string, (string, string)>
    {
        ["fair"] = ("#FFDDBF", "#F2BE98"),
        ["honey"] = ("#F5C396", "#DFA070"),
        ["tan"] = ("#D99C6A", "#BC7C4C"),
        ["deep"] = ("#8E5A3A", "#6F4229")
    };

    /// <summary>Màu tóc: nền, bóng, vệt sáng.</summary>
    public static readonly IReadOnlyDictionary<string, (string Base, string Shade, string Shine)> HairColors = new Dictionary<string, (string, string, string)>
    {
        ["dark"] = ("#2F3A44", "#1F2830", "#56636F"),
        ["brown"] = ("#7A4A36", "#5A3425", "#A56B50"),
        ["gold"] = ("#E8A93A", "#C4821C", "#FFD27A"),
        ["indigo"] = ("#5A4B96", "#40346F", "#8576C4"),
        ["pink"] = ("#F27BA5", "#D05583", "#FFB0CB")
    };

    public static readonly IReadOnlyDictionary<string, (string Base, string Shade, string Trim)> ClothColors = new Dictionary<string, (string, string, string)>
    {
        ["green"] = ("#58CC02", "#46A302", "#C6F29B"),
        ["blue"] = ("#1CB0F6", "#1387C2", "#DDF4FF"),
        ["gold"] = ("#FFC800", "#E09A00", "#FFF0B8"),
        ["red"] = ("#FF5A5A", "#D63A3A", "#FFE27A"),
        ["purple"] = ("#A560E8", "#8240C0", "#EBD3FF"),
        ["brown"] = ("#9A6A4C", "#7B5038", "#F0D9C4"),
        ["denim"] = ("#4C7FB8", "#365F8F", "#FFC800")
    };

    public static readonly string[] Faces = ["happy", "wink", "focused", "grin", "calm", "wow"];
    public static readonly string[] HairStyles = ["short", "bob", "spiky", "long", "curly", "bun", "side", "pony"];
    public static readonly string[] Bodies = ["hoodie", "polo", "sweater", "aodai", "overalls", "stripe"];
    public static readonly string[] Backgrounds = ["sky", "mint", "sunset", "night", "lavender", "peach"];
    public static readonly string[] Hats = ["cap_blue", "conical_vn", "santa", "khan_dong", "beanie_red"];
    public static readonly string[] Accessories = ["glasses_round", "headphones", "scarf_red", "sunglasses"];
    public static readonly string[] Frames = ["green_leaf", "golden_lotus"];

    public static IReadOnlyList<AvatarShape> Compose(AvatarConfigDto config)
    {
        var (_, face, skinCode) = Parse(config.FaceCode, "happy", "fair");
        var (_, style, hairCode) = Parse(config.HairCode, "short", "dark");
        var (_, body, clothCode) = Parse(config.BodyCode, "hoodie", "green");
        var skin = Skins.TryGetValue(skinCode, out var s) ? s : Skins["fair"];
        var hair = HairColors.TryGetValue(hairCode, out var h) ? h : HairColors["dark"];
        var cloth = ClothColors.TryGetValue(clothCode, out var c) ? c : ClothColors["green"];
        string? hat = Extra(config.HatCode);
        string? accessory = Extra(config.AccessoryCode);

        List<AvatarShape> shapes = [];
        Background(shapes, Extra(config.BackgroundCode));
        HairBack(shapes, style, hair, hat is not null);
        Body(shapes, body, cloth, skin);
        HeadAndFace(shapes, face, skin);
        HairFront(shapes, style, hair, hat is not null);
        Accessory(shapes, accessory);
        Hat(shapes, hat);
        Frame(shapes, Extra(config.FrameCode));
        return shapes;
    }

    /// <summary>"hair_bob_brown" thành ("hair", "bob", "brown"). Thiếu phần nào thì lấy giá trị cơ bản.</summary>
    private static (string Layer, string Kind, string Color) Parse(string? code, string kind, string color)
    {
        var parts = (code ?? string.Empty).Split('_');
        return (parts[0], parts.Length > 1 ? parts[1] : kind, parts.Length > 2 ? parts[2] : color);
    }

    /// <summary>Phần sau tiền tố lớp; "none" và rỗng coi như không có.</summary>
    private static string? Extra(string? code)
    {
        int at = code?.IndexOf('_') ?? -1;
        string? value = at > 0 ? code![(at + 1)..] : null;
        return value is null or "none" ? null : value;
    }

    private static void Background(List<AvatarShape> to, string? code)
    {
        var (sky, hill, light) = code switch
        {
            "mint" => ("#D7FFB8", "#A5ED6E", "#F1FFE5"),
            "sunset" => ("#FFE0A8", "#FFB45C", "#FFF6DF"),
            "night" => ("#3A4A7A", "#2A3760", "#FFE27A"),
            "lavender" => ("#E8D6FF", "#C9A6F5", "#F8F1FF"),
            "peach" => ("#FFD5CC", "#FFAB9B", "#FFF0EC"),
            _ => ("#CDEFFF", "#84D8FF", "#F2FBFF")
        };
        to.Add(new(Disc, sky));
        to.Add(new("M0 150 C30 128 62 136 90 148 C122 130 160 126 204 150 V204 H0 Z", hill));
        if (code == "night")
        {
            to.Add(new("M150 26 C140 32 138 48 150 56 C138 60 126 52 126 40 C126 28 138 20 150 26 Z", light));
            to.Add(new(Circle(44, 52, 3) + Circle(32, 84, 2.4f) + Circle(64, 26, 2.4f) + Circle(170, 86, 3), light));
        }
        else if (code == "sunset")
        {
            to.Add(new(Circle(154, 50, 17), light));
        }
        else
        {
            to.Add(new(Circle(36, 62, 10) + Circle(50, 56, 13) + Circle(63, 63, 9), light));
            to.Add(new(Circle(146, 44, 7) + Circle(157, 39, 10) + Circle(168, 45, 7), light));
        }
    }

    private static void Body(List<AvatarShape> to, string kind, (string Base, string Shade, string Trim) color, (string Base, string Shade) skin)
    {
        to.Add(new("M86 122 H114 V152 C114 164 86 164 86 152 Z", skin.Base));
        to.Add(new("M86 128 C92 138 108 138 114 128 V139 C106 147 94 147 86 139 Z", skin.Shade));
        if (kind == "overalls")
        {
            // Áo thun trắng, quần yếm phủ ngoài
            to.Add(new(Torso, "#F4F7F9"));
            to.Add(new("M58 206 L66 160 L76 156 L78 176 H122 L124 156 L134 160 L142 206 Z", color.Base));
            to.Add(new("M84 186 H116 V206 H84 Z", color.Shade));
            to.Add(new(Circle(77, 176, 4.5f) + Circle(123, 176, 4.5f), color.Trim));
            return;
        }

        to.Add(new(Torso, color.Base));
        to.Add(new("M56 206 C56 192 58 184 62 178 M144 206 C144 192 142 184 138 178", null, color.Shade, 4));
        switch (kind)
        {
            case "polo":
                to.Add(new("M86 149 C90 160 96 166 100 169 L90 178 C82 170 78 160 78 151 Z", color.Trim));
                to.Add(new("M114 149 C110 160 104 166 100 169 L110 178 C118 170 122 160 122 151 Z", color.Trim));
                to.Add(new("M100 170 V206", null, color.Shade, 3.5f));
                to.Add(new(Circle(100, 184, 2.6f) + Circle(100, 196, 2.6f), color.Trim));
                break;
            case "sweater":
                to.Add(new("M82 149 C86 166 114 166 118 149", null, color.Shade, 8));
                to.Add(new("M44 184 L58 176 L72 186 L86 176 L100 186 L114 176 L128 186 L142 176 L156 184", null, color.Trim, 6));
                break;
            case "aodai":
                // Cổ đứng và hàng nút chéo sang vai
                to.Add(new("M83 140 C90 148 110 148 117 140 L118 156 C110 164 90 164 82 156 Z", color.Base));
                to.Add(new("M83 140 C90 148 110 148 117 140", null, color.Trim, 3.5f));
                to.Add(new("M100 162 C110 170 126 172 140 186 V206", null, color.Shade, 3.5f));
                to.Add(new(Circle(100, 154, 3) + Circle(112, 169, 3) + Circle(127, 176, 3), color.Trim));
                to.Add(new(Circle(76, 188, 4) + Circle(70, 182, 4) + Circle(82, 182, 4) + Circle(73, 194, 4) + Circle(80, 194, 4), color.Trim));
                break;
            case "stripe":
                to.Add(new("M84 149 C90 162 110 162 116 149", null, color.Trim, 6));
                to.Add(new("M50 172 C80 182 120 182 150 172 M40 190 C76 200 124 200 160 190", null, color.Trim, 7));
                break;
            default:
                // Áo có mũ trùm: vành mũ quanh cổ, dây rút, túi trước
                to.Add(new("M78 148 C70 158 84 174 100 176 C116 174 130 158 122 148 C118 162 108 166 100 166 C92 166 82 162 78 148 Z", color.Shade));
                to.Add(new("M92 172 V188 M108 172 V184", null, color.Trim, 3.5f));
                to.Add(new(Circle(92, 189, 2.8f) + Circle(108, 185, 2.8f), color.Trim));
                break;
        }
    }

    private static void HeadAndFace(List<AvatarShape> to, string kind, (string Base, string Shade) skin)
    {
        to.Add(new(Circle(62, 94, 9) + Circle(138, 94, 9), skin.Base));
        to.Add(new(Circle(62, 95, 4.5f) + Circle(138, 95, 4.5f), skin.Shade));
        to.Add(new(Head, skin.Base));
        to.Add(new(Oval(75, 108, 8, 5.5f) + Oval(125, 108, 8, 5.5f), "#FF7F7F", Alpha: 0.38f));
        to.Add(new("M97 103 C98 107 103 107 104 103", null, skin.Shade, 3));

        string left = Oval(84, 94, 5.6f, 7.2f), right = Oval(116, 94, 5.6f, 7.2f);
        string shine = Circle(86, 91, 2.1f) + Circle(118, 91, 2.1f);
        const string smile = "M89 114 C93 121 107 121 111 114";
        const string brows = "M77 81 C81 78 87 78 90 80 M110 80 C113 78 119 78 123 81";
        switch (kind)
        {
            case "wink":
                to.Add(new(left, Ink));
                to.Add(new(Circle(86, 91, 2.1f), "#FFFFFF"));
                to.Add(new("M109 95 C112 90 120 90 123 95", null, Ink, 3.6f));
                to.Add(new("M77 80 C81 77 87 77 90 79 M110 82 C113 80 119 80 123 82", null, Ink, 3));
                to.Add(new("M88 113 C93 124 107 124 112 113 Z", "#8C2F39"));
                to.Add(new("M95 119 C98 116 104 116 107 119 C104 122 98 122 95 119 Z", "#FF8A95"));
                break;
            case "focused":
                to.Add(new(left + right, Ink));
                to.Add(new(shine, "#FFFFFF"));
                to.Add(new("M76 79 L90 83 M124 79 L110 83", null, Ink, 3.6f));
                to.Add(new("M92 117 H108", null, Ink, 3.6f));
                break;
            case "grin":
                to.Add(new("M77 96 C80 89 88 89 91 96 M109 96 C112 89 120 89 123 96", null, Ink, 3.8f));
                to.Add(new(brows, null, Ink, 3));
                to.Add(new("M84 110 H116 C115 124 107 128 100 128 C93 128 85 124 84 110 Z", "#8C2F39"));
                to.Add(new("M86 110 H114 L113 115 H87 Z", "#FFFFFF"));
                to.Add(new("M93 124 C96 120 104 120 107 124 C103 128 97 128 93 124 Z", "#FF8A95"));
                break;
            case "calm":
                to.Add(new("M77 93 C80 99 88 99 91 93 M109 93 C112 99 120 99 123 93", null, Ink, 3.8f));
                to.Add(new(brows, null, Ink, 3));
                to.Add(new(smile, null, Ink, 3.6f));
                break;
            case "wow":
                to.Add(new(Oval(84, 93, 6.5f, 8.4f) + Oval(116, 93, 6.5f, 8.4f), Ink));
                to.Add(new(Circle(86, 89, 2.6f) + Circle(118, 89, 2.6f), "#FFFFFF"));
                to.Add(new("M76 78 C80 73 87 73 90 76 M110 76 C113 73 120 73 124 78", null, Ink, 3));
                to.Add(new(Oval(100, 118, 6, 7.5f), "#8C2F39"));
                break;
            default:
                to.Add(new(left + right, Ink));
                to.Add(new(shine, "#FFFFFF"));
                to.Add(new(brows, null, Ink, 3));
                to.Add(new(smile, null, Ink, 3.6f));
                break;
        }
    }

    private static void HairBack(List<AvatarShape> to, string style, (string Base, string Shade, string Shine) color, bool hat)
    {
        string? back = style switch
        {
            "bob" => "M50 88 C48 50 72 33 100 33 C128 33 152 50 150 88 C152 108 152 122 146 132 C138 138 128 134 122 128 H78 C72 134 62 138 54 132 C48 122 48 108 50 88 Z",
            "long" => "M50 88 C48 50 72 33 100 33 C128 33 152 50 150 88 C152 118 158 140 156 170 C146 180 130 176 124 166 V120 H76 V166 C70 176 54 180 44 170 C42 140 48 118 50 88 Z",
            "curly" => Circle(58, 74, 19) + Circle(142, 74, 19) + Circle(54, 98, 17) + Circle(146, 98, 17) + Circle(60, 120, 14) + Circle(140, 120, 14) + Circle(76, 52, 20) + Circle(124, 52, 20) + Circle(100, 44, 21),
            "pony" => "M128 54 C150 40 172 58 168 90 C166 112 172 124 160 138 C150 130 146 120 146 104 C146 84 140 68 124 66 Z",
            _ => null
        };
        if (back is not null) to.Add(new(back, color.Shade));
        if (style == "bun" && !hat)
        {
            to.Add(new(Circle(100, 30, 18), color.Shade));
            to.Add(new(Circle(100, 28, 16), color.Base));
            to.Add(new("M90 24 C94 18 104 17 109 22", null, color.Shine, 3.5f));
        }
    }

    private static void HairFront(List<AvatarShape> to, string style, (string Base, string Shade, string Shine) color, bool hat)
    {
        // Đội mũ thì chỏm tóc dựng nằm gọn trong mũ
        if (hat && style == "spiky") style = "short";
        string front = style switch
        {
            "bob" => "M57 98 C52 58 74 38 100 38 C126 38 148 58 143 98 C137 92 134 82 132 72 C112 79 88 79 68 72 C66 82 63 92 57 98 Z",
            "long" => "M57 104 C50 60 74 38 100 38 C126 38 150 60 143 104 C138 84 124 70 104 58 C86 74 64 84 57 104 Z",
            "spiky" => "M57 90 C53 74 54 64 58 56 L48 48 L65 44 L62 28 L80 35 L87 17 L101 31 L116 17 L120 34 L138 28 L135 45 L152 49 L142 58 C147 68 147 78 143 90 C141 82 137 75 132 71 L121 78 L113 68 L101 79 L91 68 L79 78 L69 70 C62 75 59 82 57 90 Z",
            "curly" => Circle(70, 66, 13) + Circle(84, 56, 14) + Circle(100, 53, 14) + Circle(116, 56, 14) + Circle(130, 66, 13) + Circle(62, 78, 9) + Circle(138, 78, 9),
            "bun" => "M58 92 C53 58 74 38 100 38 C126 38 147 58 142 92 C137 74 122 62 100 62 C78 62 63 74 58 92 Z",
            "side" => "M58 94 C50 56 72 34 104 35 C134 36 150 60 142 94 C141 82 137 74 131 67 C112 70 96 66 87 55 C84 68 70 74 63 80 C60 84 59 89 58 94 Z",
            "pony" => "M58 94 C52 58 74 37 100 37 C128 37 148 58 142 94 C140 82 134 72 126 66 C108 80 80 80 66 76 C62 82 60 88 58 94 Z",
            _ => "M58 92 C52 58 72 36 101 37 C130 36 148 58 142 92 C141 83 138 77 133 72 L121 77 L112 69 L101 77 L90 69 L79 77 L68 71 C62 77 59 84 58 92 Z"
        };
        to.Add(new(front, color.Base));
        if (hat) return;
        if (style == "curly")
        {
            to.Add(new("M76 56 C78 50 85 48 90 51 M96 48 C100 45 107 46 110 50", null, color.Shine, 3.5f));
            return;
        }

        to.Add(new("M72 58 C78 49 88 45 98 45", null, color.Shine, 4.5f));
        if (style == "pony") to.Add(new(Circle(136, 58, 7), "#FF5A5A"));
    }

    private static void Hat(List<AvatarShape> to, string? code)
    {
        switch (code)
        {
            case "cap_blue":
                to.Add(new("M56 72 C52 40 74 24 100 24 C126 24 148 40 144 72 C118 64 82 64 56 72 Z", "#1CB0F6"));
                to.Add(new("M84 26 C78 38 77 52 78 66 M116 26 C122 38 123 52 122 66", null, "#1387C2", 3));
                to.Add(new("M54 70 C82 58 118 58 146 70 C156 76 154 86 144 86 C118 77 82 77 56 86 C46 86 44 76 54 70 Z", "#1387C2"));
                to.Add(new(Circle(100, 24, 4.5f), "#1387C2"));
                to.Add(new("M100 40 L103.300 46.700 L110.700 47.700 L105.300 52.800 L106.600 60 L100 56.500 L93.400 60 L94.700 52.800 L89.300 47.700 L96.700 46.700 Z", "#FFFFFF"));
                break;
            case "conical_vn":
                // Nón lá: vành cong, các vòng nan và quai lụa
                to.Add(new("M60 74 C64 110 78 138 100 140 C122 138 136 110 140 74", null, "#FF7A9E", 4));
                to.Add(new("M100 6 C104 6 170 66 172 72 C174 80 136 86 100 86 C64 86 26 80 28 72 C30 66 96 6 100 6 Z", "#F6DE93"));
                to.Add(new("M100 6 C104 6 170 66 172 72 C174 80 136 86 100 86 C110 70 110 36 100 6 Z", "#E4BF62"));
                to.Add(new("M82 26 C92 30 108 30 118 26 M64 43 C84 50 116 50 136 43 M46 60 C74 69 126 69 154 60", null, "#C99B3B", 2.4f));
                to.Add(new("M28 73 C46 82 154 82 172 73", null, "#C99B3B", 3.5f));
                break;
            case "santa":
                to.Add(new("M58 66 C62 34 92 14 122 20 C146 24 160 42 160 60 C152 50 142 46 134 50 C138 56 140 62 141 66 Z", "#E5393F"));
                to.Add(new("M126 34 C138 34 150 44 158 58 C152 50 142 46 134 50 Z", "#B8242A"));
                to.Add(new("M56 60 C82 50 118 50 144 60 C154 64 152 80 142 80 C118 71 82 71 58 80 C48 80 46 64 56 60 Z", "#FFFFFF"));
                to.Add(new(Circle(162, 64, 10), "#FFFFFF"));
                break;
            case "khan_dong":
                to.Add(new("M56 76 C48 50 70 34 100 34 C130 34 152 50 144 76 C120 62 80 62 56 76 Z", "#C5262D"));
                to.Add(new("M58 62 C76 46 104 48 128 38 M57 70 C78 54 116 58 142 52 M66 46 C84 38 96 40 108 35", null, "#FFC800", 3));
                to.Add(new("M56 76 C80 62 120 62 144 76", null, "#8E161C", 4));
                break;
            case "beanie_red":
                to.Add(new("M57 66 C54 38 76 22 100 22 C124 22 146 38 143 66 Z", "#FF5A5A"));
                to.Add(new("M78 28 C74 40 73 52 74 62 M100 22 V60 M122 28 C126 40 127 52 126 62", null, "#D63A3A", 3.5f));
                to.Add(new("M55 60 C82 52 118 52 145 60 C153 64 152 80 143 80 C118 72 82 72 57 80 C48 80 47 64 55 60 Z", "#D63A3A"));
                to.Add(new(Circle(100, 18, 11), "#FFFFFF"));
                break;
        }
    }

    private static void Accessory(List<AvatarShape> to, string? code)
    {
        switch (code)
        {
            case "glasses_round":
                to.Add(new(Circle(83, 95, 13) + Circle(117, 95, 13), "#FFFFFF", Alpha: 0.28f));
                to.Add(new(Circle(83, 95, 13) + Circle(117, 95, 13) + "M96 93 C98 91 102 91 104 93 M70 93 L62 91 M130 93 L138 91", null, Ink, 3.4f));
                break;
            case "sunglasses":
                to.Add(new("M68 86 H98 C98 104 92 108 83 108 C73 108 68 102 68 86 Z M102 86 H132 C132 102 127 108 117 108 C108 108 102 104 102 86 Z", Ink));
                to.Add(new("M62 88 L70 87 H130 L138 88", null, Ink, 4));
                to.Add(new("M75 91 L82 91 L76 100 Z M109 91 L116 91 L110 100 Z", "#8FA3B0"));
                break;
            case "headphones":
                to.Add(new("M56 92 C50 48 74 28 100 28 C126 28 150 48 144 92", null, "#7B3FC4", 8));
                to.Add(new("M50 82 C44 82 42 88 42 96 C42 104 44 110 50 110 H58 C62 110 63 107 63 104 V88 C63 85 62 82 58 82 Z M150 82 C156 82 158 88 158 96 C158 104 156 110 150 110 H142 C138 110 137 107 137 104 V88 C137 85 138 82 142 82 Z", "#CE82FF"));
                to.Add(new("M50 90 V102 M150 90 V102", null, "#EBD3FF", 4));
                break;
            case "scarf_red":
                to.Add(new("M72 142 C86 156 114 156 128 142 C138 150 136 164 126 168 C110 176 90 176 74 168 C64 164 62 150 72 142 Z", "#FF5A5A"));
                to.Add(new("M112 166 L128 162 L134 198 L116 202 Z", "#D63A3A"));
                to.Add(new("M76 154 C90 164 110 164 124 154 M118 188 L132 185", null, "#FFFFFF", 3.5f));
                break;
        }
    }

    private static void Frame(List<AvatarShape> to, string? code)
    {
        if (code is null) return;
        bool lotus = code == "golden_lotus";
        to.Add(new(Circle(100, 100, 93), null, lotus ? "#E09A00" : "#46A302", 12, Over: true));
        to.Add(new(Circle(100, 100, 94.5f), null, lotus ? "#FFC800" : "#58CC02", 7, Over: true));
        if (lotus)
        {
            // Đóa sen ở chân khung
            to.Add(new("M100 160 C86 172 86 188 100 197 C114 188 114 172 100 160 Z M74 170 C70 186 82 198 100 197 C98 184 88 174 74 170 Z M126 170 C130 186 118 198 100 197 C102 184 112 174 126 170 Z", "#FF9EC4", "#D9588A", 2.5f, Over: true));
            to.Add(new(Circle(100, 7, 6) + Circle(7, 100, 5) + Circle(193, 100, 5), "#FFF0B8", "#E09A00", 2, Over: true));
        }
        else
        {
            to.Add(new("M100 197 C92 178 74 172 58 176 C62 192 82 200 100 197 Z M100 197 C108 178 126 172 142 176 C138 192 118 200 100 197 Z", "#7BE02B", "#46A302", 2.5f, Over: true));
            to.Add(new("M150 14 C164 10 176 18 178 30 C166 34 154 28 150 14 Z M50 14 C36 10 24 18 22 30 C34 34 46 28 50 14 Z", "#7BE02B", "#46A302", 2.5f, Over: true));
        }
    }

    private static string Circle(float x, float y, float r) => Oval(x, y, r, r);

    private static string Oval(float x, float y, float rx, float ry)
    {
        const float k = 0.5523f;
        return string.Create(CultureInfo.InvariantCulture,
            $"M{x - rx:0.##} {y:0.##} C{x - rx:0.##} {y - ry * k:0.##} {x - rx * k:0.##} {y - ry:0.##} {x:0.##} {y - ry:0.##} C{x + rx * k:0.##} {y - ry:0.##} {x + rx:0.##} {y - ry * k:0.##} {x + rx:0.##} {y:0.##} C{x + rx:0.##} {y + ry * k:0.##} {x + rx * k:0.##} {y + ry:0.##} {x:0.##} {y + ry:0.##} C{x - rx * k:0.##} {y + ry:0.##} {x - rx:0.##} {y + ry * k:0.##} {x - rx:0.##} {y:0.##} Z ");
    }
}
