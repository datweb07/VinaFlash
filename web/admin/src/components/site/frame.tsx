import { Suspense } from "react";
import Image from "next/image";
import Script from "next/script";
import { Menu } from "lucide-react";
import { getLocale, getTranslations } from "next-intl/server";
import { LanguageSwitch } from "@/components/language-switch";
import { ThemeButton } from "@/components/theme-button";
import { Link } from "@/i18n/navigation";
import { analyticsToken, GITHUB_REPO } from "@/lib/public-config";
import { getSite } from "@/lib/site";

const MAIN = [["features", "/#features"], ["cost", "/#cost"], ["download", "/download"]] as const;
const MORE = [["contact", "/contact"], ["feedback", "/feedback"], ["terms", "/terms"], ["privacy", "/privacy"], ["refund", "/refund"], ["deleteAccount", "/delete-account"]] as const;

/** Dải tin do quản trị viên đặt ở trang Cài đặt. Nội dung hiện dạng chữ. */
async function Banner() {
  const [{ banner }, locale, t] = await Promise.all([getSite(), getLocale(), getTranslations("site.nav")]);
  if (!banner) return null;
  const own = locale === "en" ? banner.textEn : banner.textVi;
  const text = own || banner.textVi || banner.textEn;
  if (!text) return null;
  const line = <span lang={own ? undefined : locale === "en" ? "vi" : "en"}>{text}</span>;
  return (
    <aside aria-label={t("banner")} className="bg-[var(--accent-soft)] px-5 py-2.5 text-center text-sm font-bold text-[var(--accent-secondary-text)]">
      {banner.link ? <a href={banner.link} className="underline underline-offset-4 hover:no-underline">{line}</a> : line}
    </aside>
  );
}

/** Đầu trang, chân trang và dải tin của các trang ai cũng xem được. */
export async function SiteFrame({ children }: { children: React.ReactNode }) {
  const [t, common] = await Promise.all([getTranslations("site.nav"), getTranslations("common")]);
  const analytics = analyticsToken();
  const links = MAIN.map(([key, href]) => <Link key={key} href={href} className="rounded-lg px-1 py-2 hover:text-[var(--web-link)]">{t(key)}</Link>);
  return (
    <div className="flex min-h-dvh flex-col">
      <a href="#noi-dung" className="sr-only focus:not-sr-only focus:absolute focus:left-3 focus:top-3 focus:z-50 focus:rounded-xl focus:bg-[var(--web-primary)] focus:px-4 focus:py-2 focus:font-bold focus:text-white">{common("skip")}</a>
      <Suspense><Banner /></Suspense>
      <header className="sticky top-0 z-30 border-b-2 border-[var(--border-subtle)] bg-[var(--bg-canvas)]">
        <div className="mx-auto flex h-16 max-w-6xl items-center gap-6 px-5">
          <Link href="/" aria-label={t("home")} className="flex items-center gap-2 text-lg font-black">
            <Image src="/logo.png" alt="" width={36} height={36} priority /> VinaFlash
          </Link>
          <nav aria-label={t("main")} className="hidden items-center gap-6 text-[15px] font-bold md:flex">{links}</nav>
          <div className="ml-auto hidden items-center gap-2 md:flex">
            <LanguageSwitch />
            <ThemeButton />
          </div>
          <details className="group relative ml-auto md:hidden">
            <summary aria-label={t("menu")} className="grid h-11 w-11 list-none place-items-center rounded-xl hover:bg-[var(--bg-surface-hover)] [&::-webkit-details-marker]:hidden"><Menu className="h-6 w-6" aria-hidden /></summary>
            <div className="absolute right-0 top-13 w-64 space-y-3 rounded-2xl border-2 border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4 shadow-lg">
              <nav aria-label={t("main")} className="flex flex-col font-bold">{links}</nav>
              <div className="flex items-center justify-between border-t-2 border-[var(--border-subtle)] pt-3"><LanguageSwitch /><ThemeButton /></div>
            </div>
          </details>
        </div>
      </header>
      <main id="noi-dung" className="flex-1">{children}</main>
      <footer className="border-t-2 border-[var(--border-subtle)]">
        <div className="mx-auto flex max-w-6xl flex-wrap items-start justify-between gap-x-10 gap-y-5 px-5 py-8 text-sm text-[var(--web-soft)]">
          <nav aria-label={t("more")} className="flex max-w-xl flex-wrap gap-x-5 gap-y-1 font-semibold">
            {MORE.map(([key, href]) => <Link key={key} href={href} className="py-1 hover:text-[var(--text-primary)] hover:underline">{t(key)}</Link>)}
            <a href={`https://github.com/${GITHUB_REPO}`} className="py-1 hover:text-[var(--text-primary)] hover:underline">{t("source")}</a>
          </nav>
          <p className="py-1">{t("footer")}</p>
        </div>
      </footer>
      {analytics && <Script src="https://static.cloudflareinsights.com/beacon.min.js" data-cf-beacon={JSON.stringify({ token: analytics })} strategy="afterInteractive" />}
    </div>
  );
}

/** Trang chữ thường: một cột, dòng khoảng 70 ký tự. */
export const TextPage = ({ title, children }: { title: string; children: React.ReactNode }) => (
  <div className="mx-auto w-full max-w-[70ch] space-y-6 px-5 py-12 leading-relaxed">
    <h1 className="text-3xl font-black leading-tight sm:text-4xl">{title}</h1>
    {children}
  </div>
);

/** Trang trống có Flashy: không tìm thấy địa chỉ, hoặc trang bị lỗi. */
export const LostPage = ({ title, text, children }: { title: string; text: string; children: React.ReactNode }) => (
  <div className="mx-auto flex max-w-xl flex-col items-center px-5 py-20 text-center">
    <Image src="/flashy/thinking.svg" alt="" width={160} height={160} unoptimized priority />
    <h1 className="mt-6 text-3xl font-black leading-tight">{title}</h1>
    <p className="mt-2 text-[var(--web-soft)]">{text}</p>
    <div className="mt-7 flex flex-wrap justify-center gap-3">{children}</div>
  </div>
);
