namespace VinaFlash.Application.Effects;

/// <summary>Phần thưởng máy chủ đã xác nhận trong rương.</summary>
public sealed record ChestLoot(int Coins, int Gems, string? ItemName = null, string? ItemIcon = null);

/// <summary>Số trong ví đang hiện trên màn hình, trước khi nhận thưởng.</summary>
public sealed record ChestWallet(int Coins, int Gems);

/// <summary>Chia phần thưởng thành vài hạt bay về ví: mỗi hạt chạm ví thì số ví nhảy một nấc, hạt cuối ra đúng tổng.</summary>
public static class CoinFlight
{
    public const int MaxPieces = 6;

    public static IReadOnlyList<int> Steps(int from, int amount)
    {
        if (amount <= 0) return [];
        int pieces = Math.Min(amount, MaxPieces);
        return [.. Enumerable.Range(1, pieces).Select(i => from + (int)Math.Round((double)amount * i / pieces))];
    }
}
