import { defineRouting } from "next-intl/routing";

/** Địa chỉ quyết định ngôn ngữ: không có /en là tiếng Việt, kể cả trên máy cài tiếng Anh. */
export const routing = defineRouting({
  locales: ["vi", "en"],
  defaultLocale: "vi",
  localePrefix: "as-needed",
  localeDetection: false,
  localeCookie: false,
  alternateLinks: false,
});

export type Locale = (typeof routing.locales)[number];
