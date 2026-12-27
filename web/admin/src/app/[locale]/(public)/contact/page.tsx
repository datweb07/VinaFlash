import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { textLink } from "@/components/site/button";
import { ContactLine } from "@/components/site/contact-line";
import { TextPage } from "@/components/site/frame";
import { Link } from "@/i18n/navigation";
import { pageMeta } from "@/lib/seo";

export async function generateMetadata({ params }: { params: Promise<{ locale: string }> }): Promise<Metadata> {
  const t = await getTranslations("site.contact");
  return pageMeta((await params).locale as "vi", "/contact", t("title"), t("metaDescription"));
}

export default async function ContactPage() {
  const t = await getTranslations("site.contact");
  const link = (href: string) => function To(text: React.ReactNode) { return <Link href={href} className={textLink}>{text}</Link>; };
  return (
    <TextPage title={t("title")}>
      <div className="text-lg"><ContactLine subject={t("subject")} /><p>{t("language")}</p></div>
      <dl className="space-y-5">
        <div><dt className="font-extrabold">{t("money.title")}</dt><dd>{t("money.text")}</dd></div>
        <div><dt className="font-extrabold">{t("lesson.title")}</dt><dd>{t.rich("lesson.text", { link: link("/feedback") })}</dd></div>
        <div><dt className="font-extrabold">{t("remove.title")}</dt><dd>{t.rich("remove.text", { link: link("/delete-account") })}</dd></div>
      </dl>
      <p className="rounded-xl bg-[var(--semantic-warning-soft)] px-4 py-3 font-bold">{t("safe")}</p>
    </TextPage>
  );
}
