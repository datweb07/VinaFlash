using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Learner;

namespace VinaFlash.Mobile.Components;

/// <summary>Tranh của một từ. Từ không có tranh thì ẩn hẳn, không chừa chỗ trống. Trình đọc màn hình bỏ qua vì chữ bên cạnh đã nói đủ.</summary>
public sealed class WordPicture : Image
{
    public static readonly BindableProperty WordProperty = BindableProperty.Create(nameof(Word), typeof(string), typeof(WordPicture), propertyChanged: Changed);
    public static readonly BindableProperty MeaningProperty = BindableProperty.Create(nameof(Meaning), typeof(string), typeof(WordPicture), propertyChanged: Changed);

    private static readonly Lazy<Task<PictureBook>> Book = new(() => Task.Run(async () =>
    {
        try
        {
            await using var json = await FileSystem.OpenAppPackageFileAsync("pictures.json").ConfigureAwait(false);
            return await PictureBook.ReadAsync(json).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            return PictureBook.Empty;
        }
    }));

    private string? _shown;

    public WordPicture()
    {
        IsVisible = false;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
    }

    public WordPicture(string word, string? meaning, double size) : this()
    {
        WidthRequest = HeightRequest = size;
        VerticalOptions = LayoutOptions.Center;
        (Word, Meaning) = (word, meaning);
    }

    public string? Word { get => (string?)GetValue(WordProperty); set => SetValue(WordProperty, value); }

    /// <summary>Nghĩa đang hiện cạnh từ; khác nghĩa của khóa học thì không có tranh.</summary>
    public string? Meaning { get => (string?)GetValue(MeaningProperty); set => SetValue(MeaningProperty, value); }

    internal static ImageSource FromPackage(string file) => ImageSource.FromStream(_ => FileSystem.OpenAppPackageFileAsync($"pictures/{file}.png"));

    private static void Changed(BindableObject view, object old, object now) => Services.Safely.Run(((WordPicture)view).ShowAsync);

    private async Task ShowAsync()
    {
        var book = await Book.Value;
        string? file = book.Find(Word, Meaning);
        if (file == _shown) return;
        _shown = file;
        IsVisible = file is not null;
        Source = file is null ? null : FromPackage(file);
    }
}

/// <summary>Bìa truyện, khổ 9:5. Tên truyện luôn đứng cạnh nên trình đọc màn hình bỏ qua hình.</summary>
public sealed class StoryCover : Border
{
    private const double Shape = 200.0 / 360;

    public StoryCover(string story)
    {
        StrokeThickness = 0;
        StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard };
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        var picture = new Image { Source = WordPicture.FromPackage($"story-{story}"), Aspect = Aspect.AspectFill };
        AutomationProperties.SetIsInAccessibleTree(picture, false);
        Content = picture;
    }

    protected override Size MeasureOverride(double widthConstraint, double heightConstraint)
    {
        double width = double.IsInfinity(widthConstraint) ? 360 : widthConstraint;
        base.MeasureOverride(width, width * Shape);
        return new Size(width, width * Shape);
    }
}
