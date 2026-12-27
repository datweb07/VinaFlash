namespace VinaFlash.Application.Exercises;

/// <summary>Phím dùng được trong bài học trên máy có bàn phím.</summary>
public enum LessonKey { One, Two, Three, Four, Enter, Space, Escape }

public enum LessonAction { None, Pick, Check, Next, Replay, Leave }

/// <param name="Typing">Con trỏ đang ở trong ô nhập chữ: số và dấu cách phải vào ô đó.</param>
/// <param name="Choices">Số đáp án đang hiện; 0 khi câu này không phải trắc nghiệm.</param>
public readonly record struct LessonMoment(bool Typing, bool IsFinished, bool IsChecked, bool CanCheck, bool HasAudio, int Choices);

/// <summary>
/// Phím tắt trong bài học, dùng chung cho Windows, macOS, Linux và iPad gắn bàn phím:
/// 1 đến 4 chọn đáp án, Enter kiểm tra rồi đi tiếp, dấu cách nghe lại, Esc thoát (luôn hỏi trước).
/// </summary>
public static class LessonKeys
{
    /// <returns>Việc cần làm; <c>Choice</c> là vị trí đáp án khi việc đó là <see cref="LessonAction.Pick"/>.</returns>
    public static (LessonAction Action, int Choice) Resolve(LessonKey key, LessonMoment now)
    {
        if (now.IsFinished) return (key is LessonKey.Enter or LessonKey.Space ? LessonAction.Next : LessonAction.None, 0);
        switch (key)
        {
            case LessonKey.Escape:
                return (LessonAction.Leave, 0);
            case LessonKey.Enter:
                return (now.IsChecked ? LessonAction.Next : now.CanCheck ? LessonAction.Check : LessonAction.None, 0);
            case LessonKey.Space:
                return (!now.Typing && now.HasAudio ? LessonAction.Replay : LessonAction.None, 0);
            default:
                int choice = key - LessonKey.One;
                return !now.Typing && !now.IsChecked && choice < now.Choices ? (LessonAction.Pick, choice) : (LessonAction.None, 0);
        }
    }
}
