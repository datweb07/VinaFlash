import type { Metadata } from "next";
import { NextIntlClientProvider } from "next-intl";
import { getMessages, getTranslations } from "next-intl/server";
import { textLink } from "@/components/site/button";
import { TextPage } from "@/components/site/frame";
import { Link } from "@/i18n/navigation";
import { contactEmail, publicApiUrl, turnstileSiteKey } from "@/lib/public-config";
import { pageMeta } from "@/lib/seo";
import { DeleteAccountForm } from "./delete-form";

export async function generateMetadata({ params }: { params: Promise<{ locale: string }> }): Promise<Metadata> {
  const t = await getTranslations("site.remove");
  return pageMeta((await params).locale as "vi", "/delete-account", t("title"), t("metaDescription"));
}

export default async function DeleteAccountPage() {
  const [t, messages] = await Promise.all([getTranslations("site.remove"), getMessages()]);
  const email = contactEmail();
  return (
    <TextPage title={t("title")}>
      <p>{t.rich("intro", { b: (text) => <b>{text}</b> })}</p>
      <dl className="grid gap-4 border-y-2 border-[var(--border-subtle)] py-5 sm:grid-cols-2">
        <div><dt className="font-extrabold">{t("gone.title")}</dt><dd>{t("gone.text")}</dd></div>
        <div><dt className="font-extrabold">{t("kept.title")}</dt><dd>{t("kept.text")}</dd></div>
      </dl>
      <NextIntlClientProvider messages={{ errors: messages.errors, site: { remove: messages.site.remove } }}>
        <DeleteAccountForm apiUrl={publicApiUrl()} siteKey={turnstileSiteKey()} />
      </NextIntlClientProvider>
      <p className="text-[var(--web-soft)]">
        {t("forgot")}{" "}
        {email && t.rich("noAccess", { address: email, email: (text) => <a className={textLink} href={`mailto:${email}?subject=${encodeURIComponent(t("subject"))}`}>{text}</a> })}
      </p>
      <p><Link className={textLink} href="/privacy">{t("privacy")}</Link></p>
    </TextPage>
  );
}
