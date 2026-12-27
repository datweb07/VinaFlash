"use client";

import * as React from "react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/primitives";
import type { EventForm } from "./event-types";

/** Bản vẽ lại ở nền sáng và nền tối. Tranh thật do app vẽ. */
export function EventPreview({ form }: { form: EventForm }) {
  const t = useTranslations("admin.events");
  const [dark, setDark] = React.useState(false);
  const accent = dark ? form.accentHexDark : form.accentHexLight, tint = dark ? form.surfaceTintHexDark : form.surfaceTintHexLight;
  return (
    <aside aria-label={t("preview")} className="min-w-0">
      <div className="mb-2 flex items-center justify-between gap-2"><p className="text-sm font-bold text-[var(--web-soft)]">{t("preview")}</p><Button size="sm" variant="ghost" onClick={() => setDark(!dark)}>{t(dark ? "seeLight" : "seeDark")}</Button></div>
      <div className="mx-auto max-w-[320px] overflow-hidden break-words rounded-3xl border-2 border-[var(--border-subtle)] text-sm font-bold" style={{ background: dark ? "#131F24" : "#FFFFFF", color: dark ? "#F4F7FA" : "#1A1F25" }}>
        <div className="flex min-h-32 flex-col items-center justify-end p-3 text-center text-white" style={{ background: "#14285A" }}><p className="text-base">{form.bannerTitle || t("bannerTitle")}</p><p>{form.bannerSubtitle}</p></div>
        <div className="space-y-3 p-3">
          <p>{form.name || t("name")}</p>
          <div className="flex justify-between gap-1">{form.rewardTiers.map((x) => <span key={x.tierOrder} className="rounded-lg border-2 px-1.5 py-1" style={{ borderColor: accent }}>{x.requiredCurrency}</span>)}</div>
          <div className="grid grid-cols-3 gap-2 text-center">{form.dailyGifts.map((x) => <div key={x.step} className="rounded-xl p-2" style={{ background: tint }}>{t("lessonCount", { count: x.requiredLessons })}</div>)}</div>
          {form.tasks.map((x) => <div key={x.code} className="flex justify-between gap-2 rounded-xl p-2" style={{ background: tint }}><span>{x.title || t("taskName")}</span><span>+{x.currencyReward}</span></div>)}
          <div className="grid grid-cols-2 gap-2 text-center">{form.shopItems.map((x) => <div key={x.code} className="rounded-xl border-2 p-2" style={{ borderColor: accent }}>{x.name || t("shopName")}<br />{x.costEventCurrency}</div>)}</div>
        </div>
      </div>
    </aside>
  );
}
