import { readNotes, type Inline } from "@/lib/notes";
import { cn } from "@/lib/utils";

const Parts = ({ parts }: { parts: Inline[] }) => parts.map((p, i) =>
  p.href ? <a key={i} href={p.href} className="font-bold text-[var(--web-link)] underline">{p.text}</a> : p.bold ? <strong key={i}>{p.text}</strong> : p.text);

/** Nội dung "Có gì mới": tiêu đề, gạch đầu dòng, chữ đậm và link https. */
export function Notes({ source, className }: { source: string; className?: string }) {
  return (
    <div className={cn("space-y-2 text-sm leading-relaxed", className)}>
      {readNotes(source).map((b, i) =>
        b.kind === "list" ? <ul key={i} className="list-disc space-y-1 pl-5">{b.items.map((parts, j) => <li key={j}><Parts parts={parts} /></li>)}</ul>
          : <p key={i} className={b.kind === "heading" ? "pt-1 font-extrabold" : undefined}><Parts parts={b.parts} /></p>)}
    </div>
  );
}
