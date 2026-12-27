import createNextIntlPlugin from "next-intl/plugin";
import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  reactStrictMode: true,
  // Mặc định Next gửi thẻ mô tả sau phần thân trang, nhiều máy tìm kiếm và ô xem trước link không đọc được. Bắt mọi lượt mở đều có đủ thẻ trong <head>.
  htmlLimitedBots: /.*/,
};

export default createNextIntlPlugin()(nextConfig);
