using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>
/// Hai chế độ: "forgot" (xin mã qua email rồi đặt mật khẩu mới) và "change" (đổi khi đang đăng nhập).
/// </summary>
public sealed class PasswordPage : VfPage, IQueryAttributable
{
    private const string Rule = "Ít nhất 8 ký tự, có chữ hoa, chữ thường và số.";

    private readonly Entry _email = Field("Email đăng ký", Keyboard.Email);
    private readonly Entry _code = Field("Mã 6 số", Keyboard.Numeric);
    private readonly Entry _current = Field("Mật khẩu hiện tại", password: true);
    private readonly Entry _password = Field("Mật khẩu mới", password: true);
    private readonly Label _message = Styled(string.Empty, "VfBody");
    private readonly PrimaryButton _submit;
    private bool _change;
    private bool _codeSent;

    public PasswordPage() : base("Mật khẩu", back: true)
    {
        _submit = new PrimaryButton { Command = new Command(async () => await SubmitAsync()) };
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
            Body.Add(Styled("Đổi mật khẩu sẽ đăng xuất mọi thiết bị khác.", "VfCaption"));
            Body.Add(Boxed(_current));
            Body.Add(Boxed(_password));
            Body.Add(Styled(Rule, "VfCaption"));
            _submit.Text = "ĐỔI MẬT KHẨU";
        }
        else if (!_codeSent)
        {
            Body.Add(Styled("Nhập email, chúng tôi gửi mã đặt lại mật khẩu.", "VfCaption"));
            Body.Add(Boxed(_email));
            _submit.Text = "GỬI MÃ";
        }
        else
        {
            // Không khẳng định email có tài khoản hay không
            Body.Add(Styled($"Nếu {_email.Text} có tài khoản, mã đã được gửi tới đó. Mã dùng được trong 15 phút.", "VfCaption"));
            Body.Add(Boxed(_code));
            Body.Add(Boxed(_password));
            Body.Add(Styled(Rule, "VfCaption"));
            _submit.Text = "ĐẶT MẬT KHẨU MỚI";
        }

        Body.Add(_message);
        Body.Add(_submit);
        if (!change && _codeSent)
        {
            Body.Add(new OutlinedButton
            {
                Text = "Gửi lại mã", IsTextOnly = true, Tone = ComponentTone.Accent,
                Command = new Command(() => { _codeSent = false; _message.Text = string.Empty; Show(false); })
            });
        }
    }

    private async Task SubmitAsync()
    {
        if (_submit.IsLoading) return;
        _message.Text = string.Empty;
        _submit.IsLoading = true;
        try
        {
            var api = Service<IApiClient>();
            var dialogs = Service<IVfDialogService>();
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
                await dialogs.AlertAsync("Đã đổi mật khẩu", "Các thiết bị khác đã được đăng xuất.");
                await Shell.Current.GoToAsync("..");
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
                await dialogs.AlertAsync("Đã đặt mật khẩu mới", "Bạn đăng nhập lại bằng mật khẩu mới nhé.");
                await Shell.Current.GoToAsync("..");
            }
        }
        finally
        {
            _submit.IsLoading = false;
        }
    }

    private void Fail(string? code, string? message)
    {
        _message.Text = code switch
        {
            "NETWORK_ERROR" => "Kiểm tra kết nối mạng rồi thử lại nhé.",
            "HTTP_429" => "Bạn thử hơi nhiều lần. Đợi ít phút rồi thử lại.",
            _ => message ?? "Chưa thực hiện được."
        };
        SemanticScreenReader.Announce(_message.Text);
    }

    private static Entry Field(string placeholder, Keyboard? keyboard = null, bool password = false)
    {
        var entry = new Entry { Placeholder = placeholder, IsPassword = password, Keyboard = keyboard ?? Keyboard.Default };
        entry.SetDynamicResource(StyleProperty, "FormEntryStyle");
        SemanticProperties.SetDescription(entry, placeholder);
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
