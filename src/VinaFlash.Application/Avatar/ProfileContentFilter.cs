using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FluentValidation;
using VinaFlash.Domain.Entities;

namespace VinaFlash.Application.Avatar;

/// <summary>
/// Bộ lọc nội dung an toàn cho tên hiển thị & username (tiếng Việt + tiếng Anh + chống giả mạo quản trị viên),
/// sinh mã kết bạn an toàn và ước lượng khoảng trình độ CEFR.
/// </summary>
public static partial class ProfileContentFilter
{
    private static readonly string[] BannedSubstrings =
    [
        "admin", "administrator", "moderator", "support_official", "vinaflash_official",
        "system", "root", "staff",
        "fuck", "shit", "bitch", "cunt", "dick", "porn", "sex",
        "ditme", "dmm", "vcl", "vkl", "cc", "clmm", "lon", "buoi", "cac", "nguoc", "matday"
    ];

    private static readonly string[] ExactBannedTokens =
    [
        "mod", "gm", "dm", "vl", "cl", "dkm", "deo", "du"
    ];

    private const string FriendCodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    [GeneratedRegex(@"^[a-z0-9_]{3,24}$", RegexOptions.Compiled)]
    private static partial Regex UsernameRegex();

    [GeneratedRegex(@"[^a-z0-9\s_]", RegexOptions.Compiled)]
    private static partial Regex NonAlphaNumRegex();

    public static bool IsCleanDisplayName(string? displayName, out string? reason)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            reason = "Tên hiển thị không được để trống.";
            return false;
        }

        string trimmed = displayName.Trim();
        if (trimmed.Length is < 2 or > 40)
        {
            reason = "Tên hiển thị phải từ 2 đến 40 ký tự.";
            return false;
        }

        if (ContainsProhibitedTerms(trimmed))
        {
            reason = "Tên hiển thị chứa từ ngữ không phù hợp hoặc giả mạo quản trị viên.";
            return false;
        }

        reason = null;
        return true;
    }

    public static bool IsValidUsername(string? username, out string? reason)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            reason = "Tên người dùng không được để trống.";
            return false;
        }

        string normalized = username.Trim().ToLowerInvariant();
        if (!UsernameRegex().IsMatch(normalized))
        {
            reason = "Tên người dùng chỉ gồm 3-24 ký tự chữ thường (a-z), số (0-9) và dấu gạch dưới (_).";
            return false;
        }

        if (ContainsProhibitedTerms(normalized))
        {
            reason = "Tên người dùng chứa từ khóa bị cấm hoặc trùng với tên hệ thống.";
            return false;
        }

        reason = null;
        return true;
    }

    public static bool ContainsProhibitedTerms(string input)
    {
        string ascii = RemoveVietnameseDiacritics(input).ToLowerInvariant();
        string cleaned = NonAlphaNumRegex().Replace(ascii, " ");
        string compact = cleaned.Replace(" ", string.Empty).Replace("_", string.Empty);

        foreach (var bad in BannedSubstrings)
        {
            if (bad.Length >= 4 && compact.Contains(bad, StringComparison.Ordinal))
            {
                return true;
            }
        }

        var tokens = cleaned.Split([' ', '_'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens)
        {
            if (ExactBannedTokens.Contains(token, StringComparer.Ordinal) ||
                BannedSubstrings.Contains(token, StringComparer.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Sinh mã kết bạn 8 ký tự định dạng XXXX-XXXX (bỏ 0/O/1/I/L để người dùng đọc/gõ không nhầm).
    /// </summary>
    public static string GenerateFriendCode()
    {
        Span<char> chars = stackalloc char[9];
        for (int i = 0; i < 9; i++)
        {
            if (i == 4)
            {
                chars[i] = '-';
                continue;
            }

            int idx = RandomNumberGenerator.GetInt32(FriendCodeAlphabet.Length);
            chars[i] = FriendCodeAlphabet[idx];
        }

        return new string(chars);
    }

    /// <summary>
    /// Ước lượng khoảng trình độ hiển thị trên hồ sơ (lưu ý: chỉ là ước lượng theo tiến độ, không phải chứng chỉ).
    /// </summary>
    public static string EstimateCefrBand(int totalXp) => totalXp switch
    {
        >= 3000 => "B2 (Trên trung cấp • Ước lượng)",
        >= 1500 => "B1 (Trung cấp • Ước lượng)",
        >= 500 => "A2 (Sơ trung cấp • Ước lượng)",
        >= 100 => "A1 (Cơ bản • Ước lượng)",
        _ => "A0 (Mới bắt đầu)"
    };

    private static string RemoveVietnameseDiacritics(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c switch
                {
                    'đ' => 'd',
                    'Đ' => 'D',
                    _ => c
                });
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}

public sealed class UpdateProfileCustomizationRequestValidator : AbstractValidator<UpdateProfileCustomizationRequest>
{
    public UpdateProfileCustomizationRequestValidator()
    {
        RuleFor(x => x.DisplayName)
            .Must((req, name, ctx) =>
            {
                if (ProfileContentFilter.IsCleanDisplayName(name, out var reason))
                    return true;
                ctx.MessageFormatter.AppendArgument("Reason", reason ?? "Tên hiển thị không hợp lệ.");
                return false;
            })
            .WithMessage("{Reason}");

        RuleFor(x => x.Username)
            .Must((req, username, ctx) =>
            {
                if (ProfileContentFilter.IsValidUsername(username, out var reason))
                    return true;
                ctx.MessageFormatter.AppendArgument("Reason", reason ?? "Tên người dùng không hợp lệ.");
                return false;
            })
            .WithMessage("{Reason}");

        RuleFor(x => x.ShowcasedAchievementIds)
            .NotNull()
            .Must(ids => ids.Count <= UserProfileCustomization.MaxShowcasedBadges)
            .WithMessage($"Chỉ được chọn tối đa {UserProfileCustomization.MaxShowcasedBadges} huy hiệu/huân chương trưng bày.")
            .Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("Không được chọn trùng cùng một huy hiệu trưng bày.");
    }
}
