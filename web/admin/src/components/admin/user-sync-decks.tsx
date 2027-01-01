"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { FormDialog, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Checkbox, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { Stat } from "@/components/ui/stat";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import type { PagedResult } from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";

type DeckRow = {
  id: string; name: string; description: string | null; dailyNewCardLimit: number;
  activeCardCount: number; deletedCardCount: number; isDeleted: boolean;
  createdAt: string; updatedAt: string; version: string;
};
type SyncOverview = {
  activeDeckCount: number; deletedDeckCount: number; activeCardCount: number; deletedCardCount: number;
  reviewLogCount: number; latestSyncAtUtc: string | null; decks: PagedResult<DeckRow>;
};
type CardRow = {
  id: string; deckId: string; frontText: string; backText: string; phonetic: string | null;
  exampleSentence: string | null; notes: string | null; repetitionCount: number; intervalDays: number;
  easeFactor: number; nextReviewAt: string | null; lastReviewedAt: string | null;
  isDeleted: boolean; updatedAt: string; version: string;
};

type DeckDialogState = { mode: "edit"; row: DeckRow } | { mode: "state"; row: DeckRow };
type CardDialogState = { mode: "edit"; deck: DeckRow; row: CardRow } | { mode: "state"; deck: DeckRow; row: CardRow };

const base = (id: string) => `api/admin/users/${id}/profile/decks`;

export function UserSyncDecks({ id, onAudit }: { id: string; onAudit: () => void }) {
  const t = useTranslations("admin.syncDecks");
  const fmt = useFmt();
  const { values, page, set } = useUrlState({ deckStatus: "all", deckSearch: "", cardStatus: "all", cardSearch: "" });
  const deckStatus = values.deckStatus === "active" || values.deckStatus === "deleted" ? values.deckStatus : "all";
  const cardStatus = values.cardStatus === "active" || values.cardStatus === "deleted" ? values.cardStatus : "all";
  const [selectedDeck, setSelectedDeck] = React.useState<DeckRow | null>(null);
  const [cardPage, setCardPage] = React.useState(1);
  const [deckDialog, setDeckDialog] = React.useState<DeckDialogState | null>(null);
  const [cardDialog, setCardDialog] = React.useState<CardDialogState | null>(null);

  const decksQuery = useQuery({
    queryKey: ["user", id, "sync-decks", page, deckStatus, values.deckSearch],
    queryFn: ({ signal }) => apiFetch<SyncOverview>(`${base(id)}?${new URLSearchParams({
      page: String(page), pageSize: "20", status: deckStatus, search: values.deckSearch,
    })}`, { signal }),
    refetchInterval: 10_000,
  });

  const activeSelected = selectedDeck
    ? decksQuery.data?.decks.items.find((d) => d.id === selectedDeck.id) ?? selectedDeck
    : null;

  const cardsQuery = useQuery({
    queryKey: ["user", id, "sync-cards", activeSelected?.id, cardPage, cardStatus, values.cardSearch],
    enabled: activeSelected !== null,
    queryFn: ({ signal }) => apiFetch<PagedResult<CardRow>>(`${base(id)}/${activeSelected!.id}/cards?${new URLSearchParams({
      page: String(cardPage), pageSize: "20", status: cardStatus, search: values.cardSearch,
    })}`, { signal }),
  });

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <p className="max-w-3xl text-sm leading-relaxed text-[var(--web-soft)]">{t("hint")}</p>
        <div className="flex flex-wrap gap-2">
          <Button size="sm" variant="outline" onClick={onAudit}>{t("history")}</Button>
          <Button size="sm" variant="outline" disabled={decksQuery.isFetching || cardsQuery.isFetching}
            onClick={() => { void decksQuery.refetch(); if (activeSelected) void cardsQuery.refetch(); }}>{t("reload")}</Button>
        </div>
      </div>

      <QueryView query={decksQuery}>{(o) => (
        <dl className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          <Stat label={t("activeDecks")} value={fmt.num(o.activeDeckCount)} note={t("deletedCount", { count: o.deletedDeckCount })} />
          <Stat label={t("activeCards")} value={fmt.num(o.activeCardCount)} note={t("deletedCount", { count: o.deletedCardCount })} />
          <Stat label={t("reviewLogs")} value={fmt.num(o.reviewLogCount)} />
          <Stat label={t("latestSync")} value={o.latestSyncAtUtc ? fmt.dateTime(o.latestSyncAtUtc) : t("never")} />
        </dl>
      )}</QueryView>

      <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("lwwHint")}</p>

      <div className="grid gap-3 sm:grid-cols-[minmax(0,1fr)_180px]">
        <Field label={t("searchDecks")}><Input type="search" maxLength={100} value={values.deckSearch} onChange={(e) => set({ deckSearch: e.target.value, page: 1 })} /></Field>
        <Field label={t("status")}><Select value={deckStatus} onChange={(e) => set({ deckStatus: e.target.value, page: 1 })}>
          {(["all", "active", "deleted"] as const).map((s) => <option key={s} value={s}>{t(`statusFilter.${s}`)}</option>)}
        </Select></Field>
      </div>

      <DataTable
        label={t("decks")}
        query={decksQuery}
        rows={decksQuery.data?.decks.items}
        rowKey={(d) => d.id}
        empty={{ title: t("emptyDecks") }}
        paging={{ page, pages: decksQuery.data?.decks.totalPages ?? 0, total: decksQuery.data?.decks.totalCount ?? 0, onPage: (next) => set({ page: next }) }}
        columns={[
          { key: "name", header: t("deckName"), cell: (d) => <><p className="font-bold break-words">{d.name}</p>{d.description && <p className="max-w-md text-[13px] text-[var(--web-soft)]">{d.description}</p>}</> },
          { key: "cards", header: t("cardsCount"), cell: (d) => t("activeDeletedCards", { active: d.activeCardCount, deleted: d.deletedCardCount }) },
          { key: "limit", header: t("dailyLimit"), right: true, cell: (d) => fmt.num(d.dailyNewCardLimit) },
          { key: "status", header: t("status"), cell: (d) => <Badge tone={d.isDeleted ? "warning" : "success"}>{t(d.isDeleted ? "deleted" : "active")}</Badge> },
          { key: "updated", header: t("updated"), cell: (d) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(d.updatedAt)}</span> },
        ]}
        actions={(d) => (
          <div className="flex flex-wrap gap-2">
            <Button size="sm" variant={activeSelected?.id === d.id ? "primary" : "outline"}
              onClick={() => { setSelectedDeck(d); setCardPage(1); }}>{t("viewCards")}</Button>
            <Button size="sm" variant="outline" onClick={() => setDeckDialog({ mode: "edit", row: d })}>{t("edit")}</Button>
            <Button size="sm" variant="outline" onClick={() => setDeckDialog({ mode: "state", row: d })}>{t(d.isDeleted ? "restore" : "softDelete")}</Button>
          </div>
        )}
      />

      {activeSelected && (
        <div className="space-y-4 rounded-2xl border border-[var(--border-subtle)] p-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h3 className="text-lg font-extrabold">{t("cardsInDeck", { name: activeSelected.name })}</h3>
              {activeSelected.isDeleted && <p className="text-sm text-[var(--web-warning-text)]">{t("deckDeletedNotice")}</p>}
            </div>
            <Button size="sm" variant="outline" onClick={() => setSelectedDeck(null)}>{t("closeCards")}</Button>
          </div>

          <div className="grid gap-3 sm:grid-cols-[minmax(0,1fr)_180px]">
            <Field label={t("searchCards")}><Input type="search" maxLength={100} value={values.cardSearch} onChange={(e) => { set({ cardSearch: e.target.value }); setCardPage(1); }} /></Field>
            <Field label={t("status")}><Select value={cardStatus} onChange={(e) => { set({ cardStatus: e.target.value }); setCardPage(1); }}>
              {(["all", "active", "deleted"] as const).map((s) => <option key={s} value={s}>{t(`statusFilter.${s}`)}</option>)}
            </Select></Field>
          </div>

          <DataTable
            label={t("cards")}
            query={cardsQuery}
            rows={cardsQuery.data?.items}
            rowKey={(c) => c.id}
            empty={{ title: t("emptyCards") }}
            paging={{ page: cardPage, pages: cardsQuery.data?.totalPages ?? 0, total: cardsQuery.data?.totalCount ?? 0, onPage: setCardPage }}
            columns={[
              { key: "front", header: t("front"), cell: (c) => <><p className="font-bold break-words">{c.frontText}</p>{c.phonetic && <p className="text-[13px] text-[var(--web-soft)]">{c.phonetic}</p>}</> },
              { key: "back", header: t("back"), cell: (c) => <><p className="break-words">{c.backText}</p>{c.exampleSentence && <p className="text-[13px] text-[var(--web-soft)]">{c.exampleSentence}</p>}</> },
              { key: "sm2", header: t("schedule"), cell: (c) => <><p className="text-[13px]">{t("repsInterval", { reps: c.repetitionCount, days: c.intervalDays })}</p>{c.nextReviewAt && <p className="text-xs text-[var(--web-soft)]">{t("nextReview", { date: fmt.dateTime(c.nextReviewAt) })}</p>}</> },
              { key: "status", header: t("status"), cell: (c) => <Badge tone={c.isDeleted ? "warning" : "success"}>{t(c.isDeleted ? "deleted" : "active")}</Badge> },
            ]}
            actions={(c) => (
              <div className="flex flex-wrap gap-2">
                <Button size="sm" variant="outline" onClick={() => setCardDialog({ mode: "edit", deck: activeSelected, row: c })}>{t("edit")}</Button>
                <Button size="sm" variant="outline" disabled={c.isDeleted && activeSelected.isDeleted}
                  onClick={() => setCardDialog({ mode: "state", deck: activeSelected, row: c })}>{t(c.isDeleted ? "restore" : "softDelete")}</Button>
              </div>
            )}
          />
        </div>
      )}

      <DeckDialog
        key={deckDialog ? `${deckDialog.mode}-${deckDialog.row.id}-${deckDialog.row.version}` : "closed"}
        userId={id}
        dialog={deckDialog}
        onClose={() => setDeckDialog(null)}
      />
      <CardDialog
        key={cardDialog ? `${cardDialog.mode}-${cardDialog.row.id}-${cardDialog.row.version}` : "closed"}
        userId={id}
        dialog={cardDialog}
        onClose={() => setCardDialog(null)}
      />
    </div>
  );
}

function DeckDialog({ userId, dialog, onClose }: { userId: string; dialog: DeckDialogState | null; onClose: () => void }) {
  const t = useTranslations("admin.syncDecks");
  const common = useTranslations("common");
  const row = dialog?.row ?? null;
  const isState = dialog?.mode === "state";
  const nextDeleted = row ? !row.isDeleted : false;

  const [name, setName] = React.useState(row?.name ?? "");
  const [description, setDescription] = React.useState(row?.description ?? "");
  const [limit, setLimit] = React.useState(String(row?.dailyNewCardLimit ?? 20));
  const [restoreCards, setRestoreCards] = React.useState(true);
  const [reason, setReason] = React.useState("");

  const cleanName = name.trim();
  const cleanDesc = description.trim();
  const cleanReason = reason.trim();
  const limitNum = Number(limit);
  const badEdit = !isState && (!cleanName || cleanName.length > 100 || !Number.isSafeInteger(limitNum) || limitNum < 1 || limitNum > 200);
  const badReason = cleanReason.length < 5 || cleanReason.length > 300;
  const key = useOnceKey(userId, dialog?.mode, row?.id, row?.version, cleanName, cleanDesc, limitNum, nextDeleted, restoreCards, cleanReason);

  return (
    <FormDialog
      open={dialog !== null}
      onClose={onClose}
      title={isState && row ? t(nextDeleted ? "deleteDeckTitle" : "restoreDeckTitle", { name: row.name }) : t("editDeck")}
      submit={isState ? t(nextDeleted ? "softDelete" : "restore") : t("confirmEdit")}
      danger={isState && nextDeleted}
      disabled={badEdit || badReason}
      refresh={["user", "audit"]}
      done={t("saved")}
      run={() => isState
        ? sendJson(`${base(userId)}/${row!.id}/state`, "POST", {
            isDeleted: nextDeleted, restoreCards: !nextDeleted && restoreCards,
            reason: cleanReason, idempotencyKey: key, version: row!.version,
          })
        : sendJson(`${base(userId)}/${row!.id}`, "PUT", {
            name: cleanName, description: cleanDesc || null, dailyNewCardLimit: limitNum,
            reason: cleanReason, idempotencyKey: key, version: row!.version,
          })}
    >
      {isState && row ? (
        <>
          <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t(nextDeleted ? "deleteDeckHint" : "restoreDeckHint")}</p>
          {!nextDeleted && row.deletedCardCount > 0 && (
            <Checkbox label={t("restoreCardsLabel", { count: row.deletedCardCount })} checked={restoreCards} onChange={(e) => setRestoreCards(e.target.checked)} />
          )}
        </>
      ) : (
        <>
          <Field label={t("deckName")}><Input maxLength={100} value={name} onChange={(e) => setName(e.target.value)} /></Field>
          <Field label={t("description")}><Textarea maxLength={500} value={description} onChange={(e) => setDescription(e.target.value)} /></Field>
          <Field label={t("dailyLimit")}><Input type="number" min={1} max={200} value={limit} onChange={(e) => setLimit(e.target.value)} /></Field>
        </>
      )}
      <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}

function CardDialog({ userId, dialog, onClose }: { userId: string; dialog: CardDialogState | null; onClose: () => void }) {
  const t = useTranslations("admin.syncDecks");
  const common = useTranslations("common");
  const row = dialog?.row ?? null;
  const deck = dialog?.deck ?? null;
  const isState = dialog?.mode === "state";
  const nextDeleted = row ? !row.isDeleted : false;

  const [front, setFront] = React.useState(row?.frontText ?? "");
  const [back, setBack] = React.useState(row?.backText ?? "");
  const [phonetic, setPhonetic] = React.useState(row?.phonetic ?? "");
  const [example, setExample] = React.useState(row?.exampleSentence ?? "");
  const [notes, setNotes] = React.useState(row?.notes ?? "");
  const [reason, setReason] = React.useState("");

  const cleanFront = front.trim();
  const cleanBack = back.trim();
  const cleanReason = reason.trim();
  const badEdit = !isState && (!cleanFront || !cleanBack);
  const badReason = cleanReason.length < 5 || cleanReason.length > 300;
  const key = useOnceKey(userId, dialog?.mode, deck?.id, row?.id, row?.version, cleanFront, cleanBack, phonetic.trim(), example.trim(), notes.trim(), nextDeleted, cleanReason);

  return (
    <FormDialog
      open={dialog !== null}
      onClose={onClose}
      title={isState && row ? t(nextDeleted ? "deleteCardTitle" : "restoreCardTitle", { front: row.frontText }) : t("editCard")}
      submit={isState ? t(nextDeleted ? "softDelete" : "restore") : t("confirmEdit")}
      danger={isState && nextDeleted}
      disabled={badEdit || badReason}
      refresh={["user", "audit"]}
      done={t("saved")}
      run={() => isState
        ? sendJson(`${base(userId)}/${deck!.id}/cards/${row!.id}/state`, "POST", {
            isDeleted: nextDeleted, reason: cleanReason, idempotencyKey: key, version: row!.version,
          })
        : sendJson(`${base(userId)}/${deck!.id}/cards/${row!.id}`, "PUT", {
            frontText: cleanFront, backText: cleanBack, phonetic: phonetic.trim() || null,
            exampleSentence: example.trim() || null, notes: notes.trim() || null,
            reason: cleanReason, idempotencyKey: key, version: row!.version,
          })}
    >
      {isState ? (
        <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t(nextDeleted ? "deleteCardHint" : "restoreCardHint")}</p>
      ) : (
        <>
          <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("sm2Preserved")}</p>
          <Field label={t("front")}><Input maxLength={200} value={front} onChange={(e) => setFront(e.target.value)} /></Field>
          <Field label={t("back")}><Textarea maxLength={500} value={back} onChange={(e) => setBack(e.target.value)} /></Field>
          <Field label={t("phonetic")}><Input maxLength={100} value={phonetic} onChange={(e) => setPhonetic(e.target.value)} /></Field>
          <Field label={t("example")}><Input maxLength={500} value={example} onChange={(e) => setExample(e.target.value)} /></Field>
          <Field label={t("notes")}><Textarea maxLength={1000} value={notes} onChange={(e) => setNotes(e.target.value)} /></Field>
        </>
      )}
      <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}
