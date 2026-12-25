"use client";

import * as React from "react";
import { useRouter } from "next/navigation";
import { useForm } from "react-hook-form";
import { z } from "zod";
import { zodResolver } from "@hookform/resolvers/zod";
import { toast } from "sonner";
import { Turnstile } from "@/components/turnstile";
import { Button, ErrorBanner, Input, SurfaceCard } from "@/components/ui/primitives";

const loginSchema = z.object({
  email: z.string().email("Email không hợp lệ."),
  password: z.string().min(8, "Mật khẩu phải có ít nhất 8 ký tự."),
});

type LoginFormValues = z.infer<typeof loginSchema>;

export function LoginForm({ siteKey }: { siteKey: string | null }) {
  const router = useRouter();
  const [serverError, setServerError] = React.useState<string | null>(null);
  const [humanToken, setHumanToken] = React.useState("");
  const [round, setRound] = React.useState(0);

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
        body: JSON.stringify({ ...values, humanToken }),
      });

      const data = (await res.json().catch(() => null)) as { message?: string } | null;
      if (!res.ok) {
        setServerError(data?.message ?? "Đăng nhập thất bại.");
        setRound((r) => r + 1);
        return;
      }

      toast.success("Đăng nhập quản trị thành công.");
      router.push("/");
      router.refresh();
    } catch {
      setServerError("Không kết nối được. Bạn thử lại sau.");
    }
  }

  return (
    <div className="flex min-h-screen items-center justify-center bg-[var(--bg-canvas)] p-4">
      <div className="w-full max-w-sm space-y-6">
        <div className="text-center space-y-2">
          <img
            src="/logo.png"
            alt="VinaFlash"
            className="mx-auto h-16 w-16 object-contain"
          />
          <h1 className="text-2xl font-extrabold">VinaFlash Admin</h1>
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

            {siteKey && <Turnstile siteKey={siteKey} round={round} onToken={setHumanToken} />}

            <Button type="submit" className="w-full" disabled={isSubmitting || (siteKey !== null && !humanToken)}>
              {isSubmitting ? "Đang xác thực..." : "Đăng nhập"}
            </Button>
          </form>
        </SurfaceCard>
      </div>
    </div>
  );
}
