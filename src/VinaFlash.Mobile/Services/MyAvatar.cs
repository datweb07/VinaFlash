using System.Text.Json;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Interfaces;

namespace VinaFlash.Mobile.Services;

/// <summary>Ảnh đại diện của người đang dùng máy, nhớ lại để mọi trang vẽ được ngay cả khi mất mạng.</summary>
public sealed class MyAvatar(ITokenStorageService tokens, IApiClient api)
{
    private Guid _asked;

    public event Action? Changed;

    /// <summary>null là khách.</summary>
    public AvatarConfigDto? Current { get; private set; }

    /// <summary>Đọc bản đã nhớ; mỗi lần mở app hỏi máy chủ một lần để theo kịp máy khác.</summary>
    public async Task RefreshAsync()
    {
        try
        {
            var user = await tokens.GetCachedUserAsync();
            if (user is null || string.IsNullOrWhiteSpace(await tokens.GetAccessTokenAsync()))
            {
                Show(null);
                return;
            }

            Show(Read(user.Id) ?? AvatarDefaults.For(user.Id));
            if (_asked == user.Id) return;
            _asked = user.Id;
            if ((await api.GetMyCharacterProfileAsync()).Value is { } profile) Save(user.Id, profile.Avatar);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    /// <summary>Vừa đổi đồ hoặc vừa tải hồ sơ: mọi nơi đang hiện ảnh của tôi đổi theo ngay.</summary>
    public async Task SaveAsync(AvatarConfigDto avatar)
    {
        if (await tokens.GetCachedUserAsync() is { } user) Save(user.Id, avatar);
    }

    private void Save(Guid user, AvatarConfigDto avatar)
    {
        Preferences.Default.Set(Key(user), JsonSerializer.Serialize(avatar));
        Show(avatar);
    }

    public static void Forget(Guid user) => Preferences.Default.Remove(Key(user));

    private void Show(AvatarConfigDto? avatar)
    {
        if (Current == avatar) return;
        Current = avatar;
        MainThread.BeginInvokeOnMainThread(() => Changed?.Invoke());
    }

    private static AvatarConfigDto? Read(Guid user)
    {
        try
        {
            return Preferences.Default.Get<string?>(Key(user), null) is { Length: > 0 } json ? JsonSerializer.Deserialize<AvatarConfigDto>(json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Key(Guid user) => $"my_avatar_{user:N}";
}
