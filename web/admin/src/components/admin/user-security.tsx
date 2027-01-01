"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { FormDialog, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { Stat } from "@/components/ui/stat";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";

type ResetCodeRow = { id: string; createdAtUtc: string; expiresAtUtc: string; usedAtUtc: string | null; attempts: number };
type SecurityInfo = {
  email: string; emailConfirmed: boolean; hasPassword: boolean; isLocked: boolean; lockoutEnd: string | null;
  resetEmailConfigured: boolean; activeRefreshTokenCount: number; recentPasswordResets: ResetCodeRow[];
};
type PrivacyInfo = {
  initialized: boolean; deletionStatus: "none" | "pending_deletion" | "anonymized";
  deletionRequestedAtUtc: string | null; scheduledAnonymizationAtUtc: string | null; anonymizedAtUtc: string | null;
  deletionReason: string | null; policyVersionAccepted: string | null; policyAcceptedAtUtc: string | null;
  isUnder16: boolean; microphoneConsentGranted: boolean; aiTutorConsentGranted: boolean;
  analyticsConsentGranted: boolean; aiMemoryOff: boolean;
};
type AiUsageDayRow = { dateUtc: string; turnsUsed: number; promptTokens: number; completionTokens: number; estimatedCostUsd: number };
type AiSessionRow = { id: string; scenarioTitle: string; cefrLevel: string; status: string; turnCount: number; estimatedCostUsd: number; createdAtUtc: string; completedAtUtc: string | null };
type ActiveAiRestriction = { id: string; reason: string; startsAtUtc: string; endsAtUtc: string | null; createdByName: string };
type AiUsageInfo = {
  totalTurns: number; totalPromptTokens: number; totalCompletionTokens: number; totalEstimatedCostUsd: number;
  sessionCount: number; memoryCount: number; openReportCount: number; activeRestriction: ActiveAiRestriction | null;
  dailyLogs: AiUsageDayRow[]; recentSessions: AiSessionRow[];
};
type SecuritySnapshot = { security: SecurityInfo; privacy: PrivacyInfo; aiUsage: AiUsageInfo };

const base = (id: string) => `api/admin/users/${id}/profile/security`;

export function UserSecurity({ id, onAudit }: { id: string; onAudit: () => void }) {
  const t = useTranslations("admin.userSecurity");
  const fmt = useFmt();
  const [resetOpen, setResetOpen] = React.useState(false);
  const [aiDialog, setAiDialog] = React.useState<"restrict" | "revoke" | null>(null);

  const query = useQuery({
    queryKey: ["user", id, "security"],
    queryFn: ({ signal }) => apiFetch<SecuritySnapshot>(base(id), { signal }),
    refetchInterval: 10_000,
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <p className="max-w-3xl text-sm leading-relaxed text-[var(--web-soft)]">{t("hint")}</p>
        <div className="flex flex-wrap gap-2">
          <Button size="sm" variant="outline" onClick={onAudit}>{t("history")}</Button>
          <Button size="sm" variant="outline" disabled={query.isFetching} onClick={() => void query.refetch()}>{t("reload")}</Button>
        </div>
      </div>

      <QueryView query={query}>{(s) => {
        const canSendReset = s.security.resetEmailConfigured && Boolean(s.security.email) && !s.security.isLocked && s.privacy.deletionStatus !== "anonymized";
        const aiRestriction = s.aiUsage.activeRestriction;
        return (
          <div className="space-y-6">
            {/* Security & Password Reset */}
            <section className="space-y-4 rounded-2xl border border-[var(--border-subtle)] p-4">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div>
                  <h3 className="text-lg font-extrabold">{t("securityTitle")}</h3>
                  <p className="text-sm text-[var(--web-soft)]">{s.security.email || t("noEmail")}</p>
                </div>
                <Button size="sm" disabled={!canSendReset} onClick={() => setResetOpen(true)}>{t("sendReset")}</Button>
              </div>
              {!canSendReset && (
                <p className="text-sm text-[var(--web-warning-text)]">
                  {t(!s.security.resetEmailConfigured ? "resetUnconfigured" : s.privacy.deletionStatus === "anonymized" ? "anonymizedBlocked" : s.security.isLocked ? "lockedBlocked" : "noEmail")}
                </p>
              )}
              <dl className="grid gap-4 sm:grid-cols-3">
                <Stat label={t("passwordState")} value={t(s.security.hasPassword ? "hasPassword" : "googleOnly")} />
                <Stat label={t("emailState")} value={t(s.security.emailConfirmed ? "confirmed" : "unconfirmed")} />
                <Stat label={t("refreshTokens")} value={fmt.num(s.security.activeRefreshTokenCount)} note={t("refreshTokensHint")} />
              </dl>
              <DataTable
                label={t("recentResets")}
                query={query}
                rows={s.security.recentPasswordResets}
                rowKey={(r) => r.id}
                empty={{ title: t("noResets") }}
                columns={[
                  { key: "at", header: t("requestedAt"), cell: (r) => fmt.dateTime(r.createdAtUtc) },
                  { key: "exp", header: t("expiresAt"), cell: (r) => fmt.dateTime(r.expiresAtUtc) },
                  { key: "attempts", header: t("attempts"), right: true, cell: (r) => fmt.num(r.attempts) },
                  { key: "state", header: t("status"), cell: (r) => <Badge tone={r.usedAtUtc ? "neutral" : "accent"}>{r.usedAtUtc ? t("usedAt", { date: fmt.dateTime(r.usedAtUtc) }) : t("unused")}</Badge> },
                ]}
              />
            </section>

            {/* Privacy & Data Deletion (Strictly Read-Only) */}
            <section className="space-y-4 rounded-2xl border border-[var(--border-subtle)] p-4">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div>
                  <h3 className="text-lg font-extrabold">{t("privacyTitle")}</h3>
                  <p className="text-sm text-[var(--web-soft)]">{t("privacyReadOnly")}</p>
                </div>
                <Badge tone={s.privacy.deletionStatus === "none" ? "success" : "warning"}>{t(`deletionStatus.${s.privacy.deletionStatus}`)}</Badge>
              </div>
              {s.privacy.deletionStatus !== "none" && (
                <div className="rounded-xl bg-[var(--bg-surface-hover)] p-3 text-sm space-y-1">
                  {s.privacy.deletionRequestedAtUtc && <p>{t("deletionRequested", { date: fmt.dateTime(s.privacy.deletionRequestedAtUtc) })}</p>}
                  {s.privacy.scheduledAnonymizationAtUtc && <p>{t("deletionScheduled", { date: fmt.dateTime(s.privacy.scheduledAnonymizationAtUtc) })}</p>}
                  {s.privacy.anonymizedAtUtc && <p>{t("deletionDone", { date: fmt.dateTime(s.privacy.anonymizedAtUtc) })}</p>}
                  {s.privacy.deletionReason && <p className="text-[var(--web-soft)]">{t("deletionReason", { reason: s.privacy.deletionReason })}</p>}
                </div>
              )}
              <div className="flex flex-wrap gap-2 text-sm">
                <Badge tone={s.privacy.aiTutorConsentGranted ? "success" : "neutral"}>{t("consentAi", { value: t(s.privacy.aiTutorConsentGranted ? "yes" : "no") })}</Badge>
                <Badge tone={s.privacy.microphoneConsentGranted ? "success" : "neutral"}>{t("consentMic", { value: t(s.privacy.microphoneConsentGranted ? "yes" : "no") })}</Badge>
                <Badge tone={s.privacy.analyticsConsentGranted ? "success" : "neutral"}>{t("consentAnalytics", { value: t(s.privacy.analyticsConsentGranted ? "yes" : "no") })}</Badge>
                <Badge tone={s.privacy.aiMemoryOff ? "warning" : "neutral"}>{t("aiMemoryOff", { value: t(s.privacy.aiMemoryOff ? "yes" : "no") })}</Badge>
                {s.privacy.isUnder16 && <Badge tone="warning">{t("under16")}</Badge>}
              </div>
            </section>

            {/* AI Usage & Per-User AI Restriction */}
            <section className="space-y-4 rounded-2xl border border-[var(--border-subtle)] p-4">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div>
                  <h3 className="text-lg font-extrabold">{t("aiTitle")}</h3>
                  <p className="text-sm text-[var(--web-soft)]">
                    {aiRestriction
                      ? t("aiRestrictedSummary", { reason: aiRestriction.reason, until: aiRestriction.endsAtUtc ? fmt.dateTime(aiRestriction.endsAtUtc) : t("permanent") })
                      : t("aiAllowedSummary")}
                  </p>
                </div>
                {aiRestriction ? (
                  <Button size="sm" variant="outline" onClick={() => setAiDialog("revoke")}>{t("liftAiRestriction")}</Button>
                ) : (
                  <Button size="sm" variant="danger" onClick={() => setAiDialog("restrict")}>{t("restrictAi")}</Button>
                )}
              </div>

              <dl className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
                <Stat label={t("aiTurns")} value={fmt.num(s.aiUsage.totalTurns)} />
                <Stat label={t("aiTokens")} value={fmt.num(s.aiUsage.totalPromptTokens + s.aiUsage.totalCompletionTokens)}
                  note={t("aiTokenBreakdown", { prompt: s.aiUsage.totalPromptTokens, completion: s.aiUsage.totalCompletionTokens })} />
                <Stat label={t("aiCost")} value={`$${s.aiUsage.totalEstimatedCostUsd.toFixed(4)}`} />
                <Stat label={t("aiSessions")} value={fmt.num(s.aiUsage.sessionCount)} note={t("aiMemoriesReports", { memories: s.aiUsage.memoryCount, reports: s.aiUsage.openReportCount })} />
              </dl>

              <DataTable
                label={t("aiDailyUsage")}
                query={query}
                rows={s.aiUsage.dailyLogs}
                rowKey={(r) => r.dateUtc}
                empty={{ title: t("noAiUsage") }}
                columns={[
                  { key: "date", header: t("date"), cell: (r) => fmt.date(r.dateUtc) },
                  { key: "turns", header: t("aiTurns"), right: true, cell: (r) => fmt.num(r.turnsUsed) },
                  { key: "tokens", header: t("aiTokens"), right: true, cell: (r) => fmt.num(r.promptTokens + r.completionTokens) },
                  { key: "cost", header: t("aiCost"), right: true, cell: (r) => `$${r.estimatedCostUsd.toFixed(4)}` },
                ]}
              />

              <DataTable
                label={t("aiRecentSessions")}
                query={query}
                rows={s.aiUsage.recentSessions}
                rowKey={(r) => r.id}
                empty={{ title: t("noAiSessions") }}
                columns={[
                  { key: "scenario", header: t("scenario"), cell: (r) => <><p className="font-bold">{r.scenarioTitle}</p><p className="text-xs text-[var(--web-soft)]">{r.cefrLevel}</p></> },
                  { key: "turns", header: t("aiTurns"), right: true, cell: (r) => fmt.num(r.turnCount) },
                  { key: "cost", header: t("aiCost"), right: true, cell: (r) => `$${r.estimatedCostUsd.toFixed(4)}` },
                  { key: "status", header: t("status"), cell: (r) => <Badge tone={r.status === "Active" ? "accent" : "neutral"}>{r.status}</Badge> },
                  { key: "at", header: t("startedAt"), cell: (r) => fmt.dateTime(r.createdAtUtc) },
                ]}
              />
            </section>

            <PasswordResetDialog key={`reset-${resetOpen}`} userId={id} email={s.security.email} open={resetOpen} onClose={() => setResetOpen(false)} />
            <AiRestrictionDialog key={`ai-${aiDialog}-${aiRestriction?.id}`} userId={id} mode={aiDialog} restriction={aiRestriction} onClose={() => setAiDialog(null)} />
          </div>
        );
      }}</QueryView>
    </div>
  );
}

function PasswordResetDialog({ userId, email, open, onClose }: { userId: string; email: string; open: boolean; onClose: () => void }) {
  const t = useTranslations("admin.userSecurity");
  const common = useTranslations("common");
  const [reason, setReason] = React.useState("");
  const cleanReason = reason.trim();
  const key = useOnceKey(userId, "password-reset", cleanReason);

  return (
    <FormDialog
      open={open}
      onClose={onClose}
      title={t("sendReset")}
      submit={t("confirmReset")}
      disabled={cleanReason.length < 5 || cleanReason.length > 300}
      refresh={["user", "audit"]}
      done={t("resetSent")}
      run={() => sendJson(`${base(userId)}/password-reset`, "POST", { reason: cleanReason, idempotencyKey: key })}
    >
      <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("resetDialogHint", { email })}</p>
      <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}

function AiRestrictionDialog({ userId, mode, restriction, onClose }: {
  userId: string; mode: "restrict" | "revoke" | null; restriction: ActiveAiRestriction | null; onClose: () => void;
}) {
  const t = useTranslations("admin.userSecurity");
  const common = useTranslations("common");
  const [duration, setDuration] = React.useState("7");
  const [customEnd, setCustomEnd] = React.useState("");
  const [reason, setReason] = React.useState("");
  const cleanReason = reason.trim();
  const isRevoke = mode === "revoke";

  const endsAtUtc = React.useMemo(() => {
    if (isRevoke || duration === "permanent") return null;
    if (duration === "custom") {
      const d = new Date(customEnd);
      return Number.isFinite(d.getTime()) && d.getTime() > Date.now() ? d.toISOString() : "invalid";
    }
    return new Date(Date.now() + Number(duration) * 86_400_000).toISOString();
  }, [isRevoke, duration, customEnd]);

  const key = useOnceKey(userId, mode, restriction?.id, duration, customEnd, cleanReason);

  return (
    <FormDialog
      open={mode !== null}
      onClose={onClose}
      title={t(isRevoke ? "liftAiRestriction" : "restrictAi")}
      submit={t(isRevoke ? "confirmLiftAi" : "confirmRestrictAi")}
      danger={!isRevoke}
      disabled={cleanReason.length < 5 || cleanReason.length > 300 || endsAtUtc === "invalid"}
      refresh={["user", "audit"]}
      done={t(isRevoke ? "aiLifted" : "aiRestricted")}
      run={() => isRevoke
        ? sendJson(`api/admin/users/${userId}/restrictions/${restriction!.id}/revoke`, "POST", { reason: cleanReason, idempotencyKey: key })
        : sendJson(`api/admin/users/${userId}/restrictions`, "POST", { behavior: "Ai", reason: cleanReason, endsAtUtc, idempotencyKey: key })}
    >
      <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t(isRevoke ? "liftAiHint" : "restrictAiHint")}</p>
      {!isRevoke && (
        <>
          <Field label={t("duration")}>
            <Select value={duration} onChange={(e) => setDuration(e.target.value)}>
              <option value="1">{t("daysCount", { count: 1 })}</option>
              <option value="7">{t("daysCount", { count: 7 })}</option>
              <option value="30">{t("daysCount", { count: 30 })}</option>
              <option value="permanent">{t("permanent")}</option>
              <option value="custom">{t("customDate")}</option>
            </Select>
          </Field>
          {duration === "custom" && (
            <Field label={t("customDate")}><Input type="datetime-local" value={customEnd} onChange={(e) => setCustomEnd(e.target.value)} /></Field>
          )}
        </>
      )}
      <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}
