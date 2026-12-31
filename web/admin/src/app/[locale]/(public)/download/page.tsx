import type { Metadata } from "next";
import { headers } from "next/headers";
import Image from "next/image";
import { NextIntlClientProvider } from "next-intl";
import { getFormatter, getLocale, getMessages, getTranslations } from "next-intl/server";
import QRCode from "qrcode";
import { Notes } from "@/components/notes";
import { textLink } from "@/components/site/button";
import { DownloadPanel, GuideTabs, type PlatformView } from "@/components/site/download-panel";
import { StoreButton } from "@/components/site/store-button";
import { onlyChanges } from "@/lib/notes";
import { withLocale } from "@/lib/paths";
import { GITHUB_REPO, siteUrl } from "@/lib/public-config";
import { pageMeta } from "@/lib/seo";
import { latestOf, platformOf, PUBLIC_PLATFORMS, type PublicPlatform } from "@/lib/platforms";
import { getSite } from "@/lib/site";
import { SYSTEM_NAME } from "@/lib/system-name";

type Props = { params: Promise<{ locale: string }>; searchParams: Promise<{ may?: string | string[] }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations("site.download");
  return pageMeta((await params).locale as "vi", "/download", t("title"), t("metaDescription"));
}

const b = (text: React.ReactNode) => <b>{text}</b>;
const H2 = "text-2xl font-extrabold";

/** Hình ở public/install, đánh số từ 1 theo đúng thứ tự bước. */
function Pictures({ name, label, steps }: { name: "mac" | "iphone"; label: (n: number) => string; steps: React.ReactNode[] }) {
  return (
    <ol className="grid gap-x-6 gap-y-8 sm:grid-cols-2">
      {steps.map((text, i) => (
        <li key={i} className="space-y-2">
          <Image src={`/install/${name}-${i + 1}.png`} alt="" width={1120} height={700} sizes="(min-width: 640px) 380px, 100vw" className="h-auto w-full rounded-2xl" />
          <p><b>{label(i + 1)}.</b> {text}</p>
        </li>
      ))}
    </ol>
  );
}
const Steps = ({ items }: { items: React.ReactNode[] }) => <ol className="list-decimal space-y-2 pl-6">{items.map((x, i) => <li key={i}>{x}</li>)}</ol>;
const Command = ({ children }: { children: string }) => <pre tabIndex={0} className="overflow-x-auto rounded-xl bg-[var(--bg-surface-hover)] p-4 text-sm">{children}</pre>;

export default async function DownloadPage({ searchParams }: Props) {
  const [site, t, format, locale, messages, request, { may }] = await Promise.all([
    getSite(), getTranslations("site.download"), getFormatter(), getLocale(), getMessages(), headers(), searchParams]);
  const own = platformOf(request.get("user-agent") ?? "");
  const guess = PUBLIC_PLATFORMS.find((p) => p === may) ?? own;
  const day = (iso: string) => format.dateTime(new Date(iso), "date");

  const views: PlatformView[] = PUBLIC_PLATFORMS.map((platform) => {
    const latest = latestOf(site.releases, platform);
    const support = site.platforms.find((p) => p.platform === platform);
    const file = latest?.files.find((f) => !/android-universal/i.test(f.name)) ?? latest?.files[0];
    return {
      platform, files: latest?.files ?? [], stores: site.stores.filter((s) => s.platform === platform),
      facts: [
        latest && t("version", { version: latest.version, date: day(latest.publishedAtUtc) }),
        file && t("size", { size: format.number(file.size / 1048576, { maximumFractionDigits: 0 }) }),
        support?.minOs && t("needs", { system: `${SYSTEM_NAME[platform]} ${support.minOs}` }),
      ].filter(Boolean).join(". "),
      note: (locale === "en" ? support?.noteEn : support?.noteVi) || null,
      endsOn: support?.endsOn ? t("endsOn", { date: day(`${support.endsOn}T00:00:00+07:00`) }) : null,
    };
  });
  const any = views.some((v) => v.files.length > 0 || v.stores.length > 0);
  const has = (platform: PublicPlatform) => views.some((v) => v.platform === platform && v.files.length > 0);

  const step = (n: number) => t("guide.step", { number: n });
  const check = (command: string) => <div className="space-y-2 pt-2"><h3 className="font-extrabold">{t("check.title")}</h3><p>{t("check.text")}</p><Command>{command}</Command></div>;
  const fileOf = (platform: PublicPlatform, fallback: string) => latestOf(site.releases, platform)?.files[0]?.name ?? fallback;
  const guides = [
    { platform: "android" as const, body: <><p>{t.rich("guide.android.store", { b })}</p><Steps items={[t("guide.android.s1"), t.rich("guide.android.s2", { b }), t.rich("guide.android.s3", { b })]} /><p>{t("guide.android.update")}</p></> },
    { platform: "windows" as const, body: <><p>{t.rich("guide.windows.store", { b })}</p><Steps items={[t("guide.windows.s1"), t.rich("guide.windows.s2", { b }), t.rich("guide.windows.s3", { b })]} />{check(`Get-FileHash .\\${fileOf("windows", "VinaFlash-Setup.exe")}`)}</> },
    { platform: "macos" as const, body: <>
      <p>{t("guide.mac.need")}</p>
      <Pictures name="mac" label={step} steps={(["s1", "s2", "s3", "s4"] as const).map((k) => t.rich(`guide.mac.${k}`, { b }))} />
      <p className="text-sm text-[var(--web-soft)]">{t("guide.picture")}</p>
      <p>{t.rich("guide.mac.older", { b })}</p>
      {check(`shasum -a 256 ~/Downloads/${fileOf("macos", "VinaFlash.dmg")}`)}
    </> },
    { platform: "ios" as const, body: <>
      <p>{t.rich("guide.iphone.intro", { b })}</p>
      <Pictures name="iphone" label={step} steps={(["s1", "s2", "s3", "s4"] as const).map((k) => t.rich(`guide.iphone.${k}`, { b }))} />
      <p className="text-sm text-[var(--web-soft)]">{t("guide.picture")}</p>
      <ul className="list-disc space-y-2 pl-6">{(["n1", "n2", "n3", "n4", "n5"] as const).map((k) => <li key={k}>{t(`guide.iphone.${k}`)}</li>)}</ul>
    </> },
    { platform: "linux" as const, body: <Steps items={[t.rich("guide.linux.s1", { b })]} /> },
  ].filter((g) => g.platform === "android" || g.platform === "windows" || has(g.platform));

  // Đang dùng điện thoại thì không cần mã để mở bằng điện thoại
  const qr = own === "android" || own === "ios" ? null : await QRCode.toString(siteUrl() + withLocale(locale, "/download"), { type: "svg", margin: 2 });

  // Gộp các hệ máy của cùng một phiên bản thành một dòng lịch sử
  const history = [...new Map((site.releases ?? []).map((r) => [r.version, r])).values()];

  return (
    <NextIntlClientProvider messages={{ site: { download: messages.site.download } }}>
      <div className="mx-auto max-w-4xl space-y-14 px-5 py-12 leading-relaxed">
        <div className="space-y-6">
          <div>
            <h1 className="text-3xl font-black leading-tight sm:text-5xl">{t("title")}</h1>
            {locale === "en" && <p className="mt-3 text-lg">{t("vietnamese")}</p>}
          </div>
          {site.releases && any ? <DownloadPanel views={views} guess={guess} /> : (
            <>
              <p>{site.releases ? t("empty") : t.rich("offline", { link: (text) => <a href={`https://github.com/${GITHUB_REPO}/releases`} className={textLink}>{text}</a> })}</p>
              <div className="flex flex-wrap gap-4">{site.stores.map((s) => <StoreButton key={s.link} store={s} label={t("store", { name: s.name })} />)}</div>
            </>
          )}
        </div>

        {qr && (
          <section className="flex flex-wrap items-center gap-x-8 gap-y-4">
            <img src={`data:image/svg+xml,${encodeURIComponent(qr)}`} alt={t("qr.alt")} width={160} height={160} className="rounded-2xl bg-white" />
            <div className="min-w-60 flex-1 space-y-2">
              <h2 className={H2}>{t("qr.title")}</h2>
              <p className="max-w-[60ch]">{t(has("ios") ? "qr.text" : "qr.textAndroid")}</p>
            </div>
          </section>
        )}

        <section className="space-y-4">
          <h2 className={H2}>{t("guide.title")}</h2>
          <GuideTabs guides={guides} guess={guess} />
        </section>

        {history.length > 0 && (
          <section>
            <h2 className={H2}>{t("history.title")}</h2>
            <div className="mt-3">
              {history.map((r) => {
                const notes = onlyChanges((locale === "en" ? r.notesEn : null) || r.notesVi || "");
                const onlyVi = locale === "en" && !r.notesEn && notes;
                return (
                  <details key={r.version} className="border-b-2 border-[var(--border-subtle)] py-3">
                    <summary className="font-bold">{t("history.version", { version: r.version })} <span className="ml-2 font-normal text-[var(--web-soft)]">{day(r.publishedAtUtc)}</span></summary>
                    <div className="space-y-3 pb-2 pl-4 pt-3">
                      {onlyVi && <p className="text-sm text-[var(--web-soft)]">{t("history.onlyVi")}</p>}
                      {notes && <div lang={onlyVi ? "vi" : undefined}><Notes source={notes} /></div>}
                      <p><a href={r.pageUrl} className={textLink}>{t("history.github")}</a></p>
                    </div>
                  </details>
                );
              })}
            </div>
          </section>
        )}
      </div>
    </NextIntlClientProvider>
  );
}
