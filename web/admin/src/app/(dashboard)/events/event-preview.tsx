"use client";

import * as React from "react";
import { Button } from "@/components/ui/primitives";
import { EventForm } from "./event-types";

/** Khung điện thoại xem trước, sáng và tối. Tranh thật do app vẽ. */
export function EventPreview({ form }: { form: EventForm }) {
  const [dark, setDark] = React.useState(false);
  const accent = dark ? form.accentHexDark : form.accentHexLight;
  const tint = dark ? form.surfaceTintHexDark : form.surfaceTintHexLight;
  const color = dark ? "#F4F7FA" : "#1A1F25";

  return (
    <div className="space-y-2">
      <Button size="sm" variant="outlined" onClick={() => setDark(!dark)}>
        {dark ? "Đang xem: tối" : "Đang xem: sáng"}
      </Button>
      <div className="overflow-hidden rounded-[32px] border-4 border-[var(--border-subtle)] text-xs font-bold" style={{ background: dark ? "#131F24" : "#FFFFFF", color }}>
        <div className="flex h-36 flex-col items-center justify-end p-3 text-center text-white" style={{ background: "#14285A" }}>
          <p className="text-base">{form.bannerTitle || "Tiêu đề banner"}</p>
          <p className="opacity-80">{form.bannerSubtitle}</p>
        </div>
        <div className="space-y-3 p-3">
          <p>{form.name || "Tên sự kiện"} · {form.currencyName || "vật phẩm"}</p>
          <div className="flex justify-between gap-1">
            {form.rewardTiers.map((t) => (
              <span key={t.tierOrder} className="rounded-lg border-2 px-1.5 py-1" style={{ borderColor: accent }}>{t.requiredCurrency}</span>
            ))}
          </div>
          <div className="grid grid-cols-3 gap-2 text-center">
            {form.dailyGifts.map((g) => (
              <div key={g.step} className="rounded-xl p-2" style={{ background: tint }}>{g.requiredLessons} bài</div>
            ))}
          </div>
          {form.tasks.map((t) => (
            <div key={t.code} className="rounded-xl p-2" style={{ background: tint }}>{t.title || "Thử thách"} · +{t.currencyReward}</div>
          ))}
          <div className="grid grid-cols-2 gap-2 text-center">
            {form.shopItems.map((s) => (
              <div key={s.code} className="rounded-xl border-2 p-2" style={{ borderColor: accent }}>{s.name || "Món"}<br />{s.costEventCurrency}</div>
            ))}
          </div>
          <div className="rounded-2xl p-2 text-center" style={{ background: accent, color: dark ? "#11161A" : "#FFFFFF" }}>
            HỌC ĐỂ NHẬN {(form.currencyName || "VẬT PHẨM").toUpperCase()}
          </div>
        </div>
      </div>
    </div>
  );
}
