using FluentValidation;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;

namespace VinaFlash.Application.Validators;

public sealed class UpdateUserRoleRequestValidator : AbstractValidator<UpdateUserRoleRequest>
{
    public UpdateUserRoleRequestValidator()
    {
        RuleFor(x => x.Role)
            .Must(r => r == AppRoles.User || r == AppRoles.Admin)
            .WithMessage($"Vai trò chỉ được là '{AppRoles.User}' hoặc '{AppRoles.Admin}'.");
    }
}

public sealed class UpsertCourseRequestValidator : AbstractValidator<UpsertCourseRequest>
{
    public UpsertCourseRequestValidator()
    {
        RuleFor(x => x.Slug)
            .NotEmpty().MaximumLength(120)
            .Matches("^[a-z0-9-]+$").WithMessage("Slug chỉ gồm chữ thường không dấu, số và dấu gạch ngang.");

        RuleFor(x => x.Title).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Level).NotEmpty().MaximumLength(50);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpsertUnitRequestValidator : AbstractValidator<UpsertUnitRequest>
{
    public UpsertUnitRequestValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpsertLessonRequestValidator : AbstractValidator<UpsertLessonRequest>
{
    public UpsertLessonRequestValidator()
    {
        RuleFor(x => x.UnitId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
        RuleFor(x => x.XpReward).InclusiveBetween(5, 200);
    }
}

public sealed class UpsertExerciseRequestValidator : AbstractValidator<UpsertExerciseRequest>
{
    public UpsertExerciseRequestValidator()
    {
        RuleFor(x => x.LessonId).NotEmpty();
        RuleFor(x => x.Prompt).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Explanation).MaximumLength(1000);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
        RuleFor(x => x)
            .Custom((req, ctx) =>
            {
                var (isValid, error) = ExercisePayloadValidator.Validate(req.Type, req.PayloadJson);
                if (!isValid)
                {
                    ctx.AddFailure(nameof(req.PayloadJson), error ?? "PayloadJson không hợp lệ.");
                }
            });
    }
}

public sealed class ReorderContentRequestValidator : AbstractValidator<ReorderContentRequest>
{
    private static readonly string[] AllowedTypes = ["course", "unit", "lesson", "exercise"];

    public ReorderContentRequestValidator()
    {
        RuleFor(x => x.EntityType)
            .Must(t => AllowedTypes.Contains(t?.ToLowerInvariant()))
            .WithMessage("EntityType phải là course, unit, lesson hoặc exercise.");

        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Danh sách sắp xếp không được rỗng.");
    }
}

public sealed class PresignMediaRequestValidator : AbstractValidator<PresignMediaRequest>
{
    public static readonly HashSet<string> AllowedImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp"
    };

    public static readonly HashSet<string> AllowedAudioTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "audio/mpeg", "audio/mp4", "audio/wav", "audio/ogg", "audio/webm"
    };

    public const long MaxImageBytes = 5 * 1024 * 1024;   // 5 MB
    public const long MaxAudioBytes = 15 * 1024 * 1024;  // 15 MB

    public PresignMediaRequestValidator()
    {
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContentType)
            .NotEmpty()
            .Must(ct => AllowedImageTypes.Contains(ct) || AllowedAudioTypes.Contains(ct))
            .WithMessage("Chỉ cho phép file ảnh (JPEG/PNG/WebP) hoặc âm thanh (MP3/MP4/WAV/OGG/WebM).");

        RuleFor(x => x.SizeBytes)
            .GreaterThan(0).WithMessage("Kích thước file phải lớn hơn 0.")
            .Must((req, size) =>
                AllowedImageTypes.Contains(req.ContentType)
                    ? size <= MaxImageBytes
                    : size <= MaxAudioBytes)
            .WithMessage("Ảnh tối đa 5 MB, file âm thanh tối đa 15 MB.");
    }
}

public sealed class UpsertAchievementRequestValidator : AbstractValidator<UpsertAchievementRequest>
{
    public UpsertAchievementRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(80)
            .Matches("^[A-Z0-9_]+$").WithMessage("Code chỉ gồm chữ in hoa, số và dấu gạch dưới.");
        RuleFor(x => x.Title).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.IconName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Threshold).GreaterThan(0);
    }
}
