using System.Security.Cryptography;
using System.Text;

namespace VinaFlash.Application.Common;

/// <summary>
/// Chuỗi bí mật app tự tạo cho một lượt đăng nhập Google. Máy chủ chỉ biết dạng băm lúc bắt đầu, và đòi chuỗi gốc lúc kết thúc.
/// </summary>
public sealed record GoogleProof(string Verifier, string Challenge)
{
    public static GoogleProof Create()
    {
        string verifier = Encode(RandomNumberGenerator.GetBytes(32));
        return new(verifier, ChallengeOf(verifier));
    }

    public static string ChallengeOf(string verifier) => Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
