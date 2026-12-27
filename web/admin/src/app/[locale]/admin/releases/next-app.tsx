"use client";

import * as React from "react";
import { useTranslations } from "next-intl";
import { FormDialog } from "@/components/ui/dialog";
import { Badge, Button, Card, Field, Input, Note, Select, Textarea } from "@/components/ui/primitives";
import { sendJson } from "@/lib/api-client";
import { useLabels } from "@/lib/labels";
import type { PlatformCard } from "@/lib/types";

const LEVELS = ["gentle", "recommended", "required"] as const;

/** Khung riêng: những thứ ở đây chưa chạy với app 1.4.1. */
export function NextApp({ cards }: { cards: PlatformCard[] }) {
  const t = useTranslations("admin.releases.next");
  const labels = useLabels();
  const [edit, setEdit] = React.useState<PlatformCard | null>(null);
  return (
    <>
      <Note tone="warning"><p className="font-extrabold">{t("effective")}</p><p className="mt-1 font-normal">{t("why")}</p></Note>
      <Card title={t("title")}>
        <ul className="divide-y-2 divide-[var(--border-subtle)]">
          {cards.map((c) => {
            const s = c.support, name = labels.find("platform", c.platform)!;
            return (
              <li key={c.platform} className="flex flex-wrap items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                <div className="min-w-0"><p className="flex flex-wrap items-center gap-2 font-bold">{name}{s.minimumVersion && <Badge>{labels.find("nudge", s.nudge)}</Badge>}</p>
                  <p className="text-sm text-[var(--web-soft)]">{!c.currentVersion ? t("noVersion") : s.minimumVersion ? t("minimumIs", { version: s.minimumVersion }) : t("noMinimum")}</p></div>
                <Button size="sm" variant="outline" disabled={!c.currentVersion} aria-label={t("editOf", { system: name })} onClick={() => setEdit(c)}>{t("edit")}</Button>
              </li>
            );
          })}
        </ul>
      </Card>
      {edit && <NudgeDialog card={edit} onClose={() => setEdit(null)} />}
    </>
  );
}

function NudgeDialog({ card, onClose }: { card: PlatformCard; onClose: () => void }) {
  const t = useTranslations("admin.releases.next");
  const labels = useLabels();
  const name = labels.find("platform", card.platform)!, s = card.support;
  const [d, setD] = React.useState({ minimumVersion: s.minimumVersion ?? "", nudge: LEVELS.indexOf(s.nudge), nudgeVi: s.nudgeVi ?? "", nudgeEn: s.nudgeEn ?? "" });
  const [word, setWord] = React.useState("");
  const version = d.minimumVersion.trim(), required = d.nudge === 2;
  const bad = version ? !/^v?\d+(\.\d+){1,3}$/.test(version) : d.nudge > 0;
  return (
    <FormDialog open onClose={onClose} title={t("editTitle", { system: name })} submit={t("save")} disabled={bad || required && word.trim().toLowerCase() !== t("word")} danger={required} done={t("saved", { system: name })} refresh={["releases"]}
      run={() => sendJson(`api/admin/releases/platforms/${card.platform}/nudge`, "PUT", { ...d, minimumVersion: version || null, updatedAtUtc: s.updatedAtUtc })}>
      <p className="text-sm">{t("limit", { version: card.currentVersion! })}</p>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t("minimum")} hint={t("minimumHint")} error={bad && t("badVersion")}><Input maxLength={32} placeholder={card.currentVersion!} value={d.minimumVersion} onChange={(e) => setD({ ...d, minimumVersion: e.target.value })} /></Field>
        <Field label={t("level")} hint={t(`levels.${LEVELS[d.nudge]!}`)}><Select value={d.nudge} onChange={(e) => setD({ ...d, nudge: Number(e.target.value) })}>{LEVELS.map((l, i) => <option key={l} value={i}>{labels.find("nudge", l)}</option>)}</Select></Field>
      </div>
      <Field label={t("messageVi")}><Textarea maxLength={240} value={d.nudgeVi} onChange={(e) => setD({ ...d, nudgeVi: e.target.value })} /></Field>
      <Field label={t("messageEn")}><Textarea maxLength={240} value={d.nudgeEn} onChange={(e) => setD({ ...d, nudgeEn: e.target.value })} /></Field>
      {required && <Field label={t("typeWord", { word: t("word") })}><Input autoComplete="off" value={word} onChange={(e) => setWord(e.target.value)} /></Field>}
    </FormDialog>
  );
}
