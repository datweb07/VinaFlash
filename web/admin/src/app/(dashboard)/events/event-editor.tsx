"use client";

import * as React from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { Button, Input, Select, SurfaceCard, Textarea } from "@/components/ui/primitives";
import { EventPreview } from "./event-preview";
import { EventForm, REWARD_KINDS, RewardOption, STATUS_LABELS, TASK_RULES, missingParts } from "./event-types";

const STEPS = ["Thông tin", "Giao diện", "Thử thách", "Mốc thưởng", "Quà ngày", "Đổi quà", "Kiểm tra và xuất bản"];

/** Ô ngày giờ hiển thị theo giờ Việt Nam, lưu UTC. */
const toLocal = (utc: string) => new Date(new Date(utc).getTime() + 7 * 3600000).toISOString().slice(0, 16);
const toUtc = (local: string) => new Date(`${local}:00+07:00`).toISOString();

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <label className="block space-y-1 text-xs font-bold text-[var(--text-secondary)]">
      <span>{label}</span>
      {children}
    </label>
  );
}

interface RowsProps<T> {
  rows: T[];
  onChange: (rows: T[]) => void;
  create: (index: number) => T;
  locked: boolean;
  addLabel: string;
  render: (row: T, patch: (value: Partial<T>) => void) => React.ReactNode;
}

function Rows<T>({ rows, onChange, create, locked, addLabel, render }: RowsProps<T>) {
  return (
    <div className="space-y-3">
      {rows.map((row, index) => (
        <div key={index} className="space-y-2 rounded-2xl border-2 border-[var(--border-subtle)] p-3">
          <div className="grid gap-2 sm:grid-cols-2">
            {render(row, (value) => onChange(rows.map((r, i) => (i === index ? { ...r, ...value } : r))))}
          </div>
          <Button size="sm" variant="ghost" disabled={locked} onClick={() => onChange(rows.filter((_, i) => i !== index))}>
            Xóa dòng này
          </Button>
        </div>
      ))}
      <Button size="sm" variant="outlined" onClick={() => onChange([...rows, create(rows.length)])}>
        {addLabel}
      </Button>
    </div>
  );
}

export function EventEditor({
  eventId,
  initial,
  running,
  onClose,
}: {
  eventId: string | null;
  initial: EventForm;
  running: boolean;
  onClose: (saved: boolean) => void;
}) {
  const [form, setForm] = React.useState(initial);
  const [step, setStep] = React.useState(0);
  const set = (value: Partial<EventForm>) => setForm((current) => ({ ...current, ...value }));

  const options = useQuery({
    queryKey: ["admin-event-reward-options"],
    queryFn: () => apiFetch<RewardOption[]>("/api/admin/events/reward-options"),
  });

  const save = useMutation({
    mutationFn: (status: EventForm["status"]) =>
      apiFetch(eventId ? `/api/admin/events/${eventId}` : "/api/admin/events", {
        method: eventId ? "PUT" : "POST",
        body: JSON.stringify({ ...form, status }),
      }),
    onSuccess: () => {
      toast.success("Đã lưu sự kiện.");
      onClose(true);
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const text = (key: keyof EventForm, label: string) => (
    <Field label={label}>
      <Input value={String(form[key])} onChange={(e) => set({ [key]: e.target.value })} />
    </Field>
  );
  const number = (value: number, onChange: (n: number) => void, label: string, disabled = false) => (
    <Field label={label}>
      <Input type="number" min={0} value={value} disabled={disabled} onChange={(e) => onChange(Number(e.target.value))} />
    </Field>
  );
  const reward = (
    row: { rewardKind: number; rewardAmount: number; rewardItemCode: string | null },
    patch: (value: { rewardKind?: 0 | 1 | 2 | 3 | 4; rewardAmount?: number; rewardItemCode?: string | null }) => void
  ) => (
    <>
      <Field label="Loại thưởng">
        <Select
          value={row.rewardKind}
          onChange={(e) => patch({ rewardKind: Number(e.target.value) as 0 | 1 | 2 | 3 | 4, rewardItemCode: null })}
        >
          {REWARD_KINDS.map((label, i) => (
            <option key={label} value={i}>{label}</option>
          ))}
        </Select>
      </Field>
      {row.rewardKind >= 2 ? (
        <Field label="Phần thưởng">
          <Select value={row.rewardItemCode ?? ""} onChange={(e) => patch({ rewardItemCode: e.target.value, rewardAmount: 1 })}>
            <option value="">Chọn...</option>
            {(options.data ?? []).filter((o) => o.kind === row.rewardKind).map((o) => (
              <option key={o.code} value={o.code}>{o.name}</option>
            ))}
          </Select>
        </Field>
      ) : (
        number(row.rewardAmount, (n) => patch({ rewardAmount: n }), "Số lượng")
      )}
    </>
  );

  const missing = missingParts(form);

  return (
    <SurfaceCard className="space-y-4">
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-base font-semibold">{eventId ? `Sửa: ${initial.name}` : "Tạo sự kiện"}</h2>
        <Button size="sm" variant="ghost" onClick={() => onClose(false)}>Đóng</Button>
      </div>
      {running && (
        <p className="text-xs font-bold text-[var(--semantic-warning-text)]">
          Sự kiện đang chạy: không được xóa mục hay đổi số lượng yêu cầu.
        </p>
      )}

      <nav className="flex flex-wrap gap-2">
        {STEPS.map((label, i) => (
          <Button key={label} size="sm" variant={i === step ? "secondary" : "outlined"} onClick={() => setStep(i)}>
            {i + 1}. {label}
          </Button>
        ))}
      </nav>

      <div className="grid gap-5 lg:grid-cols-[1fr_300px]">
        <div className="space-y-3">
          {step === 0 && (
            <div className="grid gap-2 sm:grid-cols-2">
              {text("code", "Mã (không trùng)")}
              {text("name", "Tên sự kiện")}
              <Field label="Bắt đầu (giờ Việt Nam)">
                <Input type="datetime-local" value={toLocal(form.startsAtUtc)} onChange={(e) => e.target.value && set({ startsAtUtc: toUtc(e.target.value) })} />
              </Field>
              <Field label="Kết thúc (giờ Việt Nam)">
                <Input type="datetime-local" value={toLocal(form.endsAtUtc)} onChange={(e) => e.target.value && set({ endsAtUtc: toUtc(e.target.value) })} />
              </Field>
              {text("currencyCode", "Mã vật phẩm (snowflake, banh_chung...)")}
              {text("currencyName", "Tên vật phẩm")}
              {number(form.priority, (n) => set({ priority: n }), "Độ ưu tiên")}
              <Field label="Mô tả">
                <Textarea value={form.description} onChange={(e) => set({ description: e.target.value })} />
              </Field>
            </div>
          )}

          {step === 1 && (
            <div className="grid gap-2 sm:grid-cols-2">
              {text("bannerTitle", "Tiêu đề banner")}
              {text("bannerSubtitle", "Dòng phụ")}
              {(["accentHexLight", "accentHexDark", "surfaceTintHexLight", "surfaceTintHexDark"] as const).map((key) => (
                <Field key={key} label={{ accentHexLight: "Màu nhấn (sáng)", accentHexDark: "Màu nhấn (tối)", surfaceTintHexLight: "Nền phủ (sáng)", surfaceTintHexDark: "Nền phủ (tối)" }[key]}>
                  <Input type="color" value={form[key]} onChange={(e) => set({ [key]: e.target.value.toUpperCase() })} />
                </Field>
              ))}
              <Field label="Mũ của Flashy">
                <Select value={form.mascotHatKey} onChange={(e) => set({ mascotHatKey: e.target.value })}>
                  <option value="none">Không đội</option>
                  <option value="santa_hat">Mũ Ông Già Noel</option>
                  <option value="tet_non_la">Khăn đóng ngày Tết</option>
                  {!["none", "santa_hat", "tet_non_la"].includes(form.mascotHatKey) && (
                    <option value={form.mascotHatKey}>{form.mascotHatKey} (app chưa vẽ)</option>
                  )}
                </Select>
              </Field>
            </div>
          )}

          {step === 2 && (
            <Rows
              rows={form.tasks}
              onChange={(tasks) => set({ tasks })}
              locked={running}
              addLabel="Thêm thử thách"
              create={(i) => ({ code: `task_${i + 1}_${Date.now() % 10000}`, title: "", description: "", ruleType: 0 as const, targetValue: 1, currencyReward: 10 })}
              render={(row, patch) => (
                <>
                  <Field label="Tên"><Input value={row.title} onChange={(e) => patch({ title: e.target.value })} /></Field>
                  <Field label="Mô tả"><Input value={row.description} onChange={(e) => patch({ description: e.target.value })} /></Field>
                  <Field label="Đếm theo">
                    <Select value={row.ruleType} onChange={(e) => patch({ ruleType: Number(e.target.value) as 0 | 1 | 2 | 3 | 4 })}>
                      {TASK_RULES.map((label, i) => <option key={label} value={i}>{label}</option>)}
                    </Select>
                  </Field>
                  {number(row.targetValue, (n) => patch({ targetValue: n }), "Yêu cầu", running)}
                  {number(row.currencyReward, (n) => patch({ currencyReward: n }), "Vật phẩm thưởng")}
                </>
              )}
            />
          )}

          {step === 3 && (
            <Rows
              rows={form.rewardTiers}
              onChange={(rewardTiers) => set({ rewardTiers })}
              locked={running}
              addLabel="Thêm mốc"
              create={(i) => ({ tierOrder: i + 1, requiredCurrency: (i + 1) * 40, title: `Mốc ${i + 1}`, rewardKind: 0 as const, rewardAmount: 30, rewardItemCode: null })}
              render={(row, patch) => (
                <>
                  <Field label={`Tên mốc ${row.tierOrder}`}><Input value={row.title} onChange={(e) => patch({ title: e.target.value })} /></Field>
                  {number(row.requiredCurrency, (n) => patch({ requiredCurrency: n }), "Vật phẩm cần gom", running)}
                  {reward(row, patch)}
                </>
              )}
            />
          )}

          {step === 4 && (
            <Rows
              rows={form.dailyGifts}
              onChange={(dailyGifts) => set({ dailyGifts })}
              locked={running}
              addLabel="Thêm quà ngày"
              create={(i) => ({ step: i + 1, requiredLessons: i + 1, currencyReward: 5 })}
              render={(row, patch) => (
                <>
                  {number(row.requiredLessons, (n) => patch({ requiredLessons: n }), `Quà ${row.step}: số bài trong ngày`, running)}
                  {number(row.currencyReward, (n) => patch({ currencyReward: n }), "Vật phẩm thưởng")}
                </>
              )}
            />
          )}

          {step === 5 && (
            <Rows
              rows={form.shopItems}
              onChange={(shopItems) => set({ shopItems })}
              locked={running}
              addLabel="Thêm món"
              create={(i) => ({ code: `item_${i + 1}_${Date.now() % 10000}`, name: "", description: "", costEventCurrency: 20, maxPurchasesPerUser: 1, rewardKind: 0 as const, rewardAmount: 25, rewardItemCode: null })}
              render={(row, patch) => (
                <>
                  <Field label="Tên món"><Input value={row.name} onChange={(e) => patch({ name: e.target.value })} /></Field>
                  <Field label="Mô tả"><Input value={row.description} onChange={(e) => patch({ description: e.target.value })} /></Field>
                  {number(row.costEventCurrency, (n) => patch({ costEventCurrency: n }), "Giá", running)}
                  {number(row.maxPurchasesPerUser ?? 0, (n) => patch({ maxPurchasesPerUser: n || null }), "Tối đa mỗi người (0 = không giới hạn)")}
                  {reward(row, patch)}
                </>
              )}
            />
          )}

          {step === 6 && (
            <div className="space-y-3 text-sm font-semibold">
              <p>Trạng thái hiện tại: {STATUS_LABELS[form.status]}</p>
              {missing.length > 0 ? (
                <p role="alert" className="text-[var(--semantic-warning-text)]">Còn thiếu: {missing.join(", ")}.</p>
              ) : (
                <p>Đã đủ các phần.</p>
              )}
              <div className="flex flex-wrap gap-3">
                {!running && (
                  <Button variant="outlined" disabled={save.isPending} onClick={() => save.mutate(0)}>Lưu nháp</Button>
                )}
                <Button disabled={save.isPending} onClick={() => save.mutate(running ? form.status : 1)}>
                  {running ? "Lưu thay đổi" : "Đặt lịch xuất bản"}
                </Button>
              </div>
              <p className="text-xs text-[var(--text-secondary)]">
                Sự kiện đã đặt lịch tự mở đúng giờ bắt đầu và tự đóng khi hết giờ.
              </p>
            </div>
          )}

          <div className="flex justify-between">
            <Button size="sm" variant="outlined" disabled={step === 0} onClick={() => setStep(step - 1)}>Quay lại</Button>
            <Button size="sm" disabled={step === STEPS.length - 1} onClick={() => setStep(step + 1)}>Tiếp theo</Button>
          </div>
        </div>

        <EventPreview form={form} />
      </div>
    </SurfaceCard>
  );
}
