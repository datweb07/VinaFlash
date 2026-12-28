# Tiến độ 1.6.0

Bản thử và công cụ từng nằm ở `D:\vf160` (ngoài repo), đã xóa. Đọc cùng [QUYET_DINH.md](QUYET_DINH.md) và [LOI.md](LOI.md).

- [x] Test nền: 918 đạt, 0 lỗi, 0 bỏ qua.
- [x] Máy: Windows 11 Home 26H2 (26300), hai màn hình 1920×1080 và 1600×900 ở 100%, không có Sandbox.
- [x] API và database Docker riêng (`vf160-db`), Bản A, MSIX thử 1.5.0 đăng ký được.
- [x] Mở đóng 1.5.0 153 lần, một bản mỗi lúc: 0 văng.
- [x] Tìm ra hai nguyên nhân văng (lỗi 1 và 2), đã sửa.
- [x] Dữ liệu mẫu, bảy vai, ma trận.
- [x] Windows riêng, độ bền, nâng cấp từ 1.4.1 và 1.5.0.
- [x] Test sau khi sửa: 926 đạt, 0 lỗi. Android biên dịch 0 lỗi.
- [x] Đóng gói và kiểm gói.
- [x] Ảnh cửa hàng, dọn dẹp, báo cáo.
- [ ] Chạy dài 2 giờ: dừng ở phút 26, xem [BAO_CAO.md](BAO_CAO.md).

## Tệp mã khác với commit `f2f359c` lúc dựng gói

`M` là sửa, `??` là tệp mới.

```text
 M src/VinaFlash.Application/Common/AppVersion.cs
 M src/VinaFlash.Infrastructure.Local/Persistence/LocalDbContext.cs
 M src/VinaFlash.Infrastructure.Local/Services/LocalSyncService.cs
 M src/VinaFlash.Infrastructure.Local/Services/VinaFlashApiClient.cs
 M src/VinaFlash.Mobile/App.xaml.cs
 M src/VinaFlash.Mobile/AppShell.xaml.cs
 M src/VinaFlash.Mobile/Components/Avatar/AvatarCanvasDrawable.cs
 M src/VinaFlash.Mobile/Components/Energy/JarArt.cs
 M src/VinaFlash.Mobile/Components/FestivalScene.cs
 M src/VinaFlash.Mobile/Components/GuestGate.cs
 M src/VinaFlash.Mobile/Components/Overlays/VfDialogPage.cs
 M src/VinaFlash.Mobile/Components/PageTransitions.cs
 M src/VinaFlash.Mobile/Components/Rewards/ChestOpeningPage.cs
 M src/VinaFlash.Mobile/Components/Rewards/RewardCeremonyPage.cs
 M src/VinaFlash.Mobile/Components/SkeletonBox.cs
 M src/VinaFlash.Mobile/Components/Vf/Navigation.cs
 M src/VinaFlash.Mobile/Components/Vf/Progress.cs
 M src/VinaFlash.Mobile/Components/Vf/VfComponent.cs
 M src/VinaFlash.Mobile/Components/VfProgressBar.xaml.cs
 M src/VinaFlash.Mobile/MauiProgram.cs
 M src/VinaFlash.Mobile/Platforms/Windows/App.xaml.cs
 M src/VinaFlash.Mobile/Platforms/Windows/CaptureHotkey.cs
 M src/VinaFlash.Mobile/Platforms/Windows/Package.appxmanifest
 M src/VinaFlash.Mobile/Platforms/Windows/WindowsKeys.cs
 M src/VinaFlash.Mobile/Resources/Strings/AppStrings.cs
 M src/VinaFlash.Mobile/Resources/Strings/AppStrings.resx
 M src/VinaFlash.Mobile/Services/CrashReports.cs
 M src/VinaFlash.Mobile/Services/Energy/EnergySheet.cs
 M src/VinaFlash.Mobile/Services/Keyboarding.cs
 M src/VinaFlash.Mobile/Services/ThisDevice.cs
 M src/VinaFlash.Mobile/Services/Updates/AppUpdates.cs
 M src/VinaFlash.Mobile/ViewModels/AiTutorViewModel.cs
 M src/VinaFlash.Mobile/ViewModels/LessonPlayerViewModel.cs
 M src/VinaFlash.Mobile/ViewModels/RichContentLibraryViewModel.cs
 M src/VinaFlash.Mobile/ViewModels/ShadowingViewModel.cs
 M src/VinaFlash.Mobile/Views/AiTutorPage.xaml
 M src/VinaFlash.Mobile/Views/DevTools/LabScript.cs
 M src/VinaFlash.Mobile/Views/FriendsPage.cs
 M src/VinaFlash.Mobile/Views/LeaguePage.cs
 M src/VinaFlash.Mobile/Views/LearnPage.cs
 M src/VinaFlash.Mobile/Views/Learner/CaptureView.cs
 M src/VinaFlash.Mobile/Views/LessonPlayerPage.xaml.cs
 M src/VinaFlash.Mobile/Views/PaymentPage.cs
 M src/VinaFlash.Mobile/Views/PracticeCenterPage.xaml.cs
 M src/VinaFlash.Mobile/Views/ShadowingPage.xaml
 M src/VinaFlash.Mobile/Views/Shell/AuthPage.cs
 M src/VinaFlash.Mobile/Views/Shell/OnboardingPage.cs
 M src/VinaFlash.Mobile/Views/Shell/PasswordPage.cs
 M src/VinaFlash.Mobile/Views/Shell/SettingsPage.cs
 M src/VinaFlash.Mobile/Views/SocialPage.cs
 M src/VinaFlash.Mobile/Views/StudyPage.xaml.cs
 M src/VinaFlash.Mobile/VinaFlash.Mobile.csproj
 M tests/VinaFlash.Tests/ExercisePlayabilityTests.cs
 M tests/VinaFlash.Tests/Integration/GuestProgressMergeTests.cs
 M tests/VinaFlash.Tests/Integration/SqliteLocalStorageTests.cs
 M tests/VinaFlash.Tests/Unit/AppUpdateTests.cs
?? src/VinaFlash.Infrastructure.Local/Persistence/Models/DeviceOwnerRecord.cs
?? src/VinaFlash.Mobile/Components/ScaledClip.cs
?? src/VinaFlash.Mobile/Platforms/Windows/ListScroll.cs
?? src/VinaFlash.Mobile/Platforms/Windows/MainWindow.cs
?? src/VinaFlash.Mobile/Platforms/Windows/PlainTextBox.cs
?? src/VinaFlash.Mobile/Platforms/Windows/QuietListItems.cs
?? src/VinaFlash.Mobile/Resources/AppIcon/Windows/appicon.png
```
