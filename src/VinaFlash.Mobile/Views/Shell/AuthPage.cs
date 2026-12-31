using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Validators;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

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
    private readonly View _emailBox, _passwordBox;
    private readonly VerticalStackLayout _google;
    private readonly OutlinedButton _googleButton;
    private readonly Label _waiting;
    private readonly OutlinedButton _otherWay;
    private CancellationTokenSource? _asking;
    // Email đã có tài khoản: giữ mã Google lại, chờ mật khẩu để nối hai bên
    private GoogleSignInRequest? _linking;
    private bool _canGoogle;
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
        _password.Completed += (_, _) => Safely.Run(async () =>
        {
            await Keyboarding.SettleAsync();
            await SubmitAsync();
        });

        Body.Add(_nameBox);
        _emailBox = Labeled(AppStrings.Email, _email);
        Body.Add(_emailBox);
        _passwordBox = Labeled(AppStrings.Password, _password);
        Body.Add(_passwordBox);
        Body.Add(_error);
        Body.Add(_submit);

        var or = Styled(AppStrings.GoogleHoac, "VfCaption");
        or.HorizontalTextAlignment = TextAlignment.Center;
        // Chữ giữ nguyên hoa thường và logo đủ bốn màu, theo quy định nhận diện của Google
        _googleButton = new OutlinedButton
        {
            Text = AppStrings.GoogleTiepTuc, IsContent = true, IconSource = "google_g.png",
            Command = Safely.Command(async () => await AskGoogleAsync())
        };
        _google = new VerticalStackLayout { Spacing = 12, IsVisible = false, Children = { or, _googleButton } };
        Body.Add(_google);
        _waiting = Styled(AppStrings.GoogleDangCho, "VfBody");
        _waiting.IsVisible = false;
        Body.Add(_waiting);
        _otherWay = new OutlinedButton
        {
            Text = AppStrings.GoogleDungCachKhac, IsTextOnly = true, Tone = ComponentTone.Accent, IsVisible = false,
            Command = new Command(LeaveGoogle)
        };
        Body.Add(_otherWay);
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
        // Điều kiện đặt mật khẩu chỉ cần khi tạo tài khoản
        _password.Placeholder = register ? AppStrings.PasswordHint : AppStrings.Password;
        _switch.Text = register ? $"{AppStrings.HaveAccount} {AppStrings.SignIn}" : $"{AppStrings.NoAccount} {AppStrings.SignUp}";
        _error.IsVisible = false;
        Arrange();
    }

    /// <summary>Ba trạng thái: điền biểu mẫu, chờ trình duyệt, và hỏi mật khẩu để nối tài khoản cũ với Google.</summary>
    private void Arrange()
    {
        bool waiting = _asking is not null, linking = _linking is not null, form = !waiting && !linking;
        _nameBox.IsVisible = form && _register;
        _emailBox.IsVisible = form;
        _passwordBox.IsVisible = _submit.IsVisible = !waiting;
        _submit.Text = linking ? AppStrings.GoogleNoi : _register ? AppStrings.SignUp : AppStrings.SignIn;
        _google.IsVisible = form && _canGoogle;
        _switch.IsVisible = form;
        _waiting.IsVisible = waiting;
        _otherWay.IsVisible = !form;
        _forgot.IsVisible = !waiting && (linking || !_register) && _canReset;
    }

    private void LeaveGoogle()
    {
        _asking?.Cancel();
        _linking = null;
        _error.IsVisible = false;
        _password.Text = string.Empty;
        Arrange();
    }

    /// <summary>Rời trang thì thôi chờ, để lần sau quay lại không vào nhầm lượt cũ.</summary>
    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        _asking?.Cancel();
    }

    private async Task AskGoogleAsync()
    {
        if (_asking is not null || _submit.IsLoading) return;
        _error.IsVisible = false;
        using var asking = _asking = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        Arrange();
        Announcer.Say(AppStrings.GoogleDangCho);
        try
        {
            var proof = GoogleProof.Create();
            var back = await GoogleBrowser.AskAsync(Service<ITokenStorageService>().GetApiBaseUrl(), proof.Challenge, asking.Token);
            if (back.Code is null)
            {
                // Tự bấm hủy trên trang của Google thì không cần báo lỗi
                if (back.Error != "cancelled") Show(back.Error == GoogleBrowser.CannotOpen ? AppStrings.GoogleKhongMoDuoc : AppStrings.GoogleHong);
                return;
            }

            await FinishGoogleAsync(new GoogleSignInRequest(back.Code, proof.Verifier));
        }
        catch (OperationCanceledException)
        {
            // Người học chọn cách khác, rời trang hoặc bỏ dở quá lâu
        }
        finally
        {
            _asking = null;
            Arrange();
        }
    }

    private async Task FinishGoogleAsync(GoogleSignInRequest request)
    {
        var result = await Service<IApiClient>().SignInWithGoogleAsync(request);
        if (result is { IsSuccess: true, Value: { } auth })
        {
            _linking = null;
            _password.Text = string.Empty;
            await EnterAsync(auth, auth.IsNew);
            await CloseAsync();
            return;
        }

        // Mất mạng giữa chừng thì giữ mã để bấm lại; các lỗi khác thì mã đã bỏ
        bool offline = result.ErrorCode == "NETWORK_ERROR";
        if (!offline) _linking = result.ErrorCode == "HTTP_409" ? request with { Password = null } : null;
        _password.Text = string.Empty;
        Arrange();
        Show(offline ? AppStrings.NoNetwork : result.UserMessage(AppStrings.GoogleHong));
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
        _canGoogle = GoogleBrowser.IsSupported && features.IsSuccess && features.Value?.Google == true;
        Arrange();
    }

    private async Task SubmitAsync()
    {
        if (_submit.IsLoading) return;
        _error.IsVisible = false;
        if (_linking is { } linking)
        {
            await LinkAsync(linking);
            return;
        }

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

    private async Task LinkAsync(GoogleSignInRequest linking)
    {
        if (string.IsNullOrEmpty(_password.Text))
        {
            _password.Focus();
            return;
        }

        _submit.IsLoading = true;
        _password.Unfocus();
        try
        {
            await FinishGoogleAsync(linking with { Password = _password.Text });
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
        Announcer.Say(message);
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
