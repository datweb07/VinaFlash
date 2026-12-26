using System.ComponentModel.DataAnnotations;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Payments;

public sealed record TopUpPackageDto(Guid Id, string Name, int PriceVnd, int Gems);

/// <summary>Enabled = false thì app ẩn hẳn mục nạp. AgeRestricted thì hiện lời nhắn nhờ phụ huynh thay cho các gói.</summary>
public sealed record TopUpCatalogDto(bool Enabled, bool AgeRestricted, string? SupportContact, IReadOnlyList<TopUpPackageDto> Packages);

public sealed record CreatePaymentOrderRequest(Guid PackageId, [Required, StringLength(80, MinimumLength = 8)] string IdempotencyKey);

/// <summary>Thông tin chuyển khoản chỉ có khi đơn còn nhận tiền.</summary>
public sealed record PaymentTransferDto(
    string QrPayload,
    string BankName,
    string BankCode,
    string AccountNumber,
    string AccountName,
    long AmountVnd,
    string Content,
    string ReturnUrl);

public sealed record PaymentOrderDto(
    Guid Id,
    string Code,
    string PackageName,
    int AmountVnd,
    int Gems,
    PaymentOrderStatus Status,
    long ReceivedVnd,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? PaidAtUtc,
    int SecondsLeft,
    PaymentTransferDto? Transfer,
    ProductKind Kind = ProductKind.Gems,
    PlanTier Tier = PlanTier.Free,
    int DurationDays = 0);
