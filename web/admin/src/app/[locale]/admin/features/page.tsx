"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { UserPicker } from "@/components/admin/user-picker";
import { QueryView } from "@/components/ui/data-table";
import { Dialog, FormDialog, useAsk } from "@/components/ui/dialog";
import { Badge, Button, Card, Checkbox, EmptyState, Field, Input, Note, Select, Switch, Textarea, type Tone } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import { codeKey, fromVnInput, toVnInput } from "@/lib/text";
import type { Audience, FeatureHistoryItem, FeatureList, FeaturePerson, FeatureRule, FeatureState } from "@/lib/types";

const BASE = "api/admin/features";
const REFRESH = ["features", "todo", "plans", "payments", "ai", "settings"];
const GROUPS = ["ai", "learning", "money", "shop", "social", "notify", "account", "web"] as const;
const AUDIENCES: Audience[] = ["all", "admins", "people", "percent"];

export default function FeaturesPage() {
  const t = useTranslations("admin.features");
  const query = useQuery({ queryKey: ["features"], queryFn: () => apiFetch<FeatureList>(BASE) });
  const ready = query.data !== undefined;
  // Từ ô tìm nhanh tới thẳng một công tắc: phải chờ danh sách về mới có chỗ để cuộn tới
  React.useEffect(() => { if (ready && location.hash) document.getElementById(decodeURIComponent(location.hash.slice(1)))?.scrollIntoView({ block: "center" }); }, [ready]);
  return (
    <>
      <PageHead title={t("title")} hint={t("hint")} />
      <QueryView query={query} rows={8}>
        {(d) => (
          <>
            <Emergency items={d.items} />
            {GROUPS.map((group) => {
              const items = d.items.filter((f) => f.group === group);
              return items.length > 0 && (
                <Card key={group} title={t(`groups.${group}`)} hint={group === "money" ? t("moneyHint") : group === "social" ? t("socialHint") : undefined}>
                  <ul className="divide-y-2 divide-[var(--border-subtle)]">{items.map((f) => <Row key={f.code} feature={f} />)}</ul>
                </Card>
              );
            })}
            <Card title={t("neverTitle")}><p className="max-w-prose text-sm">{t("never")}</p></Card>
          </>
        )}
      </QueryView>
    </>
  );
}

function Emergency({ items }: { items: FeatureState[] }) {
  const t = useTranslations("admin.features");
  const ask = useAsk();
  const aiStopped = items.some((f) => f.why === "emergency");
  const moneyOff = items.filter((f) => f.code === "money.topup" || f.code === "money.plans").every((f) => !f.isOn);
  const run = (area: "ai" | "money", stop: boolean) => {
    const key = area === "money" ? "money" : stop ? "ai" : "aiBack";
    ask({
      title: t(`emergency.${key}.title`), text: t(`emergency.${key}.text`), confirm: t(`emergency.${key}.button`), danger: stop, reason: true, done: t(`emergency.${key}.done`), refresh: REFRESH,
      run: (reason) => sendJson(`${BASE}/emergency`, "POST", { area, stop, reason }),
    });
  };
  return (
    <Card title={t("emergency.heading")} hint={t("emergency.hint")}>
      <div className="flex flex-wrap gap-3">
        <Button variant="outline" onClick={() => run("ai", !aiStopped)}>{t(`emergency.${aiStopped ? "aiBack" : "ai"}.button`)}</Button>
        <Button variant="outline" disabled={moneyOff} onClick={() => run("money", true)}>{t(moneyOff ? "emergency.moneyAlready" : "emergency.money.button")}</Button>
      </div>
    </Card>
  );
}

/** Gửi đủ cả quy tắc: máy chủ thay toàn bộ, không đoán phần thiếu. */
const save = (f: FeatureState, rule: { on: boolean; audience: Audience; userIds: string[]; percent: number; onAtUtc: string | null; offAtUtc: string | null }, reason: string) =>
  sendJson(`${BASE}/${f.code}`, "PUT", { ...rule, reason, revision: f.revision });

function Row({ feature: f }: { feature: FeatureState }) {
  const t = useTranslations("admin.features");
  const fmt = useFmt();
  const labels = useLabels();
  const ask = useAsk();
  const [open, setOpen] = React.useState<"edit" | "history" | null>(null);
  const name = labels.find("feature", codeKey(f.code)) ?? f.code;
  const tone: Tone = f.isEffective ? (f.why === "limited" ? "accent" : "success") : f.isOn ? "warning" : "neutral";
  const why = f.why === "limited"
    ? t(`limited.${f.audience as "admins"}`, { count: f.people.length, percent: f.percent })
    : f.why === "missing_config" ? t("why.missing_config", { names: f.missing.join(", ") })
    : f.why === "scheduled" ? t("why.scheduled", { time: fmt.dateTime(f.onAtUtc) })
    : f.why && f.why !== "off" && t.has(`why.${f.why}` as "why.ended") ? t(`why.${f.why}` as "why.ended") : null;
  const toggle = (on: boolean) => ask({
    title: t(on ? "turnOnTitle" : "turnOffTitle", { name }), confirm: t(on ? "turnOn" : "turnOff"), danger: !on, reason: true, done: t(on ? "turnedOn" : "turnedOff", { name }), refresh: REFRESH,
    text: <><p>{on ? t("turnOnText") : t(`offText.${codeKey(f.code)}` as "offText.push")}</p>{(f.onAtUtc || f.offAtUtc) && <p>{t("clearsSchedule")}</p>}</>,
    run: (reason) => save(f, { on, audience: f.audience, userIds: f.people.map((p) => p.id), percent: f.percent, onAtUtc: null, offAtUtc: null }, reason),
  });
  return (
    <li id={f.code} className="scroll-mt-24 py-4 first:pt-0 last:pb-0">
      <div className="flex items-start gap-3">
        <div className="min-w-0 flex-1">
          <p className="flex flex-wrap items-center gap-2 font-bold">{name}<Badge tone={tone}>{t(f.isEffective ? (f.why === "limited" ? "state.limited" : "state.on") : f.isOn ? "state.blocked" : "state.off")}</Badge></p>
          {why && <p className="mt-1 max-w-prose break-words text-sm font-semibold">{why}</p>}
          {f.offAtUtc && f.isOn && <p className="mt-1 text-sm font-semibold">{t("offAt", { time: fmt.dateTime(f.offAtUtc) })}</p>}
          <p className="mt-1 max-w-prose text-sm text-[var(--web-soft)]">{t(`offText.${codeKey(f.code)}` as "offText.push")}</p>
        </div>
        <Switch checked={f.isOn} label={t("switchOf", { name })} onChange={toggle} />
        <RowMenu name={name} items={[{ label: t(f.perPerson ? "editWho" : "editWhen"), onSelect: () => setOpen("edit") }, { label: t("history.open"), onSelect: () => setOpen("history") }]} />
      </div>
      {open === "edit" && <EditDialog feature={f} name={name} onClose={() => setOpen(null)} />}
      {open === "history" && <HistoryDialog feature={f} name={name} onClose={() => setOpen(null)} />}
    </li>
  );
}

function EditDialog({ feature: f, name, onClose }: { feature: FeatureState; name: string; onClose: () => void }) {
  const t = useTranslations("admin.features");
  const common = useTranslations("common");
  const [on, setOn] = React.useState(f.isOn);
  const [audience, setAudience] = React.useState<Audience>(f.audience);
  const [people, setPeople] = React.useState<FeaturePerson[]>(f.people);
  const [percent, setPercent] = React.useState(String(f.audience === "percent" ? f.percent : 10));
  const [onAt, setOnAt] = React.useState(toVnInput(f.onAtUtc)), [offAt, setOffAt] = React.useState(toVnInput(f.offAtUtc));
  const [reason, setReason] = React.useState("");
  const past = (v: string) => v !== "" && new Date(fromVnInput(v)!).getTime() <= Date.now();
  const p = Number(percent), badPercent = percent === "" || !Number.isInteger(p) || p < 0 || p > 100, same = onAt !== "" && onAt === offAt;
  const bad = past(onAt) || past(offAt) || same || audience === "people" && people.length === 0 || audience === "percent" && badPercent;
  return (
    <FormDialog open onClose={onClose} title={name} submit={common("save")} disabled={bad || reason.trim().length < 5} done={t("saved", { name })} refresh={REFRESH}
      run={() => save(f, { on, audience, userIds: audience === "people" ? people.map((x) => x.id) : [], percent: p || 0, onAtUtc: fromVnInput(onAt), offAtUtc: fromVnInput(offAt) }, reason.trim())}>
      <Checkbox label={t("onNow")} checked={on} onChange={(e) => setOn(e.target.checked)} />
      {f.perPerson && (
        <Field label={t("who")} hint={t(`audienceHint.${audience}`)}>
          <Select value={audience} onChange={(e) => setAudience(e.target.value as Audience)}>{AUDIENCES.map((a) => <option key={a} value={a}>{t(`audience.${a}`)}</option>)}</Select>
        </Field>
      )}
      {audience === "percent" && <Field label={t("percent")} error={badPercent && t("percentRange")}><Input type="number" min={0} max={100} value={percent} onChange={(e) => setPercent(e.target.value)} /></Field>}
      {audience === "people" && (
        <div className="space-y-3">
          <UserPicker value={null} label={t("addPerson")} onChange={(u) => { if (u && !people.some((x) => x.id === u.id)) setPeople([...people, { id: u.id, email: u.email, displayName: u.displayName }]); }} />
          {people.length > 0 && (
            <ul className="space-y-1.5">
              {people.map((x) => (
                <li key={x.id} className="flex items-center justify-between gap-3 rounded-xl bg-[var(--bg-surface-hover)] px-3 py-1.5 text-sm">
                  <span className="min-w-0 truncate"><span className="font-bold">{x.displayName}</span> {x.email}</span>
                  <Button size="sm" variant="ghost" aria-label={t("removePerson", { name: x.displayName })} onClick={() => setPeople(people.filter((y) => y.id !== x.id))}>{t("remove")}</Button>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t("onAtLabel")} hint={t("scheduleHint")} error={past(onAt) && t("past")}><Input type="datetime-local" value={onAt} onChange={(e) => setOnAt(e.target.value)} /></Field>
        <Field label={t("offAtLabel")} hint={t("scheduleHint")} error={past(offAt) ? t("past") : same && t("sameTime")}><Input type="datetime-local" value={offAt} onChange={(e) => setOffAt(e.target.value)} /></Field>
      </div>
      <Field label={common("reason")} hint={common("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}

function HistoryDialog({ feature: f, name, onClose }: { feature: FeatureState; name: string; onClose: () => void }) {
  const t = useTranslations("admin.features");
  const common = useTranslations("common");
  const fmt = useFmt();
  const ask = useAsk();
  const query = useQuery({ queryKey: ["features", "history", f.code], queryFn: () => apiFetch<FeatureHistoryItem[]>(`${BASE}/${f.code}/history`) });
  const words = (r: FeatureRule, people: FeaturePerson[]) => [
    common(r.on ? "on" : "off"),
    r.audience === "all" ? null : r.audience === "percent" ? t("limited.percent", { percent: r.percent, count: 0 })
      : r.audience === "people" ? r.userIds.map((id) => people.find((p) => p.id === id)?.email ?? t("goneAccount")).join(", ") : t(`audience.${r.audience}`),
    r.onAt && t("onAtShort", { time: fmt.dateTime(r.onAt) }), r.offAt && t("offAtShort", { time: fmt.dateTime(r.offAt) }),
  ].filter(Boolean).join(", ");
  const restore = (h: FeatureHistoryItem) => {
    onClose();
    // Mốc đã qua thì bỏ, người đã xóa tài khoản thì bỏ: máy chủ không nhận hai thứ đó
    const ahead = (iso: string | null) => (iso && new Date(iso).getTime() > Date.now() ? iso : null);
    const ids = h.before.userIds.filter((id) => h.people.some((p) => p.id === id));
    ask({
      title: t("history.restoreTitle", { name }), text: t("history.restoreText", { state: words(h.before, h.people) }), confirm: t("history.restore"), reason: true, done: t("saved", { name }), refresh: REFRESH,
      run: (reason) => save(f, { on: h.before.on, audience: h.before.audience, userIds: ids, percent: h.before.percent, onAtUtc: ahead(h.before.onAt), offAtUtc: ahead(h.before.offAt) }, reason),
    });
  };
  return (
    <Dialog open wide onClose={onClose} title={t("history.title", { name })}>
      <div className="mt-4">
        <QueryView query={query}>
          {(list) => list.length === 0 ? <EmptyState title={t("history.empty")} hint={t("history.emptyHint")} /> : (
            <ol className="divide-y-2 divide-[var(--border-subtle)]">
              {list.map((h) => (
                <li key={h.id} className="flex flex-wrap items-start justify-between gap-3 py-3 first:pt-0">
                  <div className="min-w-0 flex-1 basis-64 text-sm">
                    <p className="break-words font-bold">{t("history.change", { from: words(h.before, h.people), to: words(h.after, h.people) })}</p>
                    <p className="break-words">{h.reason}</p>
                    <p className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(h.atUtc)}{h.actorEmail && `, ${h.actorEmail}`}</p>
                  </div>
                  <Button size="sm" variant="outline" onClick={() => restore(h)}>{t("history.restore")}</Button>
                </li>
              ))}
            </ol>
          )}
        </QueryView>
        {f.code.startsWith("ai.") && <Note className="mt-4">{t("history.emergencyNote")}</Note>}
      </div>
    </Dialog>
  );
}
