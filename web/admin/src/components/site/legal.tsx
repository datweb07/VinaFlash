import { getFormatter, getLocale, getTranslations } from "next-intl/server";
import { legalEn } from "@/content/legal.en";
import { legalVi, type LegalKey } from "@/content/legal.vi";
import { Link } from "@/i18n/navigation";
import { readNotes, type Block, type Inline } from "@/lib/notes";
import { contactEmail } from "@/lib/public-config";
import { textLink } from "./button";

const words = (parts: Inline[]) => parts.map((p) => p.text).join("");
const Parts = ({ parts }: { parts: Inline[] }) => parts.map((p, i) => {
  if (p.href?.startsWith("/")) return <Link key={i} href={p.href} className={textLink}>{p.text}</Link>;
  if (p.href) return <a key={i} href={p.href} className={textLink}>{p.text}</a>;
  return p.bold ? <strong key={i}>{p.text}</strong> : p.text;
});

const Piece = ({ block }: { block: Block }) => {
  if (block.kind !== "list") return <p><Parts parts={block.parts} /></p>;
  const items = block.items.map((parts, i) => <li key={i}><Parts parts={parts} /></li>);
  return block.ordered ? <ol className="list-decimal space-y-2 pl-6">{items}</ol> : <ul className="list-disc space-y-2 pl-6">{items}</ul>;
};

/** Trang chính sách: mục lục bên trái, chữ khoảng 70 ký tự một dòng, ngày cập nhật ở đầu. */
export async function LegalPage({ doc, path }: { doc: LegalKey; path: string }) {
  const [locale, t, contact, format] = await Promise.all([getLocale(), getTranslations("site.legal"), getTranslations("site.contact"), getFormatter()]);
  const { title, updated, body } = (locale === "en" ? legalEn : legalVi)[doc];
  const email = contactEmail();
  const line = email
    ? contact.markup("email", { address: email, email: (text) => `[${text}](mailto:${email}?subject=${encodeURIComponent(`VinaFlash: ${title}`)})` })
    : contact("noEmail");

  const sections: { id: string; title: string; blocks: Block[] }[] = [{ id: "", title: "", blocks: [] }];
  for (const block of readNotes(body.replace("{contact}", line)))
    if (block.kind === "heading") sections.push({ id: `muc-${sections.length}`, title: words(block.parts), blocks: [] });
    else sections.at(-1)!.blocks.push(block);
  const [intro, ...rest] = sections;

  return (
    <div className="mx-auto grid max-w-6xl gap-x-14 px-5 py-12 lg:grid-cols-[17rem_minmax(0,1fr)]">
      <div className="lg:col-start-2">
        <h1 className="max-w-[20em] text-3xl font-black leading-tight sm:text-4xl">{title}</h1>
        <p className="mt-2 text-[var(--web-soft)]">{t("updated", { date: format.dateTime(new Date(`${updated}T00:00:00+07:00`), "longDate") })}</p>
        {locale === "en" && (
          <p className="mt-4 max-w-[70ch] rounded-xl bg-[var(--accent-soft)] px-4 py-3 font-semibold text-[var(--accent-secondary-text)]">
            {t.rich("mainLanguage", { link: (text) => <a href={path} hrefLang="vi" className="underline underline-offset-4">{text}</a> })}
          </p>
        )}
      </div>
      <nav aria-label={t("contents")} className="mt-8 lg:sticky lg:top-24 lg:row-span-2 lg:row-start-1 lg:mt-0 lg:self-start">
        <p className="font-extrabold">{t("contents")}</p>
        <ul className="mt-2 border-l-2 border-[var(--border-subtle)]">
          {rest.map((s) => <li key={s.id}><a href={`#${s.id}`} className="block py-1.5 pl-4 text-[15px] text-[var(--web-soft)] hover:text-[var(--text-primary)] hover:underline">{s.title}</a></li>)}
        </ul>
      </nav>
      <div className="mt-8 max-w-[70ch] space-y-10 text-[17px] leading-relaxed lg:col-start-2">
        {intro!.blocks.map((b, i) => <Piece key={i} block={b} />)}
        {rest.map((s) => (
          <section key={s.id} id={s.id} className="scroll-mt-24 space-y-3">
            <h2 className="text-xl font-extrabold">{s.title}</h2>
            {s.blocks.map((b, i) => <Piece key={i} block={b} />)}
          </section>
        ))}
      </div>
    </div>
  );
}
