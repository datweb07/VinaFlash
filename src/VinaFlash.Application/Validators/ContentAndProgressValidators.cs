using System.Text.Json;
using FluentValidation;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Exercises;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Validators;

public sealed class SubmitLessonAttemptRequestValidator : AbstractValidator<SubmitLessonAttemptRequest>
{
    public SubmitLessonAttemptRequestValidator()
    {
        RuleFor(x => x.AttemptId)
            .NotEmpty().WithMessage("AttemptId không được rỗng (cần sinh Guid từ client để đảm bảo idempotent).");

        RuleFor(x => x.LessonId)
            .NotEmpty().WithMessage("LessonId không được rỗng.");

        RuleFor(x => x.TotalQuestions)
            .InclusiveBetween(1, 200).WithMessage("Tổng số câu hỏi phải từ 1 đến 200.");

        RuleFor(x => x.CorrectCount)
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(x => x.TotalQuestions)
            .WithMessage("Số câu đúng không hợp lệ.");

        RuleFor(x => x.WrongCount)
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(x => x.TotalQuestions * 5)
            .WithMessage("Số câu sai không hợp lệ.");

        RuleFor(x => x.DurationSeconds)
            .InclusiveBetween(1, 7200).WithMessage("Thời gian hoàn thành bài học không hợp lệ (1 - 7200 giây).");

        RuleFor(x => x.MissedExerciseIds)
            .Must(ids => ids is null || ids.Count <= 200).WithMessage("Danh sách câu sai quá dài.");
    }
}

public sealed class UpdateLearningPreferencesRequestValidator : AbstractValidator<UpdateLearningPreferencesRequest>
{
    private static readonly int[] AllowedDailyGoals = [10, 20, 30, 50, 100];

    public UpdateLearningPreferencesRequestValidator()
    {
        RuleFor(x => x.DailyGoalXp)
            .Must(g => AllowedDailyGoals.Contains(g))
            .WithMessage("Mục tiêu ngày phải là một trong các mức: 10, 20, 30, 50 hoặc 100 XP.");

        RuleFor(x => x.TimeZoneId)
            .NotEmpty().MaximumLength(100);
    }
}

/// <summary>
/// Kiểm tra tính hợp lệ của Exercise.PayloadJson theo từng ExerciseType.
/// Dùng ở cả Seed, Admin CRUD và Publish check.
/// </summary>
public static class ExercisePayloadValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static (bool IsValid, string? Error) Validate(ExerciseType type, string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return (false, "PayloadJson không được rỗng.");
        }

        try
        {
            switch (type)
            {
                case ExerciseType.MultipleChoice:
                {
                    var p = JsonSerializer.Deserialize<MultipleChoicePayload>(payloadJson, JsonOptions);
                    if (p is null || p.Options is null || p.Options.Count < 2)
                        return (false, "MultipleChoice cần ít nhất 2 lựa chọn.");
                    if (p.CorrectIndex < 0 || p.CorrectIndex >= p.Options.Count)
                        return (false, "CorrectIndex vượt ngoài phạm vi danh sách lựa chọn.");
                    return (true, null);
                }

                case ExerciseType.TranslateEnToVi:
                case ExerciseType.TranslateViToEn:
                {
                    var p = JsonSerializer.Deserialize<TranslatePayload>(payloadJson, JsonOptions);
                    if (p is null || string.IsNullOrWhiteSpace(p.SourceText))
                        return (false, "Translate cần SourceText.");
                    if (p.AcceptedAnswers is null || p.AcceptedAnswers.Count == 0 || p.AcceptedAnswers.Any(string.IsNullOrWhiteSpace))
                        return (false, "Translate cần ít nhất 1 đáp án chấp nhận được.");
                    return (true, null);
                }

                case ExerciseType.WordOrder:
                {
                    var p = JsonSerializer.Deserialize<WordOrderPayload>(payloadJson, JsonOptions);
                    if (p is null || string.IsNullOrWhiteSpace(p.SourceText))
                        return (false, "WordOrder cần SourceText.");
                    if (p.CorrectTokens is null || p.CorrectTokens.Count < 2)
                        return (false, "WordOrder cần ít nhất 2 từ trong CorrectTokens.");
                    return (true, null);
                }

                case ExerciseType.FillBlank:
                {
                    var p = JsonSerializer.Deserialize<FillBlankPayload>(payloadJson, JsonOptions);
                    if (p is null || string.IsNullOrWhiteSpace(p.SentenceWithBlank) || !p.SentenceWithBlank.Contains("___"))
                        return (false, "FillBlank cần SentenceWithBlank chứa ký hiệu chỗ trống '___'.");
                    if (p.AcceptedAnswers is null || p.AcceptedAnswers.Count == 0)
                        return (false, "FillBlank cần ít nhất 1 đáp án chấp nhận được.");
                    return (true, null);
                }

                case ExerciseType.ListenAndType:
                {
                    var p = JsonSerializer.Deserialize<ListenAndTypePayload>(payloadJson, JsonOptions);
                    if (p is null || string.IsNullOrWhiteSpace(p.TtsText))
                        return (false, "ListenAndType cần TtsText.");
                    if (p.AcceptedAnswers is null || p.AcceptedAnswers.Count == 0)
                        return (false, "ListenAndType cần ít nhất 1 đáp án chấp nhận được.");
                    return (true, null);
                }

                case ExerciseType.ListenChoose:
                {
                    var p = JsonSerializer.Deserialize<ListenChoosePayload>(payloadJson, JsonOptions);
                    if (p is null || string.IsNullOrWhiteSpace(p.TtsText))
                        return (false, "ListenChoose cần TtsText.");
                    if (p.Options is null || p.Options.Count < 2 || p.CorrectIndex < 0 || p.CorrectIndex >= p.Options.Count)
                        return (false, "ListenChoose cần ít nhất 2 lựa chọn và CorrectIndex hợp lệ.");
                    return (true, null);
                }

                case ExerciseType.MatchPairs:
                {
                    var p = JsonSerializer.Deserialize<MatchPairsPayload>(payloadJson, JsonOptions);
                    if (p is null || p.Pairs is null || p.Pairs.Count < 2)
                        return (false, "MatchPairs cần ít nhất 2 cặp từ.");
                    if (p.Pairs.Any(pair => string.IsNullOrWhiteSpace(pair.Left) || string.IsNullOrWhiteSpace(pair.Right)))
                        return (false, "Mỗi cặp từ MatchPairs phải có đủ Left và Right.");
                    return (true, null);
                }

                case ExerciseType.Speaking:
                {
                    var p = JsonSerializer.Deserialize<SpeakingPayload>(payloadJson, JsonOptions);
                    if (p is null || string.IsNullOrWhiteSpace(p.TargetSentence))
                        return (false, "Speaking cần TargetSentence.");
                    if (p.TargetSentence.Trim().Length > 300)
                        return (false, "TargetSentence không được vượt quá 300 ký tự.");
                    if (p.MaxDurationSeconds is < 3 or > 60)
                        return (false, "MaxDurationSeconds phải nằm trong khoảng 3 - 60 giây.");
                    if (p.PassScoreThreshold is < 30.0 or > 100.0)
                        return (false, "PassScoreThreshold phải nằm trong khoảng 30 - 100%.");
                    return (true, null);
                }

                case ExerciseType.ErrorCorrection:
                {
                    var p = JsonSerializer.Deserialize<ErrorCorrectionPayload>(payloadJson, JsonOptions);
                    if (p is null || string.IsNullOrWhiteSpace(p.IncorrectSentence))
                        return (false, "ErrorCorrection cần IncorrectSentence.");
                    if (p.AcceptedCorrections is null || p.AcceptedCorrections.Count == 0 || p.AcceptedCorrections.Any(string.IsNullOrWhiteSpace))
                        return (false, "ErrorCorrection cần ít nhất 1 câu sửa đúng.");
                    return (true, null);
                }

                case ExerciseType.GuidedTranslation:
                {
                    var p = JsonSerializer.Deserialize<GuidedTranslationPayload>(payloadJson, JsonOptions);
                    if (p is null || string.IsNullOrWhiteSpace(p.SourceTextVi))
                        return (false, "GuidedTranslation cần SourceTextVi.");
                    if (p.AcceptedAnswers is null || p.AcceptedAnswers.Count == 0 || p.AcceptedAnswers.Any(string.IsNullOrWhiteSpace))
                        return (false, "GuidedTranslation cần ít nhất 1 đáp án chấp nhận được.");
                    return (true, null);
                }

                default:
                    return (false, $"ExerciseType '{type}' không được hỗ trợ.");
            }
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Trace.WriteLine(ex);
            return (false, "Nội dung bài tập chưa đúng định dạng.");
        }
    }
}
