"use client";

import * as React from "react";
import { cn } from "@/lib/utils";

/* ---------- Button (VinaFlash Tactile 3D • Radius 16 • Shadow 0 4px 0) ---------- */

export interface ButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: "primary" | "secondary" | "outlined" | "ghost" | "danger";
  size?: "sm" | "md";
}

export const Button = React.forwardRef<HTMLButtonElement, ButtonProps>(
  ({ className, variant = "primary", size = "md", type = "button", ...props }, ref) => {
    const variantStyles: Record<NonNullable<ButtonProps["variant"]>, string> = {
      primary:
        "bg-[var(--accent-primary)] text-[var(--accent-on-primary)] border-2 border-transparent shadow-[0_4px_0_var(--accent-primary-shadow)] active:translate-y-[4px] active:shadow-none hover:brightness-105",
      secondary:
        "bg-[var(--accent-secondary)] text-[var(--accent-on-primary)] border-2 border-transparent shadow-[0_4px_0_var(--accent-secondary-shadow)] active:translate-y-[4px] active:shadow-none hover:brightness-105",
      outlined:
        "bg-[var(--bg-canvas)] text-[var(--accent-secondary-text)] border-2 border-[var(--border-subtle)] shadow-[0_4px_0_var(--border-subtle)] active:translate-y-[4px] active:shadow-none hover:bg-[var(--bg-surface-hover)]",
      ghost:
        "bg-transparent text-[var(--text-secondary)] border-2 border-transparent hover:bg-[var(--bg-surface-hover)] hover:text-[var(--text-primary)]",
      danger:
        "bg-[var(--semantic-error)] text-[var(--accent-on-primary)] border-2 border-transparent shadow-[0_4px_0_var(--semantic-error-shadow)] active:translate-y-[4px] active:shadow-none hover:brightness-105",
    };

    const sizeStyles: Record<NonNullable<ButtonProps["size"]>, string> = {
      sm: "h-9 px-3.5 text-xs tracking-[0.4px]",
      md: "h-11 px-5 text-[15px] tracking-[0.6px]",
    };

    return (
      <button
        ref={ref}
        type={type}
        className={cn(
          "inline-flex items-center justify-center gap-2 rounded-2xl font-extrabold transition-all cursor-pointer disabled:bg-[var(--border-subtle)] disabled:text-[var(--text-muted)] disabled:border-transparent disabled:shadow-none disabled:translate-y-0 disabled:cursor-not-allowed focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--accent-secondary)]",
          variantStyles[variant],
          sizeStyles[size],
          className
        )}
        {...props}
      />
    );
  }
);
Button.displayName = "Button";

/* ---------- Surface Card (VinaFlash • 2px border • Radius 16) ---------- */

export function SurfaceCard({
  className,
  elevated = false,
  children,
}: {
  className?: string;
  elevated?: boolean;
  children: React.ReactNode;
}) {
  return (
    <div
      className={cn(
        "rounded-2xl border-2 border-[var(--border-subtle)] p-5",
        elevated ? "bg-[var(--bg-surface-hover)]" : "bg-[var(--bg-surface)]",
        className
      )}
    >
      {children}
    </div>
  );
}

/* ---------- Chip / Badge (VinaFlash • 2px border • Radius 20) ---------- */

export function Badge({
  children,
  tone = "neutral",
  className,
}: {
  children: React.ReactNode;
  tone?: "neutral" | "accent" | "success" | "warning" | "error";
  className?: string;
}) {
  const toneStyles = {
    neutral:
      "bg-[var(--bg-surface-hover)] border-[var(--border-subtle)] text-[var(--text-primary)]",
    accent:
      "bg-[var(--accent-soft)] border-[var(--accent-secondary)] text-[var(--accent-secondary-text)]",
    success:
      "bg-[var(--semantic-success-soft)] border-[var(--semantic-success-border)] text-[var(--text-primary)]",
    warning:
      "bg-[var(--semantic-warning-soft)] border-[var(--semantic-warning)] text-[var(--semantic-warning-text)]",
    error:
      "bg-[var(--semantic-error-soft)] border-[var(--semantic-error)] text-[var(--text-primary)]",
  }[tone];

  return (
    <span
      className={cn(
        "inline-flex items-center rounded-[20px] border-2 px-3 py-0.5 text-[13px] font-extrabold whitespace-nowrap",
        toneStyles,
        className
      )}
    >
      {children}
    </span>
  );
}

/* ---------- Input / Textarea / Select (2px border • Radius 16) ---------- */

export const Input = React.forwardRef<
  HTMLInputElement,
  React.InputHTMLAttributes<HTMLInputElement>
>(({ className, ...props }, ref) => (
  <input
    ref={ref}
    className={cn(
      "h-11 w-full rounded-2xl border-2 border-[var(--border-subtle)] bg-[var(--bg-surface-hover)] px-3.5 text-sm font-semibold text-[var(--text-primary)] placeholder:text-[var(--text-secondary)] focus:border-[var(--accent-secondary)] focus:bg-[var(--bg-canvas)] focus:outline-none disabled:opacity-50",
      className
    )}
    {...props}
  />
));
Input.displayName = "Input";

export const Textarea = React.forwardRef<
  HTMLTextAreaElement,
  React.TextareaHTMLAttributes<HTMLTextAreaElement>
>(({ className, ...props }, ref) => (
  <textarea
    ref={ref}
    className={cn(
      "min-h-[88px] w-full rounded-2xl border-2 border-[var(--border-subtle)] bg-[var(--bg-surface-hover)] p-3.5 text-sm font-semibold text-[var(--text-primary)] placeholder:text-[var(--text-secondary)] focus:border-[var(--accent-secondary)] focus:bg-[var(--bg-canvas)] focus:outline-none disabled:opacity-50",
      className
    )}
    {...props}
  />
));
Textarea.displayName = "Textarea";

export const Select = React.forwardRef<
  HTMLSelectElement,
  React.SelectHTMLAttributes<HTMLSelectElement>
>(({ className, ...props }, ref) => (
  <select
    ref={ref}
    className={cn(
      "h-11 w-full rounded-2xl border-2 border-[var(--border-subtle)] bg-[var(--bg-surface-hover)] px-3.5 text-sm font-semibold text-[var(--text-primary)] focus:border-[var(--accent-secondary)] focus:bg-[var(--bg-canvas)] focus:outline-none",
      className
    )}
    {...props}
  />
));
Select.displayName = "Select";

/* ---------- Skeleton / EmptyState / ErrorBanner ---------- */

export function Skeleton({ className }: { className?: string }) {
  return (
    <div
      className={cn(
        "animate-pulse rounded-2xl bg-[var(--border-subtle)]",
        className
      )}
    />
  );
}

export function EmptyState({
  title,
  description,
  action,
}: {
  title: string;
  description?: string;
  action?: React.ReactNode;
}) {
  return (
    <div className="flex flex-col items-center justify-center rounded-2xl border-2 border-dashed border-[var(--border-subtle)] bg-[var(--bg-surface-hover)] p-10 text-center">
      <p className="text-lg font-extrabold text-[var(--text-primary)]">{title}</p>
      {description && (
        <p className="mt-1.5 max-w-md text-sm font-semibold text-[var(--text-secondary)]">
          {description}
        </p>
      )}
      {action && <div className="mt-5">{action}</div>}
    </div>
  );
}

export function ErrorBanner({ message }: { message: string }) {
  return (
    <div
      role="alert"
      className="rounded-2xl border-2 border-[var(--semantic-error)] bg-[var(--semantic-error-soft)] px-4 py-3 text-sm font-bold text-[var(--text-primary)]"
    >
      {message}
    </div>
  );
}

/* ---------- Confirm Dialog ---------- */

export function ConfirmDialog({
  open,
  title,
  description,
  confirmLabel = "Xác nhận",
  danger = false,
  loading = false,
  onConfirm,
  onCancel,
}: {
  open: boolean;
  title: string;
  description: string;
  confirmLabel?: string;
  danger?: boolean;
  loading?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}) {
  if (!open) return null;

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[var(--dialog-scrim)] p-4">
      <div className="w-full max-w-md rounded-[var(--dialog-radius)] border-2 border-[var(--dialog-border)] bg-[var(--dialog-surface)] p-6">
        <h3 className="text-xl font-extrabold text-[var(--text-primary)]">{title}</h3>
        <p className="mt-2 text-sm font-semibold text-[var(--text-secondary)]">{description}</p>
        <div className="mt-6 flex justify-end gap-3">
          <Button variant="outlined" onClick={onCancel} disabled={loading}>
            Hủy
          </Button>
          <Button variant={danger ? "danger" : "primary"} onClick={onConfirm} disabled={loading}>
            {loading ? "Đang xử lý..." : confirmLabel}
          </Button>
        </div>
      </div>
    </div>
  );
}
