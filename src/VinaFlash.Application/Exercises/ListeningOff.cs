using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Exercises;

/// <summary>Người học đang ở chỗ không nghe hoặc không nói được: bỏ các câu loại đó còn lại, không tính đúng cũng không tính sai.</summary>
public static class ListeningOff
{
    public static bool NeedsEars(ExerciseType type) => type is ExerciseType.ListenChoose or ExerciseType.ListenAndType;

    /// <summary>
    /// Danh sách câu sau khi bỏ câu nghe từ vị trí <paramref name="current"/> trở đi; câu đã làm giữ nguyên.
    /// Trả null nếu bỏ xong thì bài không còn câu nào để làm.
    /// </summary>
    public static IReadOnlyList<T>? Drop<T>(IReadOnlyList<T> exercises, int current, Func<T, ExerciseType> type) =>
        Drop(exercises, current, e => NeedsEars(type(e)));

    public static IReadOnlyList<T>? DropSpeaking<T>(IReadOnlyList<T> exercises, int current, Func<T, ExerciseType> type) =>
        Drop(exercises, current, e => type(e) == ExerciseType.Speaking);

    private static List<T>? Drop<T>(IReadOnlyList<T> exercises, int current, Func<T, bool> unwanted)
    {
        var left = exercises.Where((e, i) => i < current || !unwanted(e)).ToList();
        return left.Count == 0 ? null : left;
    }
}
