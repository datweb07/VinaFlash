import type { components } from "@/lib/generated/openapi";

/** Kiểu sinh từ OpenAPI (npm run gen:api): đổi tên trường ở API là typecheck báo ngay. */
type Schemas = components["schemas"];
type Filled<T> = { [K in keyof T]-?: NonNullable<T[K]> };

export type TaskInput = Filled<Schemas["AdminEventTaskInput"]>;
export type TierInput = Omit<Filled<Schemas["AdminEventTierInput"]>, "rewardItemCode"> & { rewardItemCode: string | null };
export type GiftInput = Filled<Schemas["AdminEventDailyGiftInput"]>;
export type ShopInput = Omit<Filled<Schemas["AdminEventShopItemInput"]>, "rewardItemCode" | "maxPurchasesPerUser"> & {
  rewardItemCode: string | null;
  maxPurchasesPerUser: number | null;
};

export type EventForm = Omit<
  Filled<Schemas["AdminUpsertSeasonalEventRequest"]>,
  "tasks" | "rewardTiers" | "dailyGifts" | "shopItems"
> & { tasks: TaskInput[]; rewardTiers: TierInput[]; dailyGifts: GiftInput[]; shopItems: ShopInput[] };

export type EventSummary = Omit<Filled<Schemas["SeasonalEventSummaryDto"]>, "theme"> & {
  theme: Filled<Schemas["SeasonalThemeConfigDto"]>;
};
export type EventConfig = { eventId: string; isRunning: boolean; config: EventForm };
export type RewardOption = Filled<Schemas["AdminRewardOptionDto"]>;
export type HolidayTemplate = Omit<Filled<Schemas["VietnameseHolidayTemplateDto"]>, "theme"> & {
  theme: Filled<Schemas["SeasonalThemeConfigDto"]>;
};

export const STATUS_LABELS: Record<number, string> = {
  0: "Bản nháp",
  1: "Đã lên lịch",
  2: "Đang diễn ra",
  3: "Đã kết thúc",
  4: "Đang tắt khẩn cấp",
};

/** 0..4 theo enum EventRewardKind của máy chủ. */
export const REWARD_KINDS = ["Xu", "Kim cương", "Vật phẩm", "Trang phục", "Danh hiệu"];
export const TASK_RULES = ["Số bài học", "Số XP", "Bài không sai câu nào", "Câu luyện nói", "Phiên luyện tập"];

export function emptyForm(template?: HolidayTemplate): EventForm {
  const theme = template?.theme;
  const year = new Date().getFullYear() + 1;
  return {
    code: template ? `${template.suggestedCode}_${year}` : "",
    name: template?.name ?? "",
    description: "",
    startsAtUtc: new Date(Date.now() + 7 * 86400000).toISOString(),
    endsAtUtc: new Date(Date.now() + 19 * 86400000).toISOString(),
    timeZoneId: "Asia/Ho_Chi_Minh",
    priority: 10,
    status: 0,
    currencyCode: template?.currencyCode ?? "",
    currencyName: template?.currencyName ?? "",
    currencyEmoji: template?.currencyEmoji ?? "",
    bannerTitle: theme?.bannerTitle ?? "",
    bannerSubtitle: theme?.bannerSubtitle ?? "",
    accentHexLight: theme?.accentHexLight ?? "#0B7A4B",
    accentHexDark: theme?.accentHexDark ?? "#58CC02",
    surfaceTintHexLight: theme?.surfaceTintHexLight ?? "#EAF8F0",
    surfaceTintHexDark: theme?.surfaceTintHexDark ?? "#1B2E24",
    mascotHatKey: theme?.mascotHatKey ?? "none",
    soundThemeKey: theme?.soundThemeKey ?? "default",
    tasks: [{ code: "lesson_1", title: "Khởi động", description: "Hoàn thành 1 bài học.", ruleType: 0, targetValue: 1, currencyReward: 15 }],
    rewardTiers: [15, 40, 70, 130, 200].map((required, i) => ({
      tierOrder: i + 1,
      requiredCurrency: required,
      title: `Mốc ${i + 1}`,
      rewardKind: (i % 2) as 0 | 1,
      rewardAmount: i % 2 === 0 ? 30 : 5,
      rewardItemCode: null,
    })),
    dailyGifts: [1, 2, 3].map((step) => ({ step, requiredLessons: step, currencyReward: step === 3 ? 10 : 5 })),
    shopItems: [],
  };
}

export function missingParts(form: EventForm): string[] {
  const missing: string[] = [];
  if (!form.code.trim() || !form.name.trim()) missing.push("mã và tên sự kiện");
  if (!form.currencyName.trim()) missing.push("tên vật phẩm sự kiện");
  if (!form.bannerTitle.trim()) missing.push("tiêu đề banner");
  if (form.tasks.length === 0) missing.push("thử thách");
  if (form.rewardTiers.length !== 5) missing.push("đủ 5 mốc thưởng (bức tranh có 5 lớp)");
  if (form.dailyGifts.length === 0) missing.push("quà hằng ngày");
  if (form.shopItems.length === 0) missing.push("món đổi quà");
  return missing;
}
