namespace VinaFlash.Mobile.Components;

/// <summary>
/// Báo cho bàn phím biết ô này gõ tiếng gì. Bàn phím tiếng Việt kiểu Telex đổi "is" thành "í", "coffee" thành "cofee",
/// nên câu tiếng Anh đúng cũng bị tính sai chính tả. Bàn phím không hỗ trợ thì bỏ qua lời báo này.
/// Trong XAML: <c>components:KeyboardLanguage.English="True"</c>.
/// </summary>
public static class KeyboardLanguage
{
    public static readonly BindableProperty EnglishProperty = BindableProperty.CreateAttached(
        "English", typeof(bool?), typeof(KeyboardLanguage), null,
        propertyChanged: (view, _, english) =>
        {
            if (view is not InputView box || english is not bool on) return;
            box.HandlerChanged -= OnHandlerChanged;
            box.HandlerChanged += OnHandlerChanged;
            box.TypeEnglish(on);
        });

    public static bool? GetEnglish(BindableObject view) => (bool?)view.GetValue(EnglishProperty);

    public static void SetEnglish(BindableObject view, bool? value) => view.SetValue(EnglishProperty, value);

    private static void OnHandlerChanged(object? sender, EventArgs e)
    {
        if (sender is InputView box && GetEnglish(box) is { } english) box.TypeEnglish(english);
    }

    public static void TypeEnglish(this InputView box, bool english = true)
    {
        if (english) box.IsSpellCheckEnabled = box.IsTextPredictionEnabled = false; // gợi ý từ là mách đáp án
#if ANDROID
        if (box.Handler?.PlatformView is Android.Widget.EditText native && OperatingSystem.IsAndroidVersionAtLeast(24))
        {
            string language = english ? "en-US" : "vi-VN";
            if (native.ImeHintLocales?.ToLanguageTags() == language) return;
            native.ImeHintLocales = new Android.OS.LocaleList(Java.Util.Locale.ForLanguageTag(language));
            // Bàn phím đang nối sẵn với ô này thì không đọc lại lời báo: hai câu liền nhau dùng chung ô sẽ gõ nhầm tiếng của câu trước
            (native.Context?.GetSystemService(Android.Content.Context.InputMethodService) as Android.Views.InputMethods.InputMethodManager)?.RestartInput(native);
        }
#elif VF_APPLE
        Platforms.Apple.AppleTyping.Apply(box.Handler?.PlatformView, english);
#endif
    }
}
