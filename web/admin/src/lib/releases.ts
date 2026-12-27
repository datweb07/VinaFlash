import { GITHUB_REPO } from "./public-config";

export interface ReleaseFile { name: string; url: string; size: number; sha256: string | null; kind: "android" | "android-universal" | "windows" | "macos" | "ios" | "linux" }
export interface Release { version: string; date: string; notes: string; url: string; files: ReleaseFile[] }

interface GitHubRelease {
  tag_name: string; draft: boolean; prerelease: boolean; published_at: string; body: string | null; html_url: string;
  assets: { name: string; browser_download_url: string; size: number; digest?: string | null }[];
}

function kindOf(name: string): ReleaseFile["kind"] | null {
  if (/\.apk$/i.test(name)) return /universal/i.test(name) ? "android-universal" : "android";
  if (/\.dmg$/i.test(name)) return "macos";
  if (/\.ipa$/i.test(name)) return "ios";
  if (/\.AppImage$/i.test(name)) return "linux";
  return /\.exe$/i.test(name) ? "windows" : null;
}

/** Máy đang xem trang. iPad tự nhận là Mac trong tên trình duyệt nên không phân biệt được ở đây, trang phải hỏi thêm số điểm chạm. */
export function platformOf(agent: string): ReleaseFile["kind"] {
  if (/iPhone|iPad|iPod/i.test(agent)) return "ios";
  if (/Android/i.test(agent)) return "android";
  if (/Windows/i.test(agent)) return "windows";
  if (/Macintosh|Mac OS X/i.test(agent)) return "macos";
  return /Linux|X11/i.test(agent) && !/CrOS/i.test(agent) ? "linux" : "android";
}

/** Bản phát hành chính thức, mới nhất trước. GitHub không trả lời thì trả null để trang vẫn mở được. */
export async function getReleases(): Promise<Release[] | null> {
  try {
    const res = await fetch(`https://api.github.com/repos/${GITHUB_REPO}/releases?per_page=10`, {
      headers: { Accept: "application/vnd.github+json" },
      next: { revalidate: 600 },
      signal: AbortSignal.timeout(8000),
    });
    if (!res.ok) return null;
    const rows = (await res.json()) as GitHubRelease[];
    return rows
      .filter((r) => !r.draft && !r.prerelease)
      .map((r) => ({
        version: r.tag_name.replace(/^v/, ""),
        date: r.published_at,
        notes: (r.body ?? "").trim(),
        url: r.html_url,
        files: r.assets.flatMap((a) => {
          const kind = kindOf(a.name);
          return kind ? [{ name: a.name, url: a.browser_download_url, size: a.size, sha256: a.digest?.replace(/^sha256:/, "") ?? null, kind }] : [];
        }),
      }))
      .filter((r) => r.files.length > 0);
  } catch {
    return null;
  }
}
