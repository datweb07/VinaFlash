import { NextIntlClientProvider } from "next-intl";
import { getMessages, setRequestLocale } from "next-intl/server";
import { connection } from "next/server";
import { SiteFrame } from "@/components/site/frame";

/** `connection()`: email liên hệ, khóa chống bot và danh sách bản tải đọc lúc có người mở trang, không đóng cứng lúc build. */
export default async function PublicLayout({ children, params }: { children: React.ReactNode; params: Promise<{ locale: string }> }) {
  setRequestLocale((await params).locale as "vi");
  await connection();
  const { theme } = (await getMessages()).common;
  return (
    <NextIntlClientProvider messages={{ common: { theme } }}>
      <SiteFrame>{children}</SiteFrame>
    </NextIntlClientProvider>
  );
}
