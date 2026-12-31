/** Dữ liệu trang tải và cách đổi từ GitHub sang. Không nhập thư viện nào để kiểm thử được. */

export const PUBLIC_PLATFORMS = ["android", "windows", "macos", "ios", "linux"] as const;
export type PublicPlatform = (typeof PUBLIC_PLATFORMS)[number];

export interface SiteFile { name: string; url: string; size: number; sha256: string | null }
export interface SiteRelease { version: string; platform: string; publishedAtUtc: string; notesVi: string | null; notesEn: string | null; files: SiteFile[]; pageUrl: string }
export interface SitePlatform { platform: PublicPlatform; stage: string; minOs: string | null; testedOs: string | null; endsOn: string | null; noteVi: string | null; noteEn: string | null }
export interface SiteStore { name: string; platform: string; link: string }
/** Trang của app trên Microsoft Store. Ghi thẳng ở đây để nút luôn hiện, kể cả khi máy chủ đang ngủ. */
export const MICROSOFT_STORE: SiteStore = { name: "Microsoft Store", platform: "windows", link: "https://apps.microsoft.com/store/detail/9P0M94CDCJ6Q?cid=DevShareMCLPCS" };

/** Trang của app trên Uptodown. Ghi thẳng ở đây để nút luôn hiện, kể cả khi máy chủ đang ngủ. */
export const UPTODOWN_STORE: SiteStore = { name: "Uptodown", platform: "android", link: "https://vinaflash-h-c-ti-ng-anh.en.uptodown.com/android" };

const DEFAULT_STORES: { store: SiteStore; match: RegExp }[] = [
  { store: MICROSOFT_STORE, match: /9P0M94CDCJ6Q/i },
  { store: UPTODOWN_STORE, match: /uptodown\.com/i },
];

/** Quản trị viên đã tự thêm đúng trang cửa hàng ở mục Phiên bản thì dùng dòng của họ, không hiện hai nút. */
export const withDefaultStores = (stores: SiteStore[]): SiteStore[] => [
  ...DEFAULT_STORES.filter(({ match }) => !stores.some((s) => match.test(s.link))).map(({ store }) => store),
  ...stores,
];

export interface SiteBanner { textVi: string; textEn: string; link: string | null }
export interface SiteInfo {
  /** null khi không đọc được danh sách từ đâu cả. */
  releases: SiteRelease[] | null; platforms: SitePlatform[]; stores: SiteStore[]; banner: SiteBanner | null; feedbackOpen: boolean; trialOpen: boolean;
}

export interface GitHubRelease {
  tag_name: string; draft: boolean; prerelease: boolean; published_at: string; body: string | null; html_url: string;
  assets: { name: string; browser_download_url: string; size: number; digest?: string | null }[];
}

/** Mức thấp nhất ghi trong dự án của app. Chỉ dùng khi máy chủ không trả lời; bình thường lấy từ trang Phiên bản. */
const MIN_OS: Record<PublicPlatform, string | null> = { android: "5.0", windows: "10", macos: "12", ios: "15", linux: null };

export function platformOfFile(name: string): PublicPlatform | null {
  if (/\.apk$/i.test(name)) return "android";
  if (/\.exe$/i.test(name)) return "windows";
  if (/\.dmg$/i.test(name)) return "macos";
  if (/\.ipa$/i.test(name)) return "ios";
  return /\.AppImage$/i.test(name) ? "linux" : null;
}

/** Máy đang xem trang. iPad tự nhận là Mac nên phần này không phân biệt được, trang phải hỏi thêm số điểm chạm. */
export function platformOf(agent: string): PublicPlatform {
  if (/iPhone|iPad|iPod/i.test(agent)) return "ios";
  if (/Android/i.test(agent)) return "android";
  if (/Windows/i.test(agent)) return "windows";
  if (/Macintosh|Mac OS X/i.test(agent)) return "macos";
  return /Linux|X11/i.test(agent) && !/CrOS/i.test(agent) ? "linux" : "android";
}

/** Bản phát hành GitHub đổi về đúng dạng máy chủ trả: mỗi hệ máy một dòng. */
export function fromGitHub(rows: GitHubRelease[]): SiteRelease[] {
  return rows.filter((r) => !r.draft && !r.prerelease).flatMap((r) => PUBLIC_PLATFORMS.flatMap((platform) => {
    const files = r.assets.filter((a) => platformOfFile(a.name) === platform)
      .map((a) => ({ name: a.name, url: a.browser_download_url, size: a.size, sha256: a.digest?.replace(/^sha256:/, "") ?? null }));
    return files.length ? [{ version: r.tag_name.replace(/^v/, ""), platform, publishedAtUtc: r.published_at, notesVi: r.body, notesEn: null, files, pageUrl: r.html_url }] : [];
  }));
}

/** Khi không có máy chủ, tình trạng từng hệ máy suy ra từ tệp đang có. iPhone luôn là bản thử nghiệm. */
export const guessPlatforms = (releases: SiteRelease[] | null): SitePlatform[] => PUBLIC_PLATFORMS.map((platform) => ({
  platform, stage: releases?.some((r) => r.platform === platform) ? (platform === "ios" ? "beta" : "released") : "none",
  minOs: MIN_OS[platform], testedOs: null, endsOn: null, noteVi: null, noteEn: null,
}));

/** Danh sách máy chủ trả đã sắp mới trước. Bản cao nhất của mỗi hệ là dòng đầu tiên của hệ đó. */
export const latestOf = (releases: SiteRelease[] | null, platform: string) => releases?.find((r) => r.platform === platform);

type Fetch = (url: string, init: RequestInit & { next: { revalidate: number } }) => Promise<Response>;

/**
 * Bộ đọc dữ liệu trang công khai. Thứ tự: máy chủ, câu trả lời Next còn giữ, rồi GitHub.
 * Next lấy bản mới ở phía sau và lấy hỏng thì vẫn dùng câu cũ, nên chỉ người đầu tiên lúc kho trống mới phải chờ, tối đa tới hạn dưới đây.
 * Máy chủ không trả lời thì nghỉ hỏi một phút, để người mở sau không ai phải chờ lại từ đầu.
 */
export function siteReader(apiUrl: string, repo: string, get: Fetch = fetch, now = Date.now) {
  let askAgainAt = 0;
  async function read<T>(url: string, seconds: number, wait: number): Promise<T | null> {
    try {
      const res = await get(url, { headers: { Accept: "application/json" }, next: { revalidate: seconds }, signal: AbortSignal.timeout(wait) });
      return res.ok ? ((await res.json()) as T) : null;
    } catch {
      return null;
    }
  }
  return async (): Promise<SiteInfo> => {
    const asking = now() >= askAgainAt;
    const site = asking ? await read<SiteInfo>(`${apiUrl}/api/site`, 60, 3000) : null;
    if (asking && !site) askAgainAt = now() + 60_000;
    if (site?.releases) return site;
    const rows = await read<GitHubRelease[]>(`https://api.github.com/repos/${repo}/releases?per_page=10`, 600, 5000);
    const releases = Array.isArray(rows) ? fromGitHub(rows) : null;
    return { stores: [], banner: null, feedbackOpen: true, trialOpen: true, ...site, releases, platforms: guessPlatforms(releases) };
  };
}
