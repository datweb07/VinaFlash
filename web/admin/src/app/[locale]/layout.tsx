import type { Metadata, Viewport } from "next";
import { Nunito } from "next/font/google";
import { notFound } from "next/navigation";
import { hasLocale, NextIntlClientProvider } from "next-intl";
import { getMessages, setRequestLocale } from "next-intl/server";
import { Theme } from "@/components/providers";
import { routing } from "@/i18n/routing";
import { siteUrl } from "@/lib/public-config";
import "../globals.css";

const nunito = Nunito({ subsets: ["latin", "vietnamese"], display: "swap", variable: "--font-nunito" });

export const generateStaticParams = () => routing.locales.map((locale) => ({ locale }));
export const metadata: Metadata = { metadataBase: new URL(siteUrl()), title: "VinaFlash" };
export const viewport: Viewport = { themeColor: [{ media: "(prefers-color-scheme: light)", color: "#ffffff" }, { media: "(prefers-color-scheme: dark)", color: "#131f24" }] };

export default async function LocaleLayout({ children, params }: { children: React.ReactNode; params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  if (!hasLocale(routing.locales, locale)) notFound();
  setRequestLocale(locale);
  return (
    <html lang={locale} suppressHydrationWarning className={nunito.variable}>
      <body className="font-[family-name:var(--font-nunito)] antialiased">
        <Theme>
          {/* Lời cho error.tsx. Mỗi nhóm trang bên trong tự đặt phần lời của mình. */}
          <NextIntlClientProvider messages={{ site: { lost: (await getMessages()).site.lost } }}>{children}</NextIntlClientProvider>
        </Theme>
      </body>
    </html>
  );
}
