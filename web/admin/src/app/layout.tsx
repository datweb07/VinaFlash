import type { Metadata } from "next";
import { Nunito } from "next/font/google";
import { Providers } from "@/components/providers";
import "./globals.css";

const nunito = Nunito({
  subsets: ["latin", "vietnamese"],
  weight: ["600", "700", "800", "900"],
  display: "swap",
  variable: "--font-nunito",
});

export const metadata: Metadata = {
  title: "VinaFlash Admin",
  description: "Hệ thống quản trị nền tảng học tiếng Anh VinaFlash",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="vi" suppressHydrationWarning className={nunito.variable}>
      <body className="font-[family-name:var(--font-nunito)] antialiased">
        <Providers>{children}</Providers>
      </body>
    </html>
  );
}
