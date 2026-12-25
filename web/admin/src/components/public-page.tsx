import * as React from "react";
import Link from "next/link";
import Script from "next/script";
import { analyticsToken } from "@/lib/public-config";

const LINKS = [
  { href: "/about", label: "Giới thiệu" },
  { href: "/download", label: "Tải về" },
  { href: "/contact", label: "Liên hệ" },
];
const LEGAL = [
  { href: "/terms", label: "Điều khoản" },
  { href: "/privacy", label: "Quyền riêng tư" },
  { href: "/refund", label: "Hoàn tiền" },
  { href: "/delete-account", label: "Xóa tài khoản" },
  { href: "/feedback", label: "Góp ý" },
];

/** Khung chung của các trang ai cũng xem được. */
export function PublicPage({ title, updated, children }: { title: string; updated?: string; children: React.ReactNode }) {
  const analytics = analyticsToken();
  return (
    <div className="flex min-h-screen flex-col bg-[var(--bg-canvas)] text-[var(--text-primary)]">
      <header className="border-b-2 border-[var(--border-subtle)]">
        <nav className="mx-auto flex max-w-3xl flex-wrap items-center gap-x-5 gap-y-2 px-5 py-3 text-sm font-bold" aria-label="Trang chính">
          <Link href="/about" className="mr-auto flex items-center gap-2 text-base font-black">
            <img src="/logo.png" alt="" className="h-8 w-8 object-contain" /> VinaFlash
          </Link>
          {LINKS.map((l) => <Link key={l.href} href={l.href} className="hover:underline">{l.label}</Link>)}
        </nav>
      </header>
      <main className="mx-auto w-full max-w-3xl flex-1 space-y-6 px-5 py-10 text-[15px] leading-relaxed">
        <div className="space-y-1">
          <h1 className="text-2xl font-extrabold">{title}</h1>
          {updated && <p className="text-sm text-[var(--text-secondary)]">Cập nhật ngày {updated}.</p>}
        </div>
        {children}
      </main>
      <footer className="border-t-2 border-[var(--border-subtle)]">
        <nav className="mx-auto flex max-w-3xl flex-wrap gap-x-5 gap-y-2 px-5 py-4 text-sm text-[var(--text-secondary)]" aria-label="Thông tin khác">
          {LEGAL.map((l) => <Link key={l.href} href={l.href} className="hover:underline">{l.label}</Link>)}
        </nav>
      </footer>
      {analytics && (
        <Script src="https://static.cloudflareinsights.com/beacon.min.js" data-cf-beacon={JSON.stringify({ token: analytics })} strategy="afterInteractive" />
      )}
    </div>
  );
}

export function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="space-y-2">
      <h2 className="text-lg font-bold">{title}</h2>
      {children}
    </section>
  );
}

export function ContactLine({ email, subject }: { email: string | null; subject: string }) {
  return email ? (
    <p>Email: <a className="font-bold underline" href={`mailto:${email}?subject=${encodeURIComponent(subject)}`}>{email}</a></p>
  ) : (
    <p>Địa chỉ liên hệ đang được cập nhật.</p>
  );
}
