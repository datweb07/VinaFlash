using System.Text.Json;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner.Voice;
using VinaFlash.Application.Privacy;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Mobile.Services.Learner;

namespace VinaFlash.Mobile.Services;

/// <summary>Xóa bản sao dữ liệu trên máy sau khi tài khoản đã hết thời gian chờ xóa.</summary>
public sealed class LocalEraser(LocalDbContext db, ITokenStorageService tokens, IApiClient api, IDateTimeProvider clock, IHomeSnapshotService home)
{
    private const string Key = "vf_erase_after";

    /// <summary>Máy chủ vừa cho biết ngày xóa. Null là không có yêu cầu nào, hoặc đã hủy.</summary>
    public async Task HearAsync(DateTime? dueAtUtc)
    {
        if (await tokens.GetCachedUserAsync() is not { } user) return;
        if (dueAtUtc is { } due) Preferences.Default.Set(Key, new LocalErasure(user.Id, due.ToUniversalTime()).ToString());
        else if (Pending?.UserId == user.Id) Preferences.Default.Remove(Key);
    }

    /// <summary>Gọi lúc mở app và lúc quay lại app. Chưa tới ngày thì không làm gì.</summary>
    public async Task RunAsync()
    {
        if (Pending is not { } erasure) return;
        var step = erasure.Next(clock.UtcNow, (await tokens.GetCachedUserAsync())?.Id);
        if (step == LocalErasure.Step.Ask)
        {
            // Hỏi được nghĩa là tài khoản còn dùng. Mất mạng thì phiên vẫn nguyên, để lần sau
            if (await api.GetPrivacyStatusAsync() is { IsSuccess: true, Value: { } status })
            {
                await HearAsync(status.ScheduledAnonymizationAtUtc);
                return;
            }

            step = erasure.Next(clock.UtcNow, (await tokens.GetCachedUserAsync())?.Id);
        }

        if (step != LocalErasure.Step.Erase) return;
        foreach (var row in await db.ForgetAsync(erasure.UserId))
        {
            if (Clip(row.Json) is { File.Length: > 0 } clip) VoiceBoxStore.Discard(Path.GetFileName(clip.File));
        }

        MyAvatar.Forget(erasure.UserId);
        AiReporting.ForgetHidden();
        Preferences.Default.Remove(Key);
        if (await tokens.GetCachedUserAsync() is null) await home.ClearAsync();
    }

    private static LocalErasure? Pending => LocalErasure.Parse(Preferences.Default.Get<string?>(Key, null));

    private static VoiceClip? Clip(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<VoiceClip>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            return null; // dòng riêng của máy nhưng không phải bản thu
        }
    }
}
