using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>
/// Hai chế độ: "forgot" (xin mã qua email rồi đặt mật khẩu mới) và "change" (đổi khi đang đăng nhập).
/// </summary>
public sealed class PasswordPage : VfPage, IQueryAttributable
{
    private static string Rule => AppStrings.ItNhat8KyTuCo;

    private readonly Entry _email = Field(AppStrings.EmailDangKy, Keyboard.Email);
    private readonly Entry _code = Field(AppStrings.Ma6So, Keyboard.Numeric);
    private readonly Entry _current = Field(AppStrings.MatKhauHienTai, password: true);
    private readonly Entry _password = Field(AppStrings.MatKhauMoi, password: true);
    private readonly Label _message = Styled(string.Empty, "VfBody");
    private readonly PrimaryButton _submit;
    private bool _change;
    private bool _codeSent;

    public PasswordPage() : base(AppStrings.Password, back: true)
    {
        _submit = new PrimaryButton { Command = Safely.Command(async () => await SubmitAsync()) };
        _email.Completed += (_, _) => Safely.Run(EnterAsync);
        _password.Completed += (_, _) => Safely.Run(EnterAsync);
        _current.Completed += (_, _) => _password.Focus();
        _code.Completed += (_, _) => _password.Focus();
        Show(false);
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) =>
        Show(query.TryGetValue("mode", out var mode) && mode?.ToString() == "change");

    private void Show(bool change)
    {
        _change = change;
        Body.Clear();
        if (change)
        {
            Body.Add(Styled(AppStrings.DoiMatKhauSeDangXuat, "VfCaption"));
            Body.Add(Boxed(_current));
            Body.Add(Boxed(_password));
            Body.Add(Styled(Rule, "VfCaption"));
            _submit.Text = AppStrings.DoiMatKhau;
        }
        else if (!_codeSent)
        {
            Body.Add(Styled(AppStrings.NhapEmailChungToiGuiMa, "VfCaption"));
            Body.Add(Boxed(_email));
            _submit.Text = AppStrings.GuiMa;
        }
        else
        {
            // Không khẳng định email có tài khoản hay không
            Body.Add(Styled(string.Format(AppStrings.NeuCoTaiKhoanMaDaFormat, _email.Text), "VfCaption"));
            Body.Add(Boxed(_code));
            Body.Add(Boxed(_password));
            Body.Add(Styled(Rule, "VfCaption"));
            _submit.Text = AppStrings.DatMatKhauMoi;
        }

        Body.Add(_message);
        Body.Add(_submit);
        if (!change && _codeSent)
        {
            Body.Add(new OutlinedButton
            {
                Text = AppStrings.GuiLaiMa, IsTextOnly = true, Tone = ComponentTone.Accent,
                Command = new Command(() => { _codeSent = false; _message.Text = string.Empty; Show(false); })
            });
        }
    }

    private async Task EnterAsync()
    {
        await Keyboarding.SettleAsync();
        await SubmitAsync();
    }

    private async Task SubmitAsync()
    {
        if (_submit.IsLoading) return;
        _message.Text = string.Empty;
        _submit.IsLoading = true;
        try
        {
            var api = Service<IApiClient>();
            if (_change)
            {
                var changed = await api.ChangePasswordAsync(new ChangePasswordRequest(_current.Text ?? string.Empty, _password.Text ?? string.Empty));
                if (!changed.IsSuccess || changed.Value is null)
                {
                    Fail(changed.ErrorCode, changed.ErrorMessage);
                    return;
                }

                await Service<ITokenStorageService>().SaveSessionAsync(changed.Value);
                PushRegistration.Sync();
                _current.Text = _password.Text = string.Empty;
                await AppShell.Main.GoToAsync("..");
                Toast($"{AppStrings.DaDoiMatKhau}. {AppStrings.CacThietBiKhacDaDuoc}");
            }
            else if (!_codeSent)
            {
                var sent = await api.ForgotPasswordAsync(new ForgotPasswordRequest((_email.Text ?? string.Empty).Trim()));
                if (!sent.IsSuccess)
                {
                    Fail(sent.ErrorCode, sent.ErrorMessage);
                    return;
                }

                _codeSent = true;
                Show(false);
            }
            else
            {
                var reset = await api.ResetPasswordAsync(new ResetPasswordRequest(
                    (_email.Text ?? string.Empty).Trim(), (_code.Text ?? string.Empty).Trim(), _password.Text ?? string.Empty));
                if (!reset.IsSuccess)
                {
                    Fail(reset.ErrorCode, reset.ErrorMessage);
                    return;
                }

                _code.Text = _password.Text = string.Empty;
                _codeSent = false;
                await AppShell.Main.GoToAsync("..");
                Toast($"{AppStrings.DaDatMatKhauMoi}. {AppStrings.BanDangNhapLaiBangMat}");
            }
        }
        finally
        {
            _submit.IsLoading = false;
        }
    }

    private void Fail(string? code, string? message)
    {
        _message.Text = UserMessageMapper.For(code, message, AppStrings.ChuaThucHienDuoc);
        Announcer.Say(_message.Text);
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

    private static View Boxed(Entry entry)
    {
        // Ô nhập được dùng lại giữa các bước nên phải rời khung cũ trước
        if (entry.Parent is Border old) old.Content = null;
        var wrapper = new Border { Content = entry };
        wrapper.SetDynamicResource(StyleProperty, "InputWrapperStyle");
        return wrapper;
    }
}
