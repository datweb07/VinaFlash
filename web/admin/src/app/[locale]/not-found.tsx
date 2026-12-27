import type { Metadata } from "next";
import { NextIntlClientProvider } from "next-intl";
import { getMessages, getTranslations } from "next-intl/server";
import { thick } from "@/components/site/button";
import { LostPage, SiteFrame } from "@/components/site/frame";
import { Link } from "@/i18n/navigation";

export const metadata: Metadata = { robots: { index: false } };

export default async function NotFound() {
  const t = await getTranslations("site.lost");
  const { theme } = (await getMessages()).common;
  return (
    <NextIntlClientProvider messages={{ common: { theme } }}>
      <title>{`${t("title")} - VinaFlash`}</title>
      <SiteFrame>
        <LostPage title={t("title")} text={t("text")}>
          <Link href="/" className={thick()}>{t("home")}</Link>
          <Link href="/download" className={thick("plain")}>{t("download")}</Link>
        </LostPage>
      </SiteFrame>
    </NextIntlClientProvider>
  );
}
