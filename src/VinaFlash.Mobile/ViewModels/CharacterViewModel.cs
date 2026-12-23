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
    public string StatusBadge => Part.IsUnlocked ? "Đã mở" : "Cửa hàng";
    public Color SwatchColor => Color.FromArgb(Part.PrimaryColorHex);

    [ObservableProperty]
    private bool _isSelected;

    public Color BorderColor => IsSelected
        ? ThemeTokenHelper.GetColor("SecondaryLight", "SecondaryDark", Color.FromArgb("#1CB0F6"))
        : ThemeTokenHelper.GetColor("BorderLight", "BorderDark", Color.FromArgb("#E5E5E5"));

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
    private string _cefrBandText = "A0 (Mới bắt đầu)";

    [ObservableProperty]
    private string _statsSummaryText = "0 XP • Chuỗi 0 ngày • 0 bài hoàn thành";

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
        IRewardQueue rewardQueue)
    {
        _apiClient = apiClient;
        _tokenStorage = tokenStorage;
        _rewardQueue = rewardQueue;
        Title = "Nhân vật & Hồ sơ";

        var layers = new (AvatarLayerType Layer, string Name)[]
        {
            (AvatarLayerType.Background, "Nền"),
            (AvatarLayerType.Body, "Áo"),
            (AvatarLayerType.Face, "Mặt"),
            (AvatarLayerType.Hair, "Tóc"),
            (AvatarLayerType.Hat, "Mũ"),
            (AvatarLayerType.Accessory, "Phụ kiện"),
            (AvatarLayerType.Frame, "Khung")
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
                StatusMessage = "Đăng nhập ở tab Hồ sơ để lưu nhân vật, chọn danh hiệu và nhận Mã kết bạn.";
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
                ErrorMessage = profileTask.Result.ErrorMessage ?? wardrobeTask.Result.ErrorMessage ?? "Không thể tải dữ liệu nhân vật.";
                return;
            }

            var p = profileTask.Result.Value;
            _wardrobe = wardrobeTask.Result.Value;

            DisplayNameInput = p.DisplayName;
            UsernameInput = p.Username;
            FriendCodeText = p.FriendCode;
            JoinedDateText = $"Tham gia từ {p.JoinedAtUtc.ToLocalTime():dd/MM/yyyy}";
            CefrBandText = p.EstimatedCefrBand;
            StatsSummaryText = $"{p.TotalXp} XP • Chuỗi {p.CurrentStreak} ngày • {p.CompletedLessonsCount} bài hoàn thành";
            SelectedTitleCode = p.SelectedTitleCode ?? "title_learner";

            _savedAvatar = p.Avatar;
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
            ErrorMessage = $"Lỗi tải nhân vật: {ex.Message}";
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
            StatusMessage = $"Đang xem trước \"{card.Name}\" (cần mở khóa tại Cửa hàng để lưu).";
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
        StatusMessage = "Đã hoàn tác về trang phục đã lưu.";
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
                ErrorMessage = res.ErrorMessage ?? "Không thể lưu trang phục.";
                return;
            }

            _savedAvatar = res.Value;
            ApplyPreview(res.Value);
            StatusMessage = "Đã lưu trang phục nhân vật thành công!";

            await _rewardQueue.EnqueueAsync(new RewardEvent
            {
                Type = RewardEventType.AvatarUnlocked,
                Title = "Diện mạo mới cực chất!",
                Subtitle = "Nhân vật VinaFlash của bạn đã được cập nhật.",
                IconKey = "avatar_star"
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
            ErrorMessage = $"Chỉ được chọn tối đa {UserProfileCustomization.MaxShowcasedBadges} huy hiệu trưng bày.";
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
                ErrorMessage = res.ErrorMessage ?? "Không thể lưu hồ sơ.";
                return;
            }

            DisplayNameInput = res.Value.DisplayName;
            UsernameInput = res.Value.Username;
            StatusMessage = "Đã cập nhật hồ sơ, danh hiệu và tủ huy hiệu trưng bày!";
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
                IsSelected = string.Equals(part.Code, activeCode, StringComparison.OrdinalIgnoreCase)
            });
        }
    }
}
