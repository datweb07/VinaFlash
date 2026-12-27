import type { Formats } from "next-intl";

export const TIME_ZONE = "Asia/Ho_Chi_Minh";

export const formats = {
  dateTime: {
    date: { day: "numeric", month: "numeric", year: "numeric" },
    longDate: { day: "numeric", month: "long", year: "numeric" },
    shortDay: { day: "numeric", month: "numeric" },
    dateTime: { day: "numeric", month: "numeric", year: "numeric", hour: "2-digit", minute: "2-digit" },
    time: { hour: "2-digit", minute: "2-digit" },
  },
  number: {
    vnd: { style: "currency", currency: "VND", maximumFractionDigits: 0 },
    percent: { style: "percent", maximumFractionDigits: 1 },
    usd: { style: "currency", currency: "USD", maximumFractionDigits: 2 },
  },
} satisfies Formats;
