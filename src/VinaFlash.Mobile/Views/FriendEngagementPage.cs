using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Rewards;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

public sealed record GiftsData(
    List<GiftInboxItemDto> Inbox,
    List<GiftCatalogItemDto> Catalog,
    List<FriendSummaryDto> Friends,
    List<FriendStreakDto> Streaks,
    List<FriendsQuestDto> Quests);

/// <summary>Hộp quà, gửi quà, chuỗi chung và nhiệm vụ cùng bạn.</summary>
public sealed class FriendEngagementPage : VfDataPage<GiftsData>, IQueryAttributable
{
    private string _tab = "Inbox";
    private Guid? _recipient;
    private string _message = "msg_keep_going";
    private bool _busy;
    private GiftsData? _data;

    public FriendEngagementPage() : base(AppStrings.QuaVaChuoiChung, back: true)
    {
    }

    protected override string CacheName => "gifts";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("tab", out var tab) && tab?.ToString() is "Inbox" or "Send" or "Streaks" or "Quests")
        {
            _tab = tab.ToString()!;
        }

        if (query.TryGetValue("receiverId", out var id) && Guid.TryParse(id?.ToString(), out var receiver)) _recipient = receiver;
        query.Clear();
    }

    protected override async Task<Result<GiftsData>> FetchAsync()
    {
        var inbox = await Api.GetGiftInboxAsync();
        if (!inbox.IsSuccess)
        {
            return Result<GiftsData>.Failure(inbox.ErrorCode ?? "ERROR", inbox.UserMessage(AppStrings.KhongTaiDuocHopQua));
        }

        var catalog = await Api.GetGiftCatalogAsync();
        var friends = await Api.GetFriendsAsync();
        var streaks = await Api.GetFriendStreaksAsync();
        var quests = await Api.GetActiveFriendsQuestsAsync();
        return Result<GiftsData>.Success(new GiftsData(
            [.. inbox.Value ?? []], [.. catalog.Value ?? []], [.. friends.Value ?? []],
            [.. streaks.Value ?? []], [.. quests.Value ?? []]));
    }

    protected override IReadOnlyList<Func<View>> Rows(GiftsData data)
    {
        _data = data;
        Top = Segments(_tab, key =>
        {
            _tab = key;
            Redraw();
        }, ("Inbox", AppStrings.HopQua), ("Send", AppStrings.GuiQua), ("Streaks", AppStrings.ProfileStreak), ("Quests", AppStrings.TabQuests));

        return _tab switch
        {
            "Send" => SendRows(data),
            "Streaks" => StreakRows(data),
            "Quests" => QuestRows(data),
            _ => InboxRows(data)
        };
    }

    private void Redraw()
    {
        if (_data is not null) Append(_data);
    }

    private IReadOnlyList<Func<View>> InboxRows(GiftsData data)
    {
        if (data.Inbox.Count == 0) return [() => Note(AppStrings.HopQuaDangTrong, AppStrings.QuaBanBeGuiSeHien)];

        return data.Inbox.Select(gift => (Func<View>)(() =>
        {
            var views = new List<View>
            {
                Line(Picture(gift.Status == GiftStatus.Pending ? "chest_ready.png" : "chest_open.png", 48),
                    Column(Styled(string.Format(AppStrings.TuFormat, gift.GiftName, gift.SenderDisplayName), "VfHeading"), Styled(gift.MessageText, "VfCaption")))
            };
            if (gift.Status == GiftStatus.Pending) views.Add(Action(AppStrings.MoQua, () => OpenAsync(gift)));
            else views.Add(Styled(gift.Status == GiftStatus.Opened ? AppStrings.DaMo2 : AppStrings.DaHetHan, "VfLabel"));
            return Card([.. views]);
        })).ToList();
    }

    private IReadOnlyList<Func<View>> SendRows(GiftsData data)
    {
        if (data.Friends.Count == 0) return [() => Note(AppStrings.ChuaCoBanDeTang, AppStrings.KetBanTruocRoiQuayLai)];
        var friend = data.Friends.FirstOrDefault(f => f.UserId == _recipient) ?? data.Friends[0];

        var rows = new List<Func<View>>
        {
            () => Action(string.Format(AppStrings.NguoiNhanFormat, friend.DisplayName), () => ChooseRecipientAsync(data), ComponentTone.Neutral),
            () => Segments(_message, key =>
            {
                _message = key;
                Redraw();
            }, ("msg_keep_going", AppStrings.CoLen), ("msg_congrats", AppStrings.ChucMung), ("msg_good_luck", AppStrings.HocVui))
        };
        if (data.Catalog.Count == 0) rows.Add(() => Note(AppStrings.ChuaCoQuaDeGui, AppStrings.BanThuLaiSau));
        foreach (var gift in data.Catalog)
        {
            rows.Add(() => Card(
                Styled(gift.Name, "VfHeading"),
                Styled(gift.Description, "VfCaption"),
                Styled(gift.OwnedInInventory > 0 ? string.Format(AppStrings.DangCoTrongTuiGuiMienFormat, gift.OwnedInInventory) : string.Format(AppStrings.GiaXuFormat, gift.CostCoins), "VfLabel"),
                Action(AppStrings.GuiQuaNay, () => SendAsync(gift, friend), ComponentTone.Accent)));
        }

        return rows;
    }

    private IReadOnlyList<Func<View>> StreakRows(GiftsData data)
    {
        if (data.Streaks.Count == 0) return [() => Note(AppStrings.ChuaCoChuoiChung, AppStrings.KetBanVaCungHocMoi)];

        return data.Streaks.Select(streak => (Func<View>)(() =>
        {
            var views = new List<View>
            {
                Line(new AvatarBubble { DisplayName = streak.FriendDisplayName, Size = 40, Streak = streak.EffectiveStreak },
                    Column(Styled(streak.FriendDisplayName, "VfBody"), Styled(string.Format(AppStrings.KyLucNgayFormat, streak.LongestStreak), "VfCaption")),
                    Styled(string.Format(AppStrings.StreakDays, streak.EffectiveStreak), "VfHeading")),
                Styled(streak.StatusMessage, "VfCaption")
            };
            if (streak.CanNudgeNow) views.Add(Action(AppStrings.NhacNhe, () => NudgeAsync(streak.FriendUserId), ComponentTone.Neutral));
            return Card([.. views]);
        })).ToList();
    }

    private IReadOnlyList<Func<View>> QuestRows(GiftsData data)
    {
        var rows = new List<Func<View>>();
        if (data.Quests.Count == 0) rows.Add(() => Note(AppStrings.ChuaCoNhiemVuCungBan, AppStrings.ChonMotNguoiBanDeBat));

        foreach (var quest in data.Quests)
        {
            rows.Add(() =>
            {
                var views = new List<View>
                {
                    Styled(quest.Title, "VfHeading"),
                    new DualProgressBar { MyValue = quest.MyXp, PartnerValue = quest.PartnerXp, Target = quest.TargetXp, PartnerName = quest.PartnerDisplayName },
                    Styled(string.Format(AppStrings.ThuongMoiNguoiXuKimCuongFormat, quest.RewardCoins, quest.RewardGems), "VfCaption")
                };
                if (quest.IsCompleted && !quest.IsClaimed) views.Add(Action(AppStrings.NhanThuong, () => ClaimAsync(quest)));
                else if (quest.IsClaimed) views.Add(Styled(AppStrings.DaNhanThuong, "VfLabel"));
                return Card([.. views]);
            });
        }

        var partners = data.Quests.Select(q => q.PartnerUserId).ToHashSet();
        foreach (var friend in data.Friends.Where(f => !partners.Contains(f.UserId)))
        {
            rows.Add(() => Action(string.Format(AppStrings.LamCungFormat, friend.DisplayName),
                () => RunAsync(() => Api.StartWeeklyFriendsQuestAsync(friend.UserId), AppStrings.ChuaBatDauDuoc), ComponentTone.Neutral));
        }

        return rows;
    }

    private async Task ChooseRecipientAsync(GiftsData data)
    {
        // Thêm tên người dùng để hai bạn trùng tên vẫn chọn đúng người
        var labels = data.Friends.Select(f => $"{f.DisplayName} (@{f.Username})").ToList();
        string? picked = await Dialogs.ChooseAsync(AppStrings.GuiChoAi, labels);
        int index = picked is null ? -1 : labels.IndexOf(picked);
        if (index < 0) return;
        _recipient = data.Friends[index].UserId;
        Redraw();
    }

    private async Task OpenAsync(GiftInboxItemDto gift)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var result = await Api.OpenGiftAsync(gift.GiftId);
            if (!result.IsSuccess || result.Value is null)
            {
                await Dialogs.AlertAsync(AppStrings.ChuaMoDuocQua, result.UserMessage(AppStrings.KiemTraKetNoiRoiThu));
                return;
            }

            await Service<ILocalWalletRepository>().SaveSnapshotAsync(result.Value.Wallet);
            if (!result.Value.IsAlreadyOpened)
            {
                await Service<IRewardQueue>().EnqueueAsync(RewardEvent.GiftReceived(
                    title: result.Value.GiftName,
                    subtitle: string.Format(AppStrings.QuaTuFormat, gift.SenderDisplayName),
                    itemCode: gift.GiftCode,
                    quantity: result.Value.RewardAmount));
            }

            await ReloadAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task SendAsync(GiftCatalogItemDto gift, FriendSummaryDto friend)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            string cost = gift.OwnedInInventory > 0 ? AppStrings.Dung1MonDangCoTrong : string.Format(AppStrings.TruXuTuViFormat, gift.CostCoins);
            if (!await Dialogs.ConfirmAsync(AppStrings.XacNhanTangQua, string.Format(AppStrings.GuiToiFormat, gift.Name, friend.DisplayName, cost), AppStrings.GuiQua, AppStrings.Cancel))
            {
                return;
            }

            // Giữ khóa tới khi có kết quả dứt khoát, để gửi lại sau khi mất mạng không bị trừ hai lần
            var user = await Service<ITokenStorageService>().GetCachedUserAsync();
            string keyName = $"gift_key_{user?.Id:N}_{friend.UserId:N}_{gift.GiftCode}";
            string key = Preferences.Default.Get(keyName, string.Empty);
            if (key.Length == 0)
            {
                key = $"mobile_gift_{Guid.NewGuid():N}";
                Preferences.Default.Set(keyName, key);
            }

            var result = await Api.SendGiftAsync(new SendGiftRequest(friend.UserId, gift.GiftCode, _message, key, true));
            bool unknown = result.ErrorCode == "NETWORK_ERROR" || result.ErrorCode?.StartsWith("HTTP_5", StringComparison.Ordinal) == true;
            if (result.IsSuccess || !unknown) Preferences.Default.Remove(keyName);
            if (!result.IsSuccess)
            {
                await Dialogs.AlertAsync(AppStrings.ChuaGuiDuoc, unknown
                    ? AppStrings.MangChapChonBamGuiLai
                    : result.UserMessage(AppStrings.BanThuLaiSau));
                return;
            }

            await Dialogs.AlertAsync(AppStrings.DaGuiQua, string.Format(AppStrings.SeThayQuaTrongHopCuaFormat, friend.DisplayName));
            await ReloadAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task NudgeAsync(Guid friendId)
    {
        var result = await Api.NudgeFriendAsync(friendId);
        await Dialogs.AlertAsync(result.IsSuccess ? AppStrings.DaNhacBanAy : AppStrings.ChuaNhacDuoc,
            result.IsSuccess ? result.Value!.Message : result.UserMessage(AppStrings.BanThuLaiSauNhe));
        if (result.IsSuccess) await ReloadAsync();
    }

    private async Task ClaimAsync(FriendsQuestDto quest)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var result = await Api.ClaimFriendsQuestAsync(quest.QuestId);
            if (!result.IsSuccess || result.Value is null)
            {
                await Dialogs.AlertAsync(AppStrings.ChuaNhanDuocThuong, result.UserMessage(AppStrings.BanThuLaiSauNhe));
                return;
            }

            await Service<ILocalWalletRepository>().SaveSnapshotAsync(result.Value.Wallet);
            if (!result.Value.IsAlreadyClaimed)
            {
                await Service<IRewardQueue>().EnqueueAsync(RewardEvent.GiftReceived(
                    title: AppStrings.HoanThanhNhiemVuCungBan,
                    subtitle: string.Format(AppStrings.XuKimCuongFormat, result.Value.CoinsAwarded, result.Value.GemsAwarded),
                    itemCode: "friends_quest",
                    quantity: result.Value.CoinsAwarded));
            }

            await ReloadAsync();
        }
        finally
        {
            _busy = false;
        }
    }
}
