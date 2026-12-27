using Microsoft.Maui.Handlers;
using VinaFlash.Application.Services;

namespace VinaFlash.Mobile.Components;

/// <summary>Mọi nhãn trong app đều đo dư một chút, nên không ô chữ nào bị rớt chữ cái cuối.</summary>
public sealed class RoomyLabelHandler : LabelHandler
{
#if VF_APPLE
    protected override Microsoft.Maui.Platform.MauiLabel CreatePlatformView() => new Platforms.Apple.CenteredLabel();

#endif
    public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
    {
        var size = base.GetDesiredSize(widthConstraint, heightConstraint);
        return new Size(TextRoom.Widen(size.Width, widthConstraint), size.Height);
    }
}

/// <summary>Như <see cref="RoomyLabelHandler"/>, cho chữ trên nút.</summary>
public sealed class RoomyButtonHandler : ButtonHandler
{
#if VF_APPLE
    protected override void ConnectHandler(UIKit.UIButton platformView)
    {
        base.ConnectHandler(platformView);
        if (VirtualView is not Button { LineBreakMode: LineBreakMode.NoWrap } || platformView.TitleLabel is not { } title) return;
        // Người dùng đặt chữ rất to thì chữ trên nút thu lại cho vừa, thay vì bị cắt giữa thành "1...P"
        title.AdjustsFontSizeToFitWidth = true;
        title.MinimumScaleFactor = 0.5f;
        title.BaselineAdjustment = UIKit.UIBaselineAdjustment.AlignCenters;
    }

#endif
    public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
    {
        var size = base.GetDesiredSize(widthConstraint, heightConstraint);
        return new Size(TextRoom.Widen(size.Width, widthConstraint), size.Height);
    }
}
