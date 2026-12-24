using VinaFlash.Application.Common;

namespace VinaFlash.Application.Compliance;

public sealed record AnonymizationResult(int Succeeded, int Failed);

public interface IComplianceService
{
    Task<PrivacyComplianceStatusDto> GetStatusAsync(Guid userId, CancellationToken ct = default);
    Task<Result<PrivacyComplianceStatusDto>> UpdateConsentsAndAgeGateAsync(Guid userId, UpdateConsentsRequest request, CancellationToken ct = default);
    Task<Result<UserDataExportDto>> ExportMyDataAsync(Guid userId, CancellationToken ct = default);
    Task<Result<PrivacyComplianceStatusDto>> RequestAccountDeletionAsync(Guid userId, RequestAccountDeletionRequest request, CancellationToken ct = default);
    Task<Result<PrivacyComplianceStatusDto>> CancelAccountDeletionAsync(Guid userId, CancellationToken ct = default);
    Task<int> ProcessDueAccountAnonymizationsAsync(CancellationToken ct = default);

    /// <summary>Xóa dữ liệu của mọi tài khoản đến hạn, mỗi tài khoản một transaction riêng.</summary>
    Task<AnonymizationResult> AnonymizeDueAccountsAsync(CancellationToken ct = default);
    PrivacyPolicyDocumentDto GetPolicyDocument();
}
