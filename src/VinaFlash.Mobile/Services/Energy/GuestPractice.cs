using VinaFlash.Application.Energy;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Energy;

/// <summary>Người chưa đăng nhập ôn xong một lượt cũng được thưởng năng lượng như người có tài khoản.</summary>
public static class GuestPractice
{
    public static async Task RewardAsync()
    {
        try
        {
            var services = IPlatformApplication.Current!.Services;
            int won = await services.GetRequiredService<IEnergyClient>().RewardGuestPracticeAsync();
            if (won > 0) services.GetRequiredService<IVfOverlayService>().Toast(string.Format(AppStrings.CongNangLuongFormat, won), ToastTone.Success);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message); // quà không tới được thì lượt ôn vẫn trọn vẹn
        }
    }
}
