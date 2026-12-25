using Microsoft.Maui.Handlers;
using VinaFlash.Application.Services;

namespace VinaFlash.Mobile.Components;

/// <summary>Mọi nhãn trong app đều đo dư một chút, nên không ô chữ nào bị rớt chữ cái cuối.</summary>
public sealed class RoomyLabelHandler : LabelHandler
{
    public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
    {
        var size = base.GetDesiredSize(widthConstraint, heightConstraint);
        return new Size(TextRoom.Widen(size.Width, widthConstraint), size.Height);
    }
}

/// <summary>Như <see cref="RoomyLabelHandler"/>, cho chữ trên nút.</summary>
public sealed class RoomyButtonHandler : ButtonHandler
{
    public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
    {
        var size = base.GetDesiredSize(widthConstraint, heightConstraint);
        return new Size(TextRoom.Widen(size.Width, widthConstraint), size.Height);
    }
}
