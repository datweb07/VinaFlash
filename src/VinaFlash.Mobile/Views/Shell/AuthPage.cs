using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Validators;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Views;

/// <summary>Đăng nhập / tạo tài khoản. Thành công thì gộp ngay tiến độ khách trên máy vào tài khoản.</summary>
public sealed class AuthPage : VfPage, IQueryAttributable
{
    private readonly Entry _name = Field(AppStrings.DisplayName);
    private readonly Entry _email = Field(AppStrings.Email, Keyboard.Email);
    private readonly Entry _password = Field(AppStrings.PasswordHint, password: true);
    private readonly View _nameBox;
    private readonly Label _error;
    private readonly PrimaryButton _submit;
    private readonly OutlinedButton _switch;
    private readonly OutlinedButton _forgot;
    private bool _register;
    private bool _canReset;

    public AuthPage() : base(AppStrings.SignIn, back: true)
    {
        _nameBox = Labeled(AppStrings.DisplayName, _name);
        _error = Styled(string.Empty, "VfBody");
        _error.SetAppThemeColor(Label.TextColorProperty, ThemeTokenHelper.Get("ErrorLight"), ThemeTokenHelper.Get("ErrorDark"));
        _error.IsVisible = false;
        _submit = new PrimaryButton { Command = Safely.Command(async () => await SubmitAsync()) };
        _switch = new OutlinedButton { IsTextOnly = true, Tone = ComponentTone.Accent, Command = new Command(() => SetMode(!_register)) };

        _name.Completed += (_, _) => _email.Focus();
        _email.Completed += (_, _) => _password.Focus();
        _password.Completed += (_, _) => Safely.Run(SubmitAsync);

        Body.Add(_nameBox);
        Body.Add(Labeled(AppStrings.Email, _email));
        Body.Add(Labeled(AppStrings.Password, _password));
        Body.Add(_error);
        Body.Add(_submit);
        Body.Add(_switch);
        _forgot = new OutlinedButton
        {
            Text = AppStrings.QuenMatKhau, IsTextOnly = true, Tone = ComponentTone.Neutral, IsVisible = false,
            Command = new Command(() => Go("password"))
        };
        Body.Add(_forgot);
        SetMode(false);
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) =>
        SetMode(query.TryGetValue("mode", out var mode) && mode?.ToString() == "register");

    private void SetMode(bool register)
    {
        _register = register;
        Rename(register ? AppStrings.SignUp : AppStrings.SignIn);
        _nameBox.IsVisible = register;
        // Điều kiện đặt mật khẩu chỉ cần khi tạo tài khoản
        _password.Placeholder = register ? AppStrings.PasswordHint : AppStrings.Password;
        _submit.Text = register ? AppStrings.SignUp : AppStrings.SignIn;
        _switch.Text = register ? $"{AppStrings.HaveAccount} {AppStrings.SignIn}" : $"{AppStrings.NoAccount} {AppStrings.SignUp}";
        _error.IsVisible = false;
        _forgot.IsVisible = !register && _canReset;
    }

    /// <summary>Máy chủ chưa cấu hình gửi email thì không hiện nút, tránh hứa suông.</summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
        var features = await Service<IApiClient>().GetAuthFeaturesAsync();
        _canReset = features.IsSuccess && features.Value?.PasswordReset == true;
        _forgot.IsVisible = !_register && _canReset;
    }

    private async Task SubmitAsync()
    {
        if (_submit.IsLoading) return;
        _error.IsVisible = false;
        var email = (_email.Text ?? string.Empty).Trim();
        var register = new RegisterRequest(email, _password.Text ?? string.Empty, (_name.Text ?? string.Empty).Trim());
        var login = new LoginRequest(email, register.Password);
        // Nói đúng ô nào chưa ổn, từng ô một, không phải chờ máy chủ
        var check = _register ? new RegisterRequestValidator().Validate(register) : new LoginRequestValidator().Validate(login);
        if (!check.IsValid)
        {
            Show(check.Errors[0].ErrorMessage);
            return;
        }

        _submit.IsLoading = true;
        foreach (var field in new[] { _name, _email, _password }) field.Unfocus();
        try
        {
            var api = Service<IApiClient>();
            var result = _register ? await api.RegisterAsync(register) : await api.LoginAsync(login);

            if (!result.IsSuccess || result.Value is null)
            {
                // Tài khoản bị khóa, máy chủ trục trặc hay thử quá nhiều lần thì không được báo là sai mật khẩu
                Show(result.ErrorCode == "NETWORK_ERROR" ? AppStrings.NoNetwork : result.UserMessage(_register ? AppStrings.NoNetwork : AppStrings.AuthFailed));
                return;
            }

            _password.Text = string.Empty;
            await EnterAsync(result.Value, _register);
            await CloseAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            Show(AppStrings.NoNetwork);
        }
        finally
        {
            _submit.IsLoading = false;
        }
    }

    private static async Task EnterAsync(AuthResponse auth, bool isNew)
    {
        await Service<ITokenStorageService>().SaveSessionAsync(auth);

        // Tài khoản cũ đã có mục tiêu riêng thì theo tài khoản; tài khoản mới nhận mục tiêu vừa chọn lúc làm khách
        if (!isNew) await Service<ILocalLearningRepository>().ClearPendingPreferencesAsync();

        // Đẩy bài đã học khi còn là khách lên tài khoản; máy chủ chống trùng theo mã lượt học
        await Service<ISyncService>().SyncNowAsync();
        Services.PushRegistration.Sync();
        await Service<IHomeSnapshotService>().RefreshAsync(force: true);
    }

#if VF_DEV
    /// <summary>Chỉ bản thử nối máy chủ ở laptop: đi đúng đường đăng nhập mà không cần gõ.</summary>
    internal static async Task SignInForTestAsync(string email, string password)
    {
        if (await Service<IApiClient>().LoginAsync(new LoginRequest(email, password)) is { Value: { } auth }) await EnterAsync(auth, isNew: false);
    }
#endif

    private void Show(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
        SemanticScreenReader.Announce(message);
    }

    private static Entry Field(string placeholder, Keyboard? keyboard = null, bool password = false)
    {
        var entry = new Entry { ClassId = MauiProgram.SignInField, Placeholder = placeholder, IsPassword = password, Keyboard = keyboard ?? Keyboard.Default };
        entry.SetDynamicResource(StyleProperty, "FormEntryStyle");
        // Bàn phím tiếng Việt vẫn bỏ dấu trong ô email: "tests" thành "tets", đăng nhập mãi không được
        if (keyboard == Keyboard.Email) KeyboardLanguage.SetEnglish(entry, true);
        // Trên Android, ô có lời mô tả thì chữ đang gõ được chép vào cây trợ năng: mật khẩu sẽ bị đọc to. Gợi ý trong ô là đủ
        if (!password || !OperatingSystem.IsAndroid()) SemanticProperties.SetDescription(entry, placeholder);
        return entry;
    }

    private static View Labeled(string label, Entry entry)
    {
        var wrapper = new Border { Content = entry };
        wrapper.SetDynamicResource(StyleProperty, "InputWrapperStyle");
        return new VerticalStackLayout { Spacing = 6, Children = { Styled(label, "VfHeading"), wrapper } };
    }
}
