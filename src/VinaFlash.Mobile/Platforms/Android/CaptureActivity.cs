using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;
using Microsoft.Maui.Platform;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Capture;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Learner;
using View = Android.Views.View;
using Button = Android.Widget.Button;
using ScrollView = Android.Widget.ScrollView;

namespace VinaFlash.Mobile.Platforms.Android;

/// <summary>
/// Bảng nhỏ đè lên app đang dùng khi người học bôi đen chữ rồi chọn "Hỏi VinaFlash", hoặc chia sẻ chữ sang VinaFlash.
/// Dựng bằng view gốc của máy để mở ngay, không phải dựng cả app. Đóng là về đúng chỗ cũ.
/// </summary>
[Activity(Name = "vn.vinaflash.capture.CaptureActivity", Label = "@string/capture_label", Theme = "@android:style/Theme.Translucent.NoTitleBar", Exported = true, ExcludeFromRecents = true, TaskAffinity = "",
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter(["android.intent.action.PROCESS_TEXT"], Categories = [Intent.CategoryDefault], DataMimeType = "text/plain")]
[IntentFilter([Intent.ActionSend], Categories = [Intent.CategoryDefault], DataMimeType = "text/plain")]
public sealed class CaptureActivity : Activity
{
    private LinearLayout _list = null!;

    /// <summary>Tính năng bị tắt từ xa thì mục "Hỏi VinaFlash" cũng biến khỏi menu của máy.</summary>
    public static void Follow(LearnerGate gate)
    {
        var context = global::Android.App.Application.Context;
        var state = gate.IsOn(LearnerFeatures.Capture) ? ComponentEnabledState.Default : ComponentEnabledState.Disabled;
        context.PackageManager?.SetComponentEnabledSetting(new ComponentName(context, Java.Lang.Class.FromType(typeof(CaptureActivity))), state, ComponentEnableOption.DontKillApp);
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        string? text = Intent?.GetCharSequenceExtra("android.intent.extra.PROCESS_TEXT") ?? Intent?.GetStringExtra(Intent.ExtraText);

        var root = new FrameLayout(this);
        root.SetBackgroundColor(new global::Android.Graphics.Color(0, 0, 0, 90));
        root.ContentDescription = AppStrings.Dong;
        root.Click += (_, _) => Finish();
        var card = new LinearLayout(this) { Orientation = Orientation.Vertical, Clickable = true };
        card.SetPadding(Dp(20), Dp(16), Dp(20), Dp(20));
        var shape = new GradientDrawable();
        shape.SetColor(Color("Surface"));
        shape.SetCornerRadii([Dp(24), Dp(24), Dp(24), Dp(24), 0, 0, 0, 0]);
        card.Background = shape;

        var head = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        head.SetGravity(GravityFlags.CenterVertical);
        head.AddView(Text(AppStrings.BatChu, 17, "TextPrimary", bold: true), Weighted());
        head.AddView(Button(AppStrings.Dong, () => Finish()));
        card.AddView(head);
        _list = new LinearLayout(this) { Orientation = Orientation.Vertical };
        var scroll = new ScrollView(this);
        scroll.AddView(_list);
        card.AddView(scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 1));
        root.AddView(card, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Bottom) { TopMargin = Resources!.DisplayMetrics!.HeightPixels / 3 });
        SetContentView(root);
        // Từ Android 15 app vẽ tràn xuống dưới thanh cử chỉ: chừa chỗ đó ra
        AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(card, new Insets(Dp(20)));
        _list.AddView(Text(AppStrings.DangTra, 16, "TextSecondary"));
        Safely.Run(() => FillAsync(text));
    }

    private async Task FillAsync(string? text)
    {
        var services = IPlatformApplication.Current!.Services;
        var capture = services.GetRequiredService<CaptureService>();
        var found = await Task.Run(() => capture.LookAsync(text));
        await capture.OpenedAsync();
        if (IsFinishing || IsDestroyed) return;
        _list.RemoveAllViews();
        if (found.Hits.Count == 0) _list.AddView(Text(AppStrings.KhongThayTu, 16, "TextPrimary"));
        foreach (var hit in found.Hits) _list.AddView(Hit(hit, capture, services));
        if (found.More) _list.AddView(Text(AppStrings.ConTuKhac, 13, "TextSecondary"));
    }

    private View Hit(CaptureHit hit, CaptureService capture, IServiceProvider services)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(0, Dp(10), 0, Dp(10));
        box.AddView(Text($"{hit.Entry.Word}  {hit.Entry.Phonetic}", 22, "TextPrimary", bold: true));
        foreach (var sense in hit.Entry.Senses.Take(3)) box.AddView(Text(sense.Meaning, 16, "TextPrimary"));
        if (hit.Sentence.Length > 0) box.AddView(Text(hit.Sentence, 13, "TextSecondary"));
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        row.AddView(Button(AppStrings.Nghe, () => Safely.Run(() => services.GetRequiredService<ITextToSpeechService>().SpeakAsync(hit.Entry.Word))));
        Button save = null!;
        save = Button(hit.Saved ? AppStrings.DaCoTrongThe : AppStrings.LuuTu, () => Safely.Run(async () =>
        {
            save.Enabled = false;
            bool added = await capture.SaveAsync(hit);
            save.Text = added ? AppStrings.DaLuuTu : AppStrings.DaCoTrongThe;
            services.GetRequiredService<IAutoSyncCoordinator>().ScheduleSync();
        }));
        save.Enabled = !hit.Saved;
        row.AddView(save);
        box.AddView(row);
        return box;
    }

    protected override void OnDestroy()
    {
        IPlatformApplication.Current?.Services.GetService<ITextToSpeechService>()?.Stop();
        base.OnDestroy();
    }

    private TextView Text(string text, int size, string color, bool bold = false)
    {
        var view = new TextView(this) { Text = text };
        view.SetTextSize(global::Android.Util.ComplexUnitType.Sp, size);
        view.SetTextColor(Color(color));
        if (bold) view.SetTypeface(view.Typeface, global::Android.Graphics.TypefaceStyle.Bold);
        return view;
    }

    private Button Button(string text, Action click)
    {
        var button = new Button(this, null, global::Android.Resource.Attribute.BorderlessButtonStyle) { Text = text };
        button.SetAllCaps(false);
        button.SetMinimumHeight(Dp(48));
        button.SetTextColor(new global::Android.Content.Res.ColorStateList([[global::Android.Resource.Attribute.StateEnabled], []], [Color("SecondaryText"), Color("TextSecondary")]));
        button.Click += (_, _) => click();
        return button;
    }

    private static LinearLayout.LayoutParams Weighted() => new(0, ViewGroup.LayoutParams.WrapContent, 1);

    private static global::Android.Graphics.Color Color(string name) => ThemeTokenHelper.Themed(name).ToPlatform();

    private int Dp(int value) => (int)(value * Resources!.DisplayMetrics!.Density);

    private sealed class Insets(int bottom) : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public AndroidX.Core.View.WindowInsetsCompat? OnApplyWindowInsets(View? view, AndroidX.Core.View.WindowInsetsCompat? insets)
        {
            int bar = insets?.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars())?.Bottom ?? 0;
            view?.SetPadding(view.PaddingLeft, view.PaddingTop, view.PaddingRight, bottom + bar);
            return insets;
        }
    }
}
