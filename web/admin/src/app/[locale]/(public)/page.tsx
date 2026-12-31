import type { Metadata } from "next";
import { headers } from "next/headers";
import Image from "next/image";
import { Suspense } from "react";
import { BookOpen, ChevronDown, Flame, Layers, WifiOff } from "lucide-react";
import { NextIntlClientProvider } from "next-intl";
import { getFormatter, getLocale, getMessages, getTranslations } from "next-intl/server";
import { textLink, thick } from "@/components/site/button";
import { IntroVideo } from "@/components/site/intro-video";
import { VinaFlashJsonLd } from "@/components/site/json-ld";
import { Phone } from "@/components/site/phone";
import { StoreButton } from "@/components/site/store-button";
import { Trial } from "@/components/site/trial";
import { Link } from "@/i18n/navigation";
import { pageMeta } from "@/lib/seo";
import { latestOf, MICROSOFT_STORE, platformOf, UPTODOWN_STORE } from "@/lib/platforms";
import { getSite } from "@/lib/site";
import { SYSTEM_NAME } from "@/lib/system-name";
import { cn } from "@/lib/utils";

type Props = { params: Promise<{ locale: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations("site.home");
  return pageMeta((await params).locale as "vi", "/", t("metaTitle"), t("metaDescription"));
}

/** Bốn ý chính nằm dọc một con đường như lộ trình trong app: mỗi ý là một chặng, chấm tròn nối chặng này sang chặng kia. */
const STOPS = [
  { key: "path", icon: BookOpen, shot: "dien-tu", lift: false, face: "#58a700", shadow: "#3f7a00" },
  { key: "review", icon: Layers, shot: "luyen-tap", lift: false, face: "#1899d6", shadow: "#11719f" },
  { key: "offline", icon: WifiOff, shot: "xong-bai", lift: true, face: "#a560d8", shadow: "#7d44a8" },
  { key: "streak", icon: Flame, shot: "chuoi-ngay", lift: true, face: "#d97706", shadow: "#a65a04" },
] as const;

const Trail = ({ back }: { back: boolean }) => (
  <svg viewBox="0 0 600 120" aria-hidden className={cn("mx-auto hidden h-28 w-[52%] md:block", back && "-scale-x-100")}>
    {[[30, 8], [58, 46], [112, 72], [180, 82], [252, 80], [324, 72], [396, 66], [466, 72], [528, 92]].map(([x, y]) => <circle key={x} cx={x} cy={y} r="8" fill="var(--accent-primary)" />)}
  </svg>
);

/** Hình đất nặn dựng bằng tools/3d/build.py. Nền trong suốt nên dùng chung cho nền sáng và tối; nằm dưới màn đầu nên tải sau. */
const Clay = ({ name, className }: { name: string; className: string }) => (
  <Image src={`/clay/${name}.webp`} alt="" width={384} height={384} unoptimized loading="lazy" className={cn("h-auto shrink-0", className)} />
);

const COSTS = ["lessons", "energy", "gems", "plans"] as const;
const FAQ = ["network", "account", "data", "delete", "windows", "iphone"] as const;
const H2 = "text-balance text-3xl font-black leading-tight sm:text-4xl";

async function TrialSection() {
  const [site, t, messages] = await Promise.all([getSite(), getTranslations("site.home.try"), getMessages()]);
  if (!site.trialOpen) return null;
  return (
    <section className="border-y-2 border-[var(--border-subtle)] bg-[var(--bg-surface-hover)]">
      <div className="mx-auto grid max-w-6xl items-center gap-x-14 gap-y-8 px-5 py-16 lg:grid-cols-[1fr_1.7fr]">
        <div>
          <h2 className={H2}>{t("title")}</h2>
          <p className="mt-3 text-lg">{t("hint")}</p>
        </div>
        <NextIntlClientProvider messages={{ site: { home: { try: messages.site.home.try } } }}><Trial /></NextIntlClientProvider>
      </div>
    </section>
  );
}

async function Platforms() {
  const [site, t, labels, format, locale] = await Promise.all([getSite(), getTranslations("site.home.platforms"), getTranslations("site.download"), getFormatter(), getLocale()]);
  if (!site.releases) return <p className="mt-6 max-w-prose">{t("offline")} <Link href="/download" className={textLink}>{labels("title")}</Link></p>;
  return (
    <ul className="mt-8 grid gap-x-12 md:grid-cols-2">
      {site.platforms.filter((p) => p.stage !== "none" || p.platform !== "linux").map((p) => {
        const latest = latestOf(site.releases, p.platform);
        const name = labels(`name.${p.platform}`);
        const note = locale === "en" ? p.noteEn : p.noteVi;
        return (
          <li key={p.platform} className="flex items-center gap-4 border-b-2 border-[var(--border-subtle)] py-4">
            <div className="min-w-0 flex-1">
              <p className="flex flex-wrap items-center gap-2 text-lg font-extrabold">{name}
                {p.stage === "beta" && <span className="rounded-lg bg-[var(--semantic-warning-soft)] px-2 py-0.5 text-sm font-bold text-[var(--web-warning-text)]">{t("beta")}</span>}
              </p>
              <p className="text-sm text-[var(--web-soft)]">
                {[latest ? t("version", { version: latest.version, date: format.dateTime(new Date(latest.publishedAtUtc), "date") }) : t("none"), p.minOs && t("needs", { system: `${SYSTEM_NAME[p.platform] ?? ""} ${p.minOs}`.trim() })].filter(Boolean).join(". ")}
              </p>
              {note && <p className="text-sm">{note}</p>}
            </div>
            {latest && <Link href={`/download?may=${p.platform}`} aria-label={t("get", { system: name })} className={cn(textLink, "shrink-0")}>{labels("short")}</Link>}
          </li>
        );
      })}
    </ul>
  );
}

export default async function HomePage() {
  const [t, labels, locale, request, messages] = await Promise.all([getTranslations("site.home"), getTranslations("site.download"), getLocale(), headers(), getMessages()]);
  const mine = platformOf(request.get("user-agent") ?? "");
  const faq = locale === "en" ? (["english", ...FAQ] as const) : FAQ;
  const faqItems = faq.map((key) => ({ question: t(`faq.${key}.q`), answer: String(t.raw(`faq.${key}.a`)).replace(/<\/?\w+>/g, "") }));
  const link = (href: string) => function To(text: React.ReactNode) { return <Link href={href} className={textLink}>{text}</Link>; };
  return (
    <>
      <VinaFlashJsonLd locale={locale === "en" ? "en" : "vi"} description={t("metaDescription")} faq={faqItems} />
      <section className="mx-auto grid max-w-6xl items-center gap-x-12 px-5 pt-12 md:grid-cols-[1.15fr_1fr] md:pt-6">
        <div className="md:py-14">
          <h1 className="text-balance text-[clamp(2.4rem,5.4vw,3.9rem)] font-black leading-[1.14] tracking-[-0.02em]">{t("title")}</h1>
          <p className="mt-5 max-w-[34em] text-lg leading-relaxed sm:text-xl">{t("lead")}</p>
          <div className="mt-8 flex flex-col items-start gap-x-6 gap-y-4 lg:flex-row lg:flex-wrap lg:items-center">
            <Link href="/download" className={thick("green", "px-8 py-4 text-lg")}>{t(`get.${mine}`)}</Link>
            {mine === "windows" && <StoreButton store={MICROSOFT_STORE} label={labels("store", { name: MICROSOFT_STORE.name })} />}
            {mine === "android" && <StoreButton store={UPTODOWN_STORE} label={labels("store", { name: UPTODOWN_STORE.name })} />}
            <Link href="/download" className={textLink}>{t("all")}</Link>
          </div>
          <p className="mt-5 text-[var(--web-soft)]">{t("free")}</p>
        </div>
        <div className="relative mx-auto mt-10 w-[min(100%,24rem)] md:mt-0 md:w-full">
          <Phone shot="lo-trinh" alt={t("heroShot")} cut priority className="mx-auto w-[260px] md:w-[320px] md:aspect-[320/560]" />
          <Image src="/flashy/hello.svg" alt="" width={170} height={170} unoptimized priority className="absolute -bottom-1 -left-3 h-auto w-32 md:left-0 md:w-44" />
        </div>
      </section>

      <Suspense>
        <TrialSection />
      </Suspense>

      <section id="video" className="mx-auto max-w-4xl scroll-mt-20 px-5 pt-16 sm:pt-24">
        <h2 className={cn(H2, "text-center")}>{t("video.title")}</h2>
        <p className="mx-auto mt-3 max-w-prose text-balance text-center text-lg">{t("video.hint")}</p>
        <div className="mx-auto mt-8 max-w-[20rem] sm:max-w-none">
          <NextIntlClientProvider messages={{ site: { home: { video: messages.site.home.video } } }}><IntroVideo /></NextIntlClientProvider>
        </div>
      </section>

      <section id="features" className="mx-auto max-w-6xl scroll-mt-20 px-5 py-16 sm:py-24">
        <h2 className={cn(H2, "text-center")}>{t("features.title")}</h2>
        <ol className="mt-10 md:mt-14">
          {STOPS.map(({ key, icon: Icon, shot, lift, face, shadow }, i) => (
            <li key={key}>
              {i > 0 && <Trail back={i % 2 === 0} />}
              <div className={cn("grid items-center gap-8 py-8 md:grid-cols-2 md:gap-16 md:py-0", i % 2 === 1 && "md:[&>*:first-child]:order-2")}>
                <div className={cn("flex flex-col", i % 2 === 0 ? "md:items-end" : "md:items-start")}>
                  <div className="max-w-[30rem]">
                    <span style={{ backgroundColor: face, boxShadow: `0 6px 0 ${shadow}` }} className="mb-6 grid h-16 w-[4.5rem] place-items-center rounded-[50%] text-white"><Icon className="h-8 w-8" strokeWidth={2.6} aria-hidden /></span>
                    <h3 className="text-2xl font-extrabold leading-snug sm:text-[1.75rem]">{t(`features.${key}.title`)}</h3>
                    <p className="mt-3 text-lg leading-relaxed">{t(`features.${key}.text`)}</p>
                  </div>
                </div>
                <div className={cn("relative w-[260px] md:w-[300px]", i % 2 === 1 && "md:justify-self-end")}>
                  <Phone shot={shot} alt={t(`features.${key}.shot`)} cut lift={lift} />
                  {key === "streak" && <Clay name="flame" className="absolute -left-5 bottom-2 w-28 md:-left-24 md:w-40" />}
                </div>
              </div>
            </li>
          ))}
        </ol>
      </section>

      <section id="cost" className="scroll-mt-20 border-y-2 border-[var(--border-subtle)] bg-[var(--bg-surface-hover)]">
        <div className="mx-auto max-w-6xl px-5 py-16 sm:py-20">
          <div className="flex items-center justify-between gap-6">
            <h2 className={H2}>{t("cost.title")}</h2>
            <Clay name="chest-open" className="-my-6 w-28 sm:-my-12 sm:w-48" />
          </div>
          <dl className="mt-8">
            {COSTS.map((key) => (
              <div key={key} className="grid gap-x-10 gap-y-1 border-t-2 border-[var(--border-subtle)] py-6 md:grid-cols-[1fr_2fr]">
                <dt className="text-xl font-extrabold">{t(`cost.${key}.name`)}</dt>
                <dd>
                  <p className="text-xl font-extrabold text-[var(--web-link)]">{t(`cost.${key}.price`)}</p>
                  <p className="mt-1 max-w-[62ch] leading-relaxed">{t(`cost.${key}.text`)}</p>
                </dd>
              </div>
            ))}
          </dl>
        </div>
      </section>

      <section className="mx-auto max-w-6xl px-5 pt-16 sm:pt-20">
        <h2 className={H2}>{t("platforms.title")}</h2>
        <Suspense fallback={<div className="h-52" />}><Platforms /></Suspense>
      </section>

      <section id="faq" className="mx-auto max-w-6xl scroll-mt-20 gap-x-10 px-5 py-16 sm:py-20 md:grid md:grid-cols-[1fr_2fr]">
        <h2 className={H2}>{t("faq.title")}</h2>
        <div className="mt-6 md:mt-0">
          {faq.map((key) => (
            <details key={key} className="group border-b-2 border-[var(--border-subtle)]">
              <summary className="flex list-none items-center justify-between gap-4 py-4 text-lg font-bold [&::-webkit-details-marker]:hidden">
                {t(`faq.${key}.q`)}<ChevronDown className="h-5 w-5 shrink-0 text-[var(--web-soft)] group-open:rotate-180" aria-hidden />
              </summary>
              <p className="pb-5 leading-relaxed">{t.rich(`faq.${key}.a`, { privacy: link("/privacy"), delete: link("/delete-account"), download: link("/download"), store: (text) => <a href={MICROSOFT_STORE.link} className={textLink}>{text}</a> })}</p>
            </details>
          ))}
        </div>
      </section>

      <section id="members" className="scroll-mt-20 border-t-2 border-[var(--border-subtle)] px-5 py-16 text-center sm:py-20">
        <p className="text-sm font-bold uppercase tracking-[0.14em] text-[var(--web-link)]">VinaFlash</p>
        <h2 className={cn(H2, "mt-2")}>{t("members.title")}</h2>
        <figure className="mx-auto mt-8 max-w-sm">
          <Image src="/members/founder.webp" alt={t("members.photo")} width={512} height={512} sizes="144px" className="mx-auto h-36 w-36 rounded-full object-cover ring-4 ring-[var(--border-subtle)]" />
          <figcaption className="mt-5">
            <p className="text-xs font-bold uppercase tracking-[0.14em] text-[var(--web-link)]">{t("members.role")}</p>
            <h3 className="mt-2 text-xl font-extrabold">{t("members.name")}</h3>
            <p className="mt-1 font-bold">{t("members.job")}</p>
            <p className="mt-2 text-balance leading-relaxed text-[var(--web-soft)]">{t("members.text")}</p>
          </figcaption>
        </figure>
      </section>

      <section className="bg-[var(--web-primary)] text-white">
        <div className="mx-auto flex max-w-6xl flex-col items-center gap-x-10 gap-y-6 px-5 pt-10 md:flex-row">
          <Image src="/flashy/celebrate.svg" alt="" width={200} height={200} unoptimized className="order-last h-auto w-40 md:order-first md:w-52" />
          <h2 className={cn(H2, "flex-1 text-center md:pb-10 md:text-left")}>{t("last.title")}</h2>
          <Link href="/download" className="rounded-2xl bg-white px-8 py-4 text-lg font-extrabold text-[#2f6f00] shadow-[0_4px_0_var(--web-primary-shadow)] transition-[transform,box-shadow] focus-visible:outline-white active:translate-y-1 active:shadow-none md:mb-10">{t(`get.${mine}`)}</Link>
        </div>
      </section>
    </>
  );
}
