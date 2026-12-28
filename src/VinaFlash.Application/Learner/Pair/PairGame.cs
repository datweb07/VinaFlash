namespace VinaFlash.Application.Learner.Pair;

/// <summary>Một bức tranh ghép từ năm chi tiết. Hai tranh gần giống nhau chỉ khác một chi tiết.</summary>
public sealed record Scene(int Sky, int House, int Tree, int Animal, int Balloons)
{
    public int this[int part] => part switch { 0 => Sky, 1 => House, 2 => Tree, 3 => Animal, _ => Balloons };

    public Scene With(int part, int value) => part switch
    {
        0 => this with { Sky = value }, 1 => this with { House = value }, 2 => this with { Tree = value }, 3 => this with { Animal = value }, _ => this with { Balloons = value }
    };
}

/// <param name="Say">Câu mồi, chỗ trống là ba chấm.</param>
/// <param name="Values">Các cách điền, theo đúng thứ tự giá trị của chi tiết.</param>
public sealed record ScenePart(string Name, string Say, IReadOnlyList<string> Values, IReadOnlyList<string> Vietnamese);

public static class PairGame
{
    public const int Rounds = 6;

    public static readonly IReadOnlyList<ScenePart> Parts =
    [
        new("the weather", "It is ...", ["sunny", "raining", "night"], ["trời nắng", "trời mưa", "ban đêm"]),
        new("the house", "The house is ...", ["red", "blue", "yellow"], ["nhà màu đỏ", "nhà màu xanh dương", "nhà màu vàng"]),
        new("the tree", "The tree is on the ...", ["left", "right"], ["cây ở bên trái", "cây ở bên phải"]),
        new("the animal", "There is a ...", ["cat", "dog", "bird"], ["có con mèo", "có con chó", "có con chim"]),
        new("the balloons", "I can see ...", ["one balloon", "two balloons", "three balloons"], ["một quả bóng bay", "hai quả bóng bay", "ba quả bóng bay"])
    ];

    /// <summary>Bốn tranh: tranh đúng và ba tranh, mỗi tranh khác đúng một chi tiết và không trùng chi tiết khác.</summary>
    public static (IReadOnlyList<Scene> Options, int Answer) Round(Random random)
    {
        var target = new Scene(random.Next(3), random.Next(3), random.Next(2), random.Next(3), random.Next(3));
        var options = Enumerable.Range(0, Parts.Count).OrderBy(_ => random.Next()).Take(3)
            .Select(part => target.With(part, (target[part] + 1 + random.Next(Parts[part].Values.Count - 1)) % Parts[part].Values.Count))
            .Append(target).OrderBy(_ => random.Next()).ToList();
        return (options, options.IndexOf(target));
    }

    public static string English(ScenePart part, int value) => part.Say.Replace("...", part.Values[value] + ".");

    /// <summary>Lời tả bằng tiếng Việt cho người dùng trình đọc màn hình.</summary>
    public static string Vietnamese(Scene scene) => string.Join(", ", Parts.Select((p, i) => p.Vietnamese[scene[i]]));
}
