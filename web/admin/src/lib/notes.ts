/** Hàm thuần đọc nội dung "Có gì mới". Kết quả là dữ liệu, trang tự dựng thẻ nên không có HTML nào từ ngoài lọt vào. */

export type Inline = { text: string; bold?: boolean; href?: string };
export type Block = { kind: "heading" | "text"; parts: Inline[] } | { kind: "list"; ordered?: boolean; items: Inline[][] };

/** Bản phát hành trên GitHub kèm bảng tệp và cách cài. Trang tải đã có phần đó nên chỉ giữ phần nói về thay đổi. */
export const onlyChanges = (source: string) => source.replace(/\r/g, "").split(/^#{1,3}\s+(?:Tải về|Tải xuống|Cách cài|Download|How to install)/im)[0]!.trim();

function inline(text: string): Inline[] {
  const parts: Inline[] = [];
  let from = 0;
  for (const m of text.matchAll(/\*\*(.+?)\*\*|\[([^\]]+)\]\(((?:https:\/\/|mailto:|\/(?!\/))[^\s)]+)\)|`([^`]+)`/g)) {
    if (m.index > from) parts.push({ text: text.slice(from, m.index) });
    if (m[1]) parts.push({ text: m[1].replace(/`/g, ""), bold: true });
    else if (m[2]) parts.push({ text: m[2], href: m[3] });
    else parts.push({ text: m[4]! });
    from = m.index + m[0].length;
  }
  if (from < text.length) parts.push({ text: text.slice(from) });
  return parts;
}

export function readNotes(source: string): Block[] {
  const blocks: Block[] = [];
  let open = false;
  for (const raw of source.replace(/\r/g, "").split("\n")) {
    const line = raw.trim(), last = blocks.at(-1);
    if (!line || /^\|/.test(line) || /^<.*>$/.test(line)) { open = false; continue; }
    const heading = /^#{1,6}\s+(.+)$/.exec(line), item = /^([-*+]|\d+\.)\s+(.+)$/.exec(line);
    if (heading) { blocks.push({ kind: "heading", parts: inline(heading[1]!) }); open = false; }
    else if (item) {
      const ordered = /\d/.test(item[1]!);
      if (last?.kind === "list" && last.ordered === ordered) last.items.push(inline(item[2]!));
      else blocks.push({ kind: "list", ordered, items: [inline(item[2]!)] });
      open = true;
    } else if (open && last?.kind === "list") last.items.at(-1)!.push(...inline(` ${line}`));
    else if (open && last?.kind === "text") last.parts.push(...inline(` ${line}`));
    else { blocks.push({ kind: "text", parts: inline(line) }); open = true; }
  }
  return blocks;
}
