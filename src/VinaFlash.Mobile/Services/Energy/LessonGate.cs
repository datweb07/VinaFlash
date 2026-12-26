using VinaFlash.Application.Energy;

namespace VinaFlash.Mobile.Services.Energy;

/// <summary>Mọi lối vào bài học đi qua đây: trả năng lượng đúng một lần, hết thì mở bảng gợi ý thay vì vào bài.</summary>
public sealed class LessonGate(IEnergyClient energy)
{
    private readonly Dictionary<Guid, LessonPass> _passes = [];
    private bool _entering;

    /// <summary>Vé vừa trả ở cửa; lấy ra là hết.</summary>
    public LessonPass? Take(Guid lessonId) => _passes.Remove(lessonId, out var pass) ? pass : null;

    /// <param name="lessonId">Bài muốn vào.</param>
    /// <param name="paid">Cảnh năng lượng bay từ bình ra nút, chỉ gọi khi có trừ thật.</param>
    public async Task<bool> EnterAsync(Guid lessonId, Func<LessonPass, Task>? paid = null)
    {
        if (_entering) return false;
        _entering = true;
        try
        {
            var pass = await energy.StartLessonAsync(lessonId);
            if (!pass.Allowed)
            {
                await EnergySheet.ShowAsync(ranOut: true);
                return false;
            }

            if (pass.Charged > 0 && paid is not null) await paid(pass);
            _passes[lessonId] = pass;
            try
            {
                await Shell.Current.GoToAsync($"lessonplayer?lessonId={lessonId}");
                return true;
            }
            catch
            {
                if (Take(lessonId) is { Charged: > 0 }) await energy.RefundAsync(lessonId);
                throw;
            }
        }
        finally
        {
            _entering = false;
        }
    }
}
