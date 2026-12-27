import type { Metadata } from "next";
import { NextIntlClientProvider } from "next-intl";
import { getMessages, getTranslations } from "next-intl/server";
import { ContactLine } from "@/components/site/contact-line";
import { TextPage } from "@/components/site/frame";
import { publicApiUrl, turnstileSiteKey } from "@/lib/public-config";
import { pageMeta } from "@/lib/seo";
import { getSite } from "@/lib/site";
import { FeedbackForm } from "./feedback-form";

export async function generateMetadata({ params }: { params: Promise<{ locale: string }> }): Promise<Metadata> {
  const t = await getTranslations("site.feedback");
  return pageMeta((await params).locale as "vi", "/feedback", t("title"), t("metaDescription"));
}

export default async function FeedbackPage() {
  const [t, site, messages] = await Promise.all([getTranslations("site.feedback"), getSite(), getMessages()]);
  const siteKey = turnstileSiteKey();
  return (
    <TextPage title={t("title")}>
      <p>{t("intro")}</p>
      {!site.feedbackOpen ? <p className="font-bold">{t("closed")}</p> : siteKey && (
        <NextIntlClientProvider messages={{ errors: messages.errors, site: { feedback: messages.site.feedback } }}>
          <FeedbackForm apiUrl={publicApiUrl()} siteKey={siteKey} />
        </NextIntlClientProvider>
      )}
      <ContactLine subject={t("subject")} />
    </TextPage>
  );
}
