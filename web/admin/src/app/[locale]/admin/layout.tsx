import type { Metadata } from "next";
import { cookies } from "next/headers";
import { NextIntlClientProvider } from "next-intl";
import { getMessages, getTranslations, setRequestLocale } from "next-intl/server";
import { AdminShell } from "@/components/admin/shell";
import { AdminProviders } from "@/components/providers";
import { pick } from "@/i18n/pick";
import { readPane } from "@/lib/text";

type Props = { children: React.ReactNode; params: Promise<{ locale: string }> };

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("admin.shell");
  return { title: `${t("title")} - VinaFlash`, robots: { index: false, follow: false } };
}

/** Độ rộng menu và nhóm đang thu đọc từ cookie ngay ở máy chủ, trang vẽ đúng từ đầu và không giật. */
export default async function AdminLayout({ children, params }: Props) {
  setRequestLocale((await params).locale as "vi");
  const store = await cookies();
  return (
    <NextIntlClientProvider messages={pick(await getMessages(), "common", "errors", "admin")}>
      <AdminProviders>
        <AdminShell pane={readPane(store.get("vf_shell")?.value)} closedGroups={(store.get("vf_nav")?.value ?? "").split(".")}>{children}</AdminShell>
      </AdminProviders>
    </NextIntlClientProvider>
  );
}
