using VinaFlash.Application.Effects;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests;

/// <summary>Luật đứng sau các hiệu ứng: nhịp sóng ô từ, thang nốt thẻ nhớ, dải lịch chuỗi ngày, bỏ câu nghe, bảng âm.</summary>
public sealed class LessonDelightTests
{
    [Fact]
    public void Wave_StartsAtOnce_KeepsOrder_AndNeverDragsOn()
    {
        Assert.Equal(0, HopWave.DelayOf(0, 1));
        foreach (int count in new[] { 1, 2, 5, 12, 30 })
        {
            var delays = Enumerable.Range(0, count).Select(i => HopWave.DelayOf(i, count)).ToList();
            Assert.Equal(0, delays[0]);
            Assert.Equal(delays.Order(), delays);
            Assert.True(HopWave.Total(count) <= 1000, $"{count} ô: {HopWave.Total(count)} ms");
        }

        Assert.Equal(0, HopWave.Total(0));
    }

    [Fact]
    public void Recall_Climbs_StaysOnTop_AndFallsBackWhenForgotten()
    {
        var ladder = new RecallLadder();
        var heard = Enumerable.Range(0, 6).Select(_ => ladder.Next(true)).ToList();
        Assert.Equal([SoundEffect.Recall1, SoundEffect.Recall2, SoundEffect.Recall3, SoundEffect.Recall4, SoundEffect.Recall5, SoundEffect.Recall5], heard);
        Assert.Equal(SoundEffect.Forget, ladder.Next(false));
        Assert.Equal(0, ladder.Streak);
        Assert.Equal(SoundEffect.Recall1, ladder.Next(true));
    }

    private static IReadOnlyList<StreakBand> Bands(int[] studied, int[] frozen, out IReadOnlyList<CalendarCell> cells)
    {
        // Tháng 6/2026 bắt đầu đúng thứ Hai nên ngày n nằm ở ô n - 1
        DateOnly Day(int d) => new(2026, 6, d);
        cells = StreakCalendarGrid.Build(Day(1), studied.Select(Day).ToHashSet(), frozen.Select(Day).ToHashSet(), Day(30));
        return StreakBands.Of(cells);
    }

    [Fact]
    public void Bands_JoinNeighbours_ButNotAcrossRows()
    {
        var bands = Bands([3, 4, 7, 8], [5], out _);
        Assert.Equal(new StreakBand(false, true, false), bands[2]);
        Assert.Equal(new StreakBand(true, true, false), bands[3]);
        Assert.Equal(new StreakBand(true, false, false), bands[4]); // ngày dùng khiên vẫn nối chuỗi
        Assert.Equal(default, bands[5]);
        Assert.Equal(default, bands[6]); // Chủ nhật không nối sang thứ Hai hàng dưới
        Assert.Equal(default, bands[7]);
    }

    [Fact]
    public void PerfectWeek_NeedsSevenStudiedDays_WithoutShield()
    {
        Assert.All(Bands([1, 2, 3, 4, 5, 6, 7], [], out _).Take(7), b => Assert.True(b.IsPerfectWeek));
        Assert.All(Bands([1, 2, 3, 5, 6, 7], [4], out _), b => Assert.False(b.IsPerfectWeek));
        // Tuần vắt sang tháng sau chưa đủ bảy ngày trong lịch này
        Assert.All(Bands([29, 30], [], out _), b => Assert.False(b.IsPerfectWeek));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, 7)]
    [InlineData(41, 50)]
    [InlineData(364, 365)]
    [InlineData(365, 730)]
    [InlineData(800, 1095)]
    public void NextGoal_IsAlwaysAhead(int streak, int goal) => Assert.Equal(goal, StreakMonth.NextGoal(streak));

    [Fact]
    public void ListeningOff_DropsOnlyWhatIsLeft_AndNeverEmptiesTheLesson()
    {
        ExerciseType[] lesson = [ExerciseType.ListenChoose, ExerciseType.MultipleChoice, ExerciseType.ListenAndType, ExerciseType.WordOrder];
        Assert.Equal([ExerciseType.ListenChoose, ExerciseType.MultipleChoice, ExerciseType.WordOrder], ListeningOff.Drop(lesson, 2, t => t));
        Assert.Equal([ExerciseType.MultipleChoice, ExerciseType.WordOrder], ListeningOff.Drop(lesson, 0, t => t));
        Assert.Null(ListeningOff.Drop([ExerciseType.ListenChoose, ExerciseType.ListenAndType], 0, (ExerciseType t) => t));
    }

    [Fact]
    public void EverySpeechSound_IsUnique_AndCanBeCompared()
    {
        Assert.Equal(40, SpeechSounds.All.Count);
        Assert.Equal(40, SpeechSounds.All.Select(s => s.Symbol).Distinct().Count());
        Assert.Equal(40, SpeechSounds.All.Select(s => s.Word).Distinct().Count());
        Assert.All(SpeechSounds.All, s =>
        {
            Assert.NotEqual(s.Word, s.Rival);
            Assert.True(s.Tip.Length > 10, s.Symbol);
        });
    }

    [Fact]
    public void SoundProgress_StaysBetweenZeroAndThree_AndSurvivesSaving()
    {
        var progress = new SoundProgress();
        SpeechSound sheep = SpeechSounds.All[0], sit = SpeechSounds.All[1];
        progress.Record(sheep, false);
        Assert.Equal(0, progress.Of(sheep));
        for (int i = 0; i < 5; i++) progress.Record(sheep, true);
        progress.Record(sit, true);
        Assert.Equal(1, progress.Mastered);

        var back = SoundProgress.Parse(progress + ";lạ=2;hỏng;e=x");
        Assert.Equal(3, back.Of(sheep));
        Assert.Equal(1, back.Of(sit));
        Assert.Equal(progress.ToString(), back.ToString());
        Assert.Equal(0, SoundProgress.Parse(null).Mastered);
    }

    [Fact]
    public void SoundQuiz_AsksWeakSoundsFirst_AndPlaysBothWords()
    {
        var progress = new SoundProgress();
        foreach (var sound in SpeechSounds.All.Skip(5)) progress.Record(sound, true);
        var round = SoundQuiz.Build(progress, new Random(3));
        Assert.Equal(SoundQuiz.Length, round.Count);
        Assert.Equal(SpeechSounds.All.Take(5).Select(s => s.Symbol).Order(), round.Take(5).Select(q => q.Sound.Symbol).Order());
        Assert.Equal(round.Count, round.Select(q => q.Sound).Distinct().Count());

        var many = Enumerable.Range(0, 40).SelectMany(i => SoundQuiz.Build(progress, new Random(i))).ToList();
        Assert.All(many, q => Assert.Contains(q.Spoken, new[] { q.Sound.Word, q.Sound.Rival }));
        Assert.Contains(many, q => q.Spoken == q.Sound.Rival);
        Assert.Contains(many, q => q.Answer == 0);
        Assert.Contains(many, q => q.Answer == 1);
    }
}
