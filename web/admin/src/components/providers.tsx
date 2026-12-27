"use client";

import * as React from "react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { ThemeProvider } from "next-themes";
import { Toaster } from "sonner";
import { ApiError, isStarting } from "@/lib/api-client";

export const Theme = ({ children }: { children: React.ReactNode }) => (
  <ThemeProvider attribute="class" defaultTheme="system" enableSystem disableTransitionOnChange>{children}</ThemeProvider>
);

/** Chỉ trang quản trị cần kho dữ liệu và thông báo nổi, trang công khai không tải phần này. */
export function AdminProviders({ children }: { children: React.ReactNode }) {
  const [client] = React.useState(() => new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        refetchOnWindowFocus: false,
        // Máy chủ đang khởi động thì kiên nhẫn thử lại khoảng một phút; lỗi do yêu cầu sai thì không thử lại
        retry: (count, error) => (isStarting(error) ? count < 10 : count < 1 && !(error instanceof ApiError && error.status >= 400 && error.status < 500)),
        retryDelay: (_, error) => (isStarting(error) ? 6000 : 1000),
      },
    },
  }));
  return (
    <QueryClientProvider client={client}>
      {children}
      <Toaster position="bottom-right" richColors closeButton />
    </QueryClientProvider>
  );
}
