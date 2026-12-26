namespace VinaFlash.Application.Common;

/// <summary>Để nơi xử lý chung biết việc có thành công không mà không cần biết kiểu trả về.</summary>
public interface IOutcome
{
    bool IsSuccess { get; }
}

public sealed record Result<T>(bool IsSuccess, T? Value, string? ErrorCode, string? ErrorMessage) : IOutcome
{
    public static Result<T> Success(T value) => new(true, value, null, null);
    public static Result<T> Failure(string errorCode, string errorMessage) => new(false, default, errorCode, errorMessage);
}
