using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VinaFlash.Api.Controllers;

/// <summary>
/// Trang đích của liên kết và mã QR mời bạn. Camera điện thoại chỉ mở được liên kết https,
/// nên trang này chuyển tiếp vào app qua vinaflash://. Không tra cứu tài khoản, không lộ thông tin ai.
/// </summary>
[ApiController]
[AllowAnonymous]
public sealed partial class InviteController : ControllerBase
{
    [GeneratedRegex("^[A-Za-z0-9-]{4,24}$")]
    private static partial Regex CodePattern();

    [HttpGet("/invite/{code}")]
    public IActionResult Invite(string code)
    {
        // Mã nằm trong HTML nên chỉ nhận chữ, số và gạch nối
        if (!CodePattern().IsMatch(code)) return NotFound();

        string html = $$"""
            <!doctype html>
            <html lang="vi">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>Kết bạn trên VinaFlash</title>
              <style>
                body{font-family:system-ui,sans-serif;text-align:center;padding:40px 24px;color:#4b4b4b}
                .code{font-size:32px;font-weight:800;letter-spacing:2px;margin:16px 0}
                a{display:inline-block;background:#58cc02;color:#fff;text-decoration:none;font-weight:800;padding:14px 28px;border-radius:16px}
              </style>
            </head>
            <body>
              <h1>Học tiếng Anh cùng mình!</h1>
              <p>Mã kết bạn</p>
              <div class="code">{{code}}</div>
              <p><a href="vinaflash://invite?code={{code}}">MỞ TRONG VINAFLASH</a></p>
              <p>Nếu chưa mở được, cài VinaFlash rồi nhập mã trên ở mục Thêm bạn.</p>
            </body>
            </html>
            """;
        return Content(html, "text/html; charset=utf-8");
    }
}
