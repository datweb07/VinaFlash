using Foundation;
using Photos;
using UIKit;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>Thêm một ảnh vào thư viện của iPhone và iPad. Chỉ xin quyền thêm, không xem được ảnh nào.</summary>
internal static class PhotoSaver
{
    public static async Task<bool> SaveAsync(byte[] png)
    {
        var allowed = await PHPhotoLibrary.RequestAuthorizationAsync(PHAccessLevel.AddOnly);
        if (allowed is not (PHAuthorizationStatus.Authorized or PHAuthorizationStatus.Limited)) return false;
        using var image = UIImage.LoadFromData(NSData.FromArray(png));
        if (image is null) return false;
        var done = new TaskCompletionSource<bool>();
        PHPhotoLibrary.SharedPhotoLibrary.PerformChanges(() => PHAssetChangeRequest.FromImage(image), (saved, _) => done.TrySetResult(saved));
        return await done.Task;
    }
}
