import { notFound } from "next/navigation";
import { setRequestLocale } from "next-intl/server";

/** Mọi địa chỉ lạ đều về đây để hiện trang không tìm thấy đúng ngôn ngữ. */
export default async function UnknownPage({ params }: { params: Promise<{ locale: string }> }) {
  setRequestLocale((await params).locale as "vi");
  notFound();
}
