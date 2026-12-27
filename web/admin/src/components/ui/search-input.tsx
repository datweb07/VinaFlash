"use client";

import * as React from "react";
import { Search } from "lucide-react";
import { cn } from "@/lib/utils";
import { Input } from "./primitives";

/** Ô tìm: ngừng gõ một chút mới tìm, để không gọi máy chủ theo từng chữ. */
export function SearchInput({ value, onChange, label, className }: { value: string; onChange: (value: string) => void; label: string; className?: string }) {
  const [text, setText] = React.useState(value);
  const sent = React.useRef(value);
  React.useEffect(() => { if (value !== sent.current) { sent.current = value; setText(value); } }, [value]);
  React.useEffect(() => {
    if (text.trim() === sent.current) return;
    const timer = setTimeout(() => { sent.current = text.trim(); onChange(text.trim()); }, 350);
    return () => clearTimeout(timer);
  }, [text, onChange]);
  return (
    <div className={cn("relative min-w-0", className)}>
      <Search className="pointer-events-none absolute left-3 top-3 h-4 w-4 text-[var(--web-soft)]" aria-hidden />
      <Input type="search" aria-label={label} placeholder={label} value={text} onChange={(e) => setText(e.target.value)} className="pl-9" />
    </div>
  );
}
