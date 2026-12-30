namespace VinaFlash.Application.Common;

/// <summary>Trang nhỏ hiện trong trình duyệt khi đăng nhập Google xong hoặc hỏng. Không script, không tải gì từ ngoài.</summary>
public static class BrowserPage
{
    public static string Html(string title, string text) => $$"""
        <!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>{{title}}</title>
        <style>:root{color-scheme:light dark}body{margin:0;min-height:100vh;display:grid;place-items:center;font:18px/1.5 system-ui,sans-serif;text-align:center}main{padding:24px;max-width:420px}h1{font-size:26px;margin:0 0 8px}p{margin:0}</style>
        </head><body><main><h1>{{title}}</h1><p>{{text}}</p></main></body></html>
        """;
}
