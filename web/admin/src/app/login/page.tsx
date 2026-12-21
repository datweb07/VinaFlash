"use client";

import * as React from "react";
import { useRouter } from "next/navigation";
import { useForm } from "react-hook-form";
import { z } from "zod";
import { zodResolver } from "@hookform/resolvers/zod";
import { toast } from "sonner";
import { Button, ErrorBanner, Input, SurfaceCard } from "@/components/ui/primitives";

const loginSchema = z.object({
  email: z.string().email("Email không hợp lệ."),
  password: z.string().min(8, "Mật khẩu phải có ít nhất 8 ký tự."),
});

type LoginFormValues = z.infer<typeof loginSchema>;

export default function LoginPage() {
  const router = useRouter();
  const [serverError, setServerError] = React.useState<string | null>(null);

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
  });

  async function onSubmit(values: LoginFormValues) {
    setServerError(null);
    try {
      const res = await fetch("/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(values),
      });

      const data = (await res.json().catch(() => null)) as { message?: string } | null;
      if (!res.ok) {
        setServerError(data?.message ?? "Đăng nhập thất bại.");
        return;
      }

      toast.success("Đăng nhập quản trị thành công.");
      router.push("/");
      router.refresh();
    } catch {
      setServerError("Không thể kết nối đến máy chủ.");
    }
  }

  return (
    <div className="flex min-h-screen items-center justify-center bg-[var(--bg-canvas)] p-4">
      <div className="w-full max-w-sm space-y-6">
        <div className="text-center space-y-2">
          <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-xl bg-[var(--accent-primary)] text-base font-bold text-[var(--accent-on-primary)]">
            VF
          </div>
          <h1 className="text-xl font-semibold">VinaFlash Admin</h1>
          <p className="text-sm text-[var(--text-secondary)]">
            Đăng nhập bằng tài khoản Quản trị viên (Admin)
          </p>
        </div>

        <SurfaceCard>
          <form onSubmit={handleSubmit(onSubmit)} className="space-y-4">
            {serverError && <ErrorBanner message={serverError} />}

            <div className="space-y-1.5">
              <label htmlFor="email" className="text-xs font-medium text-[var(--text-primary)]">
                Email
              </label>
              <Input
                id="email"
                type="email"
                autoComplete="email"
                placeholder="admin@vinaflash.vn"
                {...register("email")}
              />
              {errors.email && (
                <p className="text-xs text-[var(--semantic-error)]">{errors.email.message}</p>
              )}
            </div>

            <div className="space-y-1.5">
              <label htmlFor="password" className="text-xs font-medium text-[var(--text-primary)]">
                Mật khẩu
              </label>
              <Input
                id="password"
                type="password"
                autoComplete="current-password"
                placeholder="••••••••"
                {...register("password")}
              />
              {errors.password && (
                <p className="text-xs text-[var(--semantic-error)]">{errors.password.message}</p>
              )}
            </div>

            <Button type="submit" className="w-full" disabled={isSubmitting}>
              {isSubmitting ? "Đang xác thực..." : "Đăng nhập"}
            </Button>
          </form>
        </SurfaceCard>
      </div>
    </div>
  );
}
