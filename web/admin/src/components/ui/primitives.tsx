"use client";

import * as React from "react";
import { cn } from "@/lib/utils";

/* Nút của trang quản trị: phẳng, cao 36 đến 40 px, nhìn khác nhau rõ để khó bấm nhầm. Nút dày kiểu app chỉ dùng ở trang công khai. */

const VARIANT = {
  primary: "border-transparent bg-[var(--web-primary)] text-white hover:bg-[var(--web-primary-hover)]",
  outline: "border-[var(--border-subtle)] bg-[var(--bg-surface)] text-[var(--text-primary)] hover:bg-[var(--bg-surface-hover)]",
  ghost: "border-transparent bg-transparent text-[var(--web-soft)] hover:bg-[var(--bg-surface-hover)] hover:text-[var(--text-primary)]",
  /** Chỉ dùng trong hộp xác nhận. */
  danger: "border-transparent bg-[var(--web-danger)] text-white hover:bg-[var(--web-danger-hover)]",
} as const;

export interface ButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: keyof typeof VARIANT;
  size?: "sm" | "md";
}

export const buttonClass = (variant: keyof typeof VARIANT = "primary", size: "sm" | "md" = "md") =>
  cn(
    "inline-flex shrink-0 items-center justify-center gap-2 whitespace-nowrap rounded-xl border-2 text-sm font-bold transition-colors disabled:cursor-not-allowed disabled:border-transparent disabled:bg-[var(--bg-surface-hover)] disabled:text-[var(--web-soft)]",
    size === "sm" ? "h-9 px-3" : "h-10 px-4",
    VARIANT[variant]
  );

export const Button = React.forwardRef<HTMLButtonElement, ButtonProps>(({ className, variant, size, type = "button", ...props }, ref) => (
  <button ref={ref} type={type} className={cn(buttonClass(variant, size), className)} {...props} />
));
Button.displayName = "Button";

export function Card({ className, title, hint, action, children }: {
  className?: string; title?: React.ReactNode; hint?: React.ReactNode; action?: React.ReactNode; children?: React.ReactNode;
}) {
  return (
    <section className={cn("min-w-0 rounded-2xl border-2 border-[var(--border-subtle)] bg-[var(--bg-surface)] p-4 sm:p-5", className)}>
      {(title || action) && (
        <div className={cn("flex flex-wrap items-start justify-between gap-x-4 gap-y-2", children && "mb-4")}>
          <div className="min-w-0">
            {title && <h2 className="text-base font-extrabold">{title}</h2>}
            {hint && <p className="mt-0.5 max-w-prose text-sm text-[var(--web-soft)]">{hint}</p>}
          </div>
          {action}
        </div>
      )}
      {children}
    </section>
  );
}

export type Tone = "neutral" | "accent" | "success" | "warning" | "error";
const TONE: Record<Tone, string> = {
  neutral: "bg-[var(--bg-surface-hover)] text-[var(--text-primary)]",
  accent: "bg-[var(--accent-soft)] text-[var(--accent-secondary-text)]",
  success: "bg-[var(--semantic-success-soft)] text-[var(--web-link)]",
  warning: "bg-[var(--semantic-warning-soft)] text-[var(--web-warning-text)]",
  error: "bg-[var(--semantic-error-soft)] text-[var(--web-danger-text)]",
};

export function Badge({ children, tone = "neutral", className }: { children: React.ReactNode; tone?: Tone; className?: string }) {
  return <span className={cn("inline-flex items-center rounded-lg px-2 py-0.5 text-[13px] font-bold", TONE[tone], className)}>{children}</span>;
}

/** Khung lưu ý trong trang: nói điều cần biết trước khi bấm. */
export function Note({ children, tone = "accent", className }: { children: React.ReactNode; tone?: Tone; className?: string }) {
  return <div className={cn("rounded-xl px-4 py-3 text-sm font-semibold", TONE[tone], className)}>{children}</div>;
}

const CONTROL =
  "w-full rounded-xl border-2 border-[var(--border-subtle)] bg-[var(--bg-surface)] px-3 text-sm font-semibold text-[var(--text-primary)] placeholder:font-normal placeholder:text-[var(--web-soft)] focus:border-[var(--web-focus)] focus:outline-none disabled:bg-[var(--bg-surface-hover)] disabled:text-[var(--web-soft)] aria-[invalid=true]:border-[var(--web-danger)]";

export const Input = React.forwardRef<HTMLInputElement, React.InputHTMLAttributes<HTMLInputElement>>(({ className, ...props }, ref) => (
  <input ref={ref} className={cn(CONTROL, "h-10", className)} {...props} />
));
Input.displayName = "Input";

export const Textarea = React.forwardRef<HTMLTextAreaElement, React.TextareaHTMLAttributes<HTMLTextAreaElement>>(({ className, ...props }, ref) => (
  <textarea ref={ref} className={cn(CONTROL, "min-h-20 py-2", className)} {...props} />
));
Textarea.displayName = "Textarea";

export const Select = React.forwardRef<HTMLSelectElement, React.SelectHTMLAttributes<HTMLSelectElement>>(({ className, ...props }, ref) => (
  <select ref={ref} className={cn(CONTROL, "h-10 pr-8", className)} {...props} />
));
Select.displayName = "Select";

/** Nhãn, ô nhập, lời giải thích và câu báo lỗi đi cùng nhau, trình đọc màn hình đọc đủ. */
export function Field({ label, hint, error, className, children }: {
  label: React.ReactNode; hint?: React.ReactNode; error?: React.ReactNode; className?: string; children: React.ReactElement<Record<string, unknown>>;
}) {
  const id = React.useId();
  const inputId = (children.props.id as string | undefined) ?? id;
  return (
    <div className={cn("min-w-0 space-y-1", className)}>
      <label htmlFor={inputId} className="block text-sm font-bold">{label}</label>
      {React.cloneElement(children, { id: inputId, "aria-invalid": error ? true : undefined, "aria-describedby": hint || error ? `${id}-note` : undefined })}
      {(hint || error) && (
        <p id={`${id}-note`} className={cn("text-[13px]", error ? "font-semibold text-[var(--web-danger-text)]" : "text-[var(--web-soft)]")}>{error || hint}</p>
      )}
    </div>
  );
}

export function Checkbox({ label, hint, className, ...props }: { label: React.ReactNode; hint?: React.ReactNode } & React.InputHTMLAttributes<HTMLInputElement>) {
  return (
    <label className={cn("flex items-start gap-2.5 text-sm font-semibold", className)}>
      <input type="checkbox" className="mt-0.5 h-[18px] w-[18px] shrink-0 accent-[var(--web-primary)]" {...props} />
      <span>{label}{hint && <span className="block text-[13px] font-normal text-[var(--web-soft)]">{hint}</span>}</span>
    </label>
  );
}

/** Công tắc bật tắt. `label` là lời cho trình đọc màn hình. */
export function Switch({ checked, label, disabled, onChange }: { checked: boolean; label: string; disabled?: boolean; onChange: (next: boolean) => void }) {
  return (
    <button
      type="button" role="switch" aria-checked={checked} aria-label={label} disabled={disabled} onClick={() => onChange(!checked)}
      className={cn("relative h-7 w-12 shrink-0 rounded-full border-2 transition-colors disabled:cursor-not-allowed disabled:opacity-60",
        checked ? "border-[var(--web-primary)] bg-[var(--web-primary)]" : "border-[var(--web-soft)] bg-[var(--bg-surface-hover)]")}
    >
      <span className={cn("absolute top-0.5 h-5 w-5 rounded-full transition-all", checked ? "left-[22px] bg-white" : "left-0.5 bg-[var(--web-soft)]")} />
    </button>
  );
}

export function Skeleton({ className }: { className?: string }) {
  return <div aria-hidden className={cn("animate-pulse rounded-xl bg-[var(--bg-surface-hover)]", className)} />;
}

export function EmptyState({ title, hint, action, className }: { title: React.ReactNode; hint?: React.ReactNode; action?: React.ReactNode; className?: string }) {
  return (
    <div className={cn("flex flex-col items-center px-4 py-10 text-center", className)}>
      <p className="font-extrabold">{title}</p>
      {hint && <p className="mt-1 max-w-md text-sm text-[var(--web-soft)]">{hint}</p>}
      {action && <div className="mt-4">{action}</div>}
    </div>
  );
}

export function ErrorNote({ children }: { children: React.ReactNode }) {
  return <div role="alert"><Note tone="error">{children}</Note></div>;
}
