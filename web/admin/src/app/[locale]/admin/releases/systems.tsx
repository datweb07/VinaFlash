"use client";

import * as React from "react";
import { useTranslations } from "next-intl";
import { FormDialog } from "@/components/ui/dialog";
import { Button, Card, Checkbox, Field, Input, Note, Textarea } from "@/components/ui/primitives";
import { sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import type { PlatformCard } from "@/lib/types";

export function Systems({ cards }: { cards: PlatformCard[] }) {
  const t = useTranslations("admin.releases.systems");
  const fmt = useFmt();
  const labels = useLabels();
  const [edit, setEdit] = React.useState<PlatformCard | null>(null);
  return (
    <>
      <Note>{t("webOnly")}</Note>
      <Card title={t("title")}>
        <ul className="divide-y-2 divide-[var(--border-subtle)]">
          {cards.map((c) => {
            const s = c.support, name = labels.find("platform", c.platform)!;
            const facts = [[t("min"), s.minOs], [t("tested"), s.testedOs], [t("ends"), s.endsOn && fmt.date(s.endsOn)], [t("message"), s.noteVi]] as const;
            return (
              <li key={c.platform} className="flex flex-wrap items-start justify-between gap-3 py-4 first:pt-0 last:pb-0">
                <div className="min-w-0 flex-1 basis-64">
                  <p className="font-bold">{name}</p>
                  <dl className="mt-1 flex flex-wrap gap-x-6 gap-y-1 text-sm">
                    {facts.map(([label, value]) => <div key={label} className="flex min-w-0 gap-1.5"><dt className="shrink-0 text-[var(--web-soft)]">{label}:</dt><dd className="min-w-0 break-words font-semibold">{value || t("notSet")}</dd></div>)}
                  </dl>
                </div>
                <Button size="sm" variant="outline" aria-label={t("editOf", { system: name })} onClick={() => setEdit(c)}>{t("edit")}</Button>
              </li>
            );
          })}
        </ul>
      </Card>
      {edit && <SystemDialog card={edit} onClose={() => setEdit(null)} />}
    </>
  );
}

function SystemDialog({ card, onClose }: { card: PlatformCard; onClose: () => void }) {
  const t = useTranslations("admin.releases.systems");
  const name = useLabels().find("platform", card.platform)!;
  const s = card.support;
  const [d, setD] = React.useState({ minOs: s.minOs ?? "", testedOs: s.testedOs ?? "", endsOn: s.endsOn ?? "", noteVi: s.noteVi ?? "", noteEn: s.noteEn ?? "", isBeta: s.isBeta });
  const text = (key: "minOs" | "testedOs" | "endsOn" | "noteVi" | "noteEn") => ({ value: d[key], onChange: (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => setD({ ...d, [key]: e.target.value }) });
  return (
    <FormDialog open onClose={onClose} title={t("editTitle", { system: name })} submit={t("save")} done={t("saved", { system: name })} refresh={["releases"]}
      run={() => sendJson(`api/admin/releases/platforms/${card.platform}/support`, "PUT", { ...d, endsOn: d.endsOn || null, updatedAtUtc: s.updatedAtUtc })}>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t("min")} hint={t("minHint")}><Input maxLength={40} {...text("minOs")} /></Field>
        <Field label={t("tested")}><Input maxLength={40} {...text("testedOs")} /></Field>
        <Field label={t("ends")} hint={t("endsHint")}><Input type="date" {...text("endsOn")} /></Field>
      </div>
      <Checkbox label={t("beta")} hint={t("betaHint")} checked={d.isBeta} onChange={(e) => setD({ ...d, isBeta: e.target.checked })} />
      <Field label={t("noteVi")} hint={t("noteHint")}><Textarea maxLength={500} {...text("noteVi")} /></Field>
      <Field label={t("noteEn")}><Textarea maxLength={500} {...text("noteEn")} /></Field>
    </FormDialog>
  );
}
