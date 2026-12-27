using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Avatar;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.ViewModels;

public sealed partial class AvatarLayerTabItem : ObservableObject
{
    public AvatarLayerType Layer { get; init; }
    public string Title { get; init; } = string.Empty;

    [ObservableProperty]
    private bool _isSelected;

    public ComponentTone Tone => IsSelected ? ComponentTone.Accent : ComponentTone.Neutral;
    partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(Tone));
}

public sealed partial class WardrobePartCardItem : ObservableObject
{
    public AvatarPartDto Part { get; init; } = null!;
    public string Code => Part.Code;
    public string Name => Part.Name;
    public bool IsUnlocked => Part.IsUnlocked;
    public string StatusBadge => Part.IsUnlocked ? AppStrings.DaMo2 : AppStrings.CuaHang;

    /// <summary>Nhân vật đang mặc thử món này, để chọn bằng mắt chứ không phải đọc tên.</summary>
    public AvatarConfigDto Look { get; init; } = null!;

    [ObservableProperty]
    private bool _isSelected;

    public Color BorderColor => IsSelected
        ? ThemeTokenHelper.Themed("Secondary")
        : ThemeTokenHelper.Themed("Border");

    partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(BorderColor));
}

public sealed partial class SelectableBadgeItem : ObservableObject
{
    public ShowcasedBadgeDto Badge { get; init; } = null!;
    public Guid AchievementId => Badge.AchievementId;
    public string Title => Badge.Title;

    [ObservableProperty]
    private bool _isSelected;

    public ComponentTone Tone => IsSelected ? ComponentTone.Accent : ComponentTone.Neutral;
    partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(Tone));
}

public sealed partial class CharacterViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ITokenStorageService _tokenStorage;
    private readonly IRewardQueue _rewardQueue;
    private readonly MyAvatar _mine;
    private readonly ISoundEffectService _sound;

    private AvatarWardrobeDto? _wardrobe;
    private AvatarConfigDto _savedAvatar = new("bg_sky", "body_hoodie_green", "face_happy", "hair_short_dark", "hat_none", "acc_none", "frame_none");
    private AvatarConfigDto _previewAvatar = new("bg_sky", "body_hoodie_green", "face_happy", "hair_short_dark", "hat_none", "acc_none", "frame_none");

    public AvatarCanvasDrawable PreviewDrawable { get; } = new();
    public event Action? RequestPreviewInvalidate;

    [ObservableProperty]
    private bool _isOfflineOrGuest;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _hasUnsavedAvatarChanges;

    [ObservableProperty]
    private bool _previewHasLockedPart;

    // Thông tin hồ sơ nhân vật
    [ObservableProperty]
    private string _displayNameInput = string.Empty;

    [ObservableProperty]
    private string _usernameInput = string.Empty;

    [ObservableProperty]
    private string _friendCodeText = "----";

    [ObservableProperty]
    private string _joinedDateText = string.Empty;

    [ObservableProperty]
    private string _cefrBandText = AppStrings.A0MoiBatDau;

    [ObservableProperty]
    private string _statsSummaryText = AppStrings.T0XpChuoi0Ngay0;

    [ObservableProperty]
    private string _selectedTitleCode = "title_learner";

    [ObservableProperty]
    private AvatarLayerType _activeLayer = AvatarLayerType.Background;

    public ObservableCollection<AvatarLayerTabItem> LayerTabs { get; } = new();
    public ObservableCollection<WardrobePartCardItem> VisibleParts { get; } = new();
    public ObservableCollection<ProfileTitleDto> AvailableTitles { get; } = new();
    public ObservableCollection<SelectableBadgeItem> UnlockedBadges { get; } = new();

    public bool HasUnlockedBadges => UnlockedBadges.Count > 0;
    public bool CanSaveAvatar => HasUnsavedAvatarChanges && !PreviewHasLockedPart && !IsOfflineOrGuest;

    public CharacterViewModel(
        IApiClient apiClient,
        ITokenStorageService tokenStorage,
        IRewardQueue rewardQueue,
        MyAvatar mine,
        ISoundEffectService sound)
    {
        _apiClient = apiClient;
        _tokenStorage = tokenStorage;
        _rewardQueue = rewardQueue;
        _mine = mine;
        _sound = sound;
        Title = AppStrings.NhanVatHoSo;

        var layers = new (AvatarLayerType Layer, string Name)[]
        {
            (AvatarLayerType.Background, AppStrings.Nen),
            (AvatarLayerType.Body, AppStrings.Ao),
            (AvatarLayerType.Face, AppStrings.Mat),
            (AvatarLayerType.Hair, AppStrings.Toc),
            (AvatarLayerType.Hat, AppStrings.Mu),
            (AvatarLayerType.Accessory, AppStrings.PhuKien),
            (AvatarLayerType.Frame, AppStrings.KhungAnh)
        };

        foreach (var (layer, name) in layers)
        {
            LayerTabs.Add(new AvatarLayerTabItem { Layer = layer, Title = name, IsSelected = layer == AvatarLayerType.Background });
        }
    }

    partial void OnHasUnsavedAvatarChangesChanged(bool value) => OnPropertyChanged(nameof(CanSaveAvatar));
    partial void OnPreviewHasLockedPartChanged(bool value) => OnPropertyChanged(nameof(CanSaveAvatar));
    partial void OnIsOfflineOrGuestChanged(bool value) => OnPropertyChanged(nameof(CanSaveAvatar));

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = string.Empty;
        IsOfflineOrGuest = false;

        try
        {
            var token = await _tokenStorage.GetAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
            {
                IsOfflineOrGuest = true;
                StatusMessage = AppStrings.DangNhapOTabHoSo;
                // Số thật của khách nằm ở trang Hồ sơ; ở đây chưa có gì để nói nên bỏ dòng toàn số 0
                StatsSummaryText = string.Empty;
                ApplyPreview(_savedAvatar);
                return;
            }

            var profileTask = _apiClient.GetMyCharacterProfileAsync();
            var wardrobeTask = _apiClient.GetAvatarWardrobeAsync();
            await Task.WhenAll(profileTask, wardrobeTask);

            if (!profileTask.Result.IsSuccess || profileTask.Result.Value is null ||
                !wardrobeTask.Result.IsSuccess || wardrobeTask.Result.Value is null)
            {
                IsOfflineOrGuest = true;
                ErrorMessage = (profileTask.Result.IsSuccess ? wardrobeTask.Result.UserMessage(AppStrings.KhongTheTaiDuLieuNhan) : profileTask.Result.UserMessage(AppStrings.KhongTheTaiDuLieuNhan));
                return;
            }

            var p = profileTask.Result.Value;
            _wardrobe = wardrobeTask.Result.Value;

            DisplayNameInput = p.DisplayName;
            UsernameInput = p.Username;
            FriendCodeText = p.FriendCode;
            JoinedDateText = string.Format(AppStrings.ThamGiaTuFormat, p.JoinedAtUtc.ToLocalTime());
            CefrBandText = p.EstimatedCefrBand;
            StatsSummaryText = string.Format(AppStrings.XpChuoiNgayBaiHoanThanhFormat, p.TotalXp, p.CurrentStreak, p.CompletedLessonsCount);
            SelectedTitleCode = p.SelectedTitleCode ?? "title_learner";

            _savedAvatar = p.Avatar;
            await _mine.SaveAsync(p.Avatar);
            ApplyPreview(p.Avatar);

            AvailableTitles.Clear();
            foreach (var t in _wardrobe.Titles.Where(t => t.IsUnlocked))
            {
                AvailableTitles.Add(t);
            }

            UnlockedBadges.Clear();
            var showcasedSet = _wardrobe.ShowcasedBadgeIds.ToHashSet();
            foreach (var b in _wardrobe.UnlockedBadges)
            {
                UnlockedBadges.Add(new SelectableBadgeItem
                {
                    Badge = b,
                    IsSelected = showcasedSet.Contains(b.AchievementId)
                });
            }
            OnPropertyChanged(nameof(HasUnlockedBadges));

            RefreshVisiblePartsForLayer(ActiveLayer);
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.LoiTaiNhanVatBanThu);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void SelectLayer(AvatarLayerTabItem? tab)
    {
        if (tab is null) return;
        ActiveLayer = tab.Layer;
        foreach (var t in LayerTabs)
        {
            t.IsSelected = t.Layer == tab.Layer;
        }
        RefreshVisiblePartsForLayer(tab.Layer);
    }

    [RelayCommand]
    private void TryPart(WardrobePartCardItem? card)
    {
        if (card is null) return;
        _sound.Play(SoundEffect.DressUp);

        _previewAvatar = card.Part.Layer switch
        {
            AvatarLayerType.Background => _previewAvatar with { BackgroundCode = card.Code },
            AvatarLayerType.Body => _previewAvatar with { BodyCode = card.Code },
            AvatarLayerType.Face => _previewAvatar with { FaceCode = card.Code },
            AvatarLayerType.Hair => _previewAvatar with { HairCode = card.Code },
            AvatarLayerType.Hat => _previewAvatar with { HatCode = card.Code },
            AvatarLayerType.Accessory => _previewAvatar with { AccessoryCode = card.Code },
            AvatarLayerType.Frame => _previewAvatar with { FrameCode = card.Code },
            _ => _previewAvatar
        };

        ApplyPreview(_previewAvatar);
        RefreshVisiblePartsForLayer(ActiveLayer);

        if (!card.IsUnlocked)
        {
            StatusMessage = string.Format(AppStrings.DangXemTruocCanMoKhoaFormat, card.Name);
        }
        else
        {
            StatusMessage = string.Empty;
        }
    }

    [RelayCommand]
    private void CancelAvatarChanges()
    {
        ApplyPreview(_savedAvatar);
        RefreshVisiblePartsForLayer(ActiveLayer);
        StatusMessage = AppStrings.DaHoanTacVeTrangPhuc;
    }

    [RelayCommand]
    private async Task SaveAvatarAsync()
    {
        if (!CanSaveAvatar || IsBusy) return;
        ErrorMessage = null;

        try
        {
            IsBusy = true;
            var res = await _apiClient.UpdateMyAvatarAsync(new UpdateAvatarRequest(
                _previewAvatar.BackgroundCode,
                _previewAvatar.BodyCode,
                _previewAvatar.FaceCode,
                _previewAvatar.HairCode,
                _previewAvatar.HatCode,
                _previewAvatar.AccessoryCode,
                _previewAvatar.FrameCode));

            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongTheLuuTrangPhuc);
                return;
            }

            _savedAvatar = res.Value;
            await _mine.SaveAsync(res.Value);
            ApplyPreview(res.Value);
            StatusMessage = AppStrings.DaLuuTrangPhucNhanVat;

            await _rewardQueue.EnqueueAsync(new RewardEvent
            {
                Type = RewardEventType.AvatarUnlocked,
                Title = AppStrings.DienMaoMoiCucChat,
                Subtitle = AppStrings.NhanVatVinaflashCuaBanDa,
                IconKey = "avatar_star",
                MetadataJson = System.Text.Json.JsonSerializer.Serialize(res.Value)
            });
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ToggleShowcaseBadge(SelectableBadgeItem? item)
    {
        if (item is null) return;
        if (!item.IsSelected && UnlockedBadges.Count(b => b.IsSelected) >= UserProfileCustomization.MaxShowcasedBadges)
        {
            ErrorMessage = string.Format(AppStrings.ChiDuocChonToiDaHuyFormat, UserProfileCustomization.MaxShowcasedBadges);
            return;
        }

        ErrorMessage = null;
        item.IsSelected = !item.IsSelected;
    }

    [RelayCommand]
    private async Task SaveProfileCustomizationAsync()
    {
        if (IsOfflineOrGuest || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        if (!ProfileContentFilter.IsCleanDisplayName(DisplayNameInput, out var nameErr))
        {
            ErrorMessage = nameErr;
            return;
        }

        if (!ProfileContentFilter.IsValidUsername(UsernameInput, out var userErr))
        {
            ErrorMessage = userErr;
            return;
        }

        try
        {
            IsBusy = true;
            var selectedBadgeIds = UnlockedBadges
                .Where(b => b.IsSelected)
                .Select(b => b.AchievementId)
                .Take(UserProfileCustomization.MaxShowcasedBadges)
                .ToList();

            var res = await _apiClient.UpdateMyCharacterProfileAsync(new UpdateProfileCustomizationRequest(
                DisplayName: DisplayNameInput.Trim(),
                Username: UsernameInput.Trim().ToLowerInvariant(),
                SelectedTitleCode: SelectedTitleCode,
                ShowcasedAchievementIds: selectedBadgeIds));

            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongTheLuuHoSo);
                return;
            }

            DisplayNameInput = res.Value.DisplayName;
            UsernameInput = res.Value.Username;
            StatusMessage = AppStrings.DaCapNhatHoSoDanh;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task OpenShopAsync() => await Shell.Current.GoToAsync("shop");

    [RelayCommand]
    private async Task GoBackAsync() => await Shell.Current.GoToAsync("..");

    private void ApplyPreview(AvatarConfigDto config)
    {
        _previewAvatar = config;
        PreviewDrawable.Config = config;
        HasUnsavedAvatarChanges = config != _savedAvatar;
        PreviewHasLockedPart = CheckPreviewContainsLockedPart(config);
        RequestPreviewInvalidate?.Invoke();
    }

    private bool CheckPreviewContainsLockedPart(AvatarConfigDto config)
    {
        if (_wardrobe is null) return false;
        var map = _wardrobe.Parts.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);

        string?[] equippedCodes =
        [
            config.BackgroundCode, config.BodyCode, config.FaceCode, config.HairCode,
            config.HatCode, config.AccessoryCode, config.FrameCode
        ];

        foreach (var code in equippedCodes)
        {
            if (string.IsNullOrWhiteSpace(code)) continue;
            if (map.TryGetValue(code, out var part) && !part.IsUnlocked)
            {
                return true;
            }
        }

        return false;
    }

    private void RefreshVisiblePartsForLayer(AvatarLayerType layer)
    {
        VisibleParts.Clear();
        if (_wardrobe is null) return;

        string? activeCode = layer switch
        {
            AvatarLayerType.Background => _previewAvatar.BackgroundCode,
            AvatarLayerType.Body => _previewAvatar.BodyCode,
            AvatarLayerType.Face => _previewAvatar.FaceCode,
            AvatarLayerType.Hair => _previewAvatar.HairCode,
            AvatarLayerType.Hat => _previewAvatar.HatCode ?? "hat_none",
            AvatarLayerType.Accessory => _previewAvatar.AccessoryCode ?? "acc_none",
            AvatarLayerType.Frame => _previewAvatar.FrameCode ?? "frame_none",
            _ => null
        };

        foreach (var part in _wardrobe.Parts.Where(p => p.Layer == layer))
        {
            VisibleParts.Add(new WardrobePartCardItem
            {
                Part = part,
                Look = AvatarOutfit.Wear(_previewAvatar, part.Code),
                IsSelected = string.Equals(part.Code, activeCode, StringComparison.OrdinalIgnoreCase)
            });
        }
    }
}
