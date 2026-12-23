using FluentValidation;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Social;

/// <summary>
/// Chính sách quyền riêng tư & quy tắc an toàn xã hội thuần Application (0 dependency DB/UI).
/// Nguyên tắc: Mặc định riêng tư, chặn thì ẩn hoàn toàn 2 chiều, không cho dò tìm theo email.
/// </summary>
public static class SocialPrivacyPolicy
{
    public static (Guid UserAId, Guid UserBId) NormalizePair(Guid user1, Guid user2)
    {
        return user1.CompareTo(user2) <= 0 ? (user1, user2) : (user2, user1);
    }

    public static bool CanViewProfile(
        Guid viewerId,
        Guid targetUserId,
        ProfileVisibility targetVisibility,
        bool isBlockedEitherWay,
        bool isFriend)
    {
        // Quy tắc sắt: đã chặn (bất kể ai chặn ai) thì ẩn hoàn toàn 2 chiều
        if (isBlockedEitherWay)
        {
            return false;
        }

        if (viewerId == targetUserId)
        {
            return true;
        }

        return targetVisibility switch
        {
            ProfileVisibility.Public => true,
            ProfileVisibility.FriendsOnly => isFriend,
            ProfileVisibility.Private => false,
            _ => false
        };
    }

    /// <summary>
    /// Chặn hành vi dò danh sách email người dùng (enumeration attack).
    /// </summary>
    public static bool IsLikelyEmailQuery(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return false;
        return query.Contains('@', StringComparison.Ordinal);
    }
}

public sealed class CreateUserReportRequestValidator : AbstractValidator<CreateUserReportRequest>
{
    public CreateUserReportRequestValidator()
    {
        RuleFor(x => x.ReportedUserId)
            .NotEmpty()
            .WithMessage("Thiếu mã người dùng bị báo cáo.");

        RuleFor(x => x.Details)
            .MaximumLength(500)
            .WithMessage("Mô tả báo cáo tối đa 500 ký tự.");
    }
}
