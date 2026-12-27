import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { LegalPage } from "@/components/site/legal";
import { legalEn } from "@/content/legal.en";
import { legalVi } from "@/content/legal.vi";
import { pageMeta } from "@/lib/seo";

export async function generateMetadata({ params }: { params: Promise<{ locale: string }> }): Promise<Metadata> {
  const locale = (await params).locale as "vi" | "en";
  const t = await getTranslations("site.legal");
  return pageMeta(locale, "/privacy", (locale === "en" ? legalEn : legalVi).privacy.title, t("privacyDescription"));
}

export default function Page() {
  return <LegalPage doc="privacy" path="/privacy" />;
}
