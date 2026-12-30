"""Trang nghe thử docs/mcp/nghe-thu.html: 40 bản đọc khó nhất, đánh dấu được câu dở."""
import html
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PAGE = ROOT / "docs/mcp/nghe-thu.html"
KINDS = {"n": "thường", "s": "chậm", "g": "giọng Anh"}
HEAD = """<!DOCTYPE html>
<html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Nghe thử giọng đọc</title>
<style>
body{font:16px/1.5 system-ui;max-width:860px;margin:24px auto;padding:0 16px;background:#fff;color:#1c2b33}
@media(prefers-color-scheme:dark){body{background:#12191d;color:#e8eef1}}
.row{display:grid;grid-template-columns:44px 1fr auto;gap:12px;align-items:center;padding:10px 0;border-bottom:1px solid #8884}
button{font:inherit;min-width:44px;min-height:44px;border-radius:10px;border:1px solid #8888;background:none;color:inherit;cursor:pointer}
button[aria-pressed=true]{background:#d33;color:#fff;border-color:#d33} small{opacity:.7} textarea{width:100%;height:90px;font:inherit}
</style>
<h1>Nghe thử giọng đọc</h1>
<p>40 bản đọc khó nhất theo máy nghe Vosk. Bấm ▶ để nghe, bấm <b>Dở</b> nếu thấy sai hoặc khó nghe. Danh sách câu dở hiện ở cuối trang, chép gửi lại là được.</p>
"""
TAIL = """<h2>Câu bạn đánh dấu dở</h2><textarea id="bad" readonly aria-label="Các câu đánh dấu dở"></textarea>
<script>
const key='vf-nghe-thu',bad=new Set(JSON.parse(localStorage.getItem(key)||'[]')),audio=new Audio();
const show=()=>{document.querySelectorAll('[data-bad]').forEach(b=>b.setAttribute('aria-pressed',bad.has(b.dataset.bad)));
document.getElementById('bad').value=[...bad].join('\\n');localStorage.setItem(key,JSON.stringify([...bad]))};
document.addEventListener('click',e=>{const b=e.target.closest('button');if(!b)return;
if(b.dataset.play){audio.src=b.dataset.play;audio.play()}
if(b.dataset.bad){bad.has(b.dataset.bad)?bad.delete(b.dataset.bad):bad.add(b.dataset.bad);show()}});show();
</script></html>
"""


def row(src, title, note, key):
    return (f'<div class="row"><button data-play="{html.escape(src)}" aria-label="Nghe {html.escape(title)}">▶</button>'
            f'<div>{html.escape(title)}<br><small>{html.escape(note)}</small></div><button data-bad="{html.escape(key)}">Dở</button></div>\n')


def effects():
    """Bốn tiếng lớn: bản đang dùng và bản thử đặt cạnh nhau."""
    new = ROOT / "docs/mcp/am-thu"
    if not new.exists():
        return ""
    rows = [row(f"{folder}/{f.name}", f.stem, note, f"{note}: {f.stem}") for f in sorted(new.glob("*.ogg"))
            for folder, note in (("../../src/VinaFlash.Mobile/Resources/Raw/sfx", "đang dùng trong app"), ("am-thu", "bản thử, chưa đưa vào app"))]
    return "<h2>Bốn tiếng lớn</h2>\n" + "".join(rows)


def write(jobs, takes, seen):
    # Khó: Vosk nghe lệch, hoặc phải thử nhiều cách mới ra; còn chỗ thì lấy các câu dài nhất
    def rank(n):
        text, voice, speed, _ = jobs[n]
        r = takes[n]
        return -seen[n][3], -(r["voice"] != voice), -(r["speed"] != speed), -len(text)
    rows = []
    for n in sorted(jobs, key=rank)[:40]:
        text, voice, _, _ = jobs[n]
        kind = n.rsplit("-", 2)[1]
        heard = seen[n][2]
        note = f"{KINDS[kind]}, {takes[n]['voice']}" + (f"; Vosk nghe thành: {heard}" if seen[n][3] > 0 else "")
        rows.append(row(f"../../src/VinaFlash.Mobile/Resources/Raw/voice/{n}.aac", text, note, f"{text} ({KINDS[kind]}) {n}"))
    PAGE.write_text(HEAD + "".join(rows) + effects() + TAIL, encoding="utf-8", newline="\n")
