import type { Metadata } from "next";
import { NextIntlClientProvider } from "next-intl";
import { getMessages, getTranslations, setRequestLocale } from "next-intl/server";
import { pick } from "@/i18n/pick";
import { safeNext, withLocale } from "@/lib/paths";
import { turnstileSiteKey } from "@/lib/public-config";
import { LoginForm } from "./login-form";

export const dynamic = "force-dynamic";

type Props = { params: Promise<{ locale: string }>; searchParams: Promise<{ next?: string | string[] }> };

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("login");
  return { title: `${t("title")} - VinaFlash`, robots: { index: false, follow: false } };
}

export default async function LoginPage({ params, searchParams }: Props) {
  const locale = (await params).locale as "vi" | "en";
  setRequestLocale(locale);
  const { next } = await searchParams;
  return (
    <NextIntlClientProvider messages={pick(await getMessages(), "common", "errors", "login")}>
      <LoginForm siteKey={turnstileSiteKey()} next={safeNext(typeof next === "string" ? next : null) ?? withLocale(locale, "/admin")} />
    </NextIntlClientProvider>
  );
}
