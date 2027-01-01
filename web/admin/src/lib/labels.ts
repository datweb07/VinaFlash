"use client";

import { useTranslations } from "next-intl";
import { useMemo } from "react";
import { useFmt } from "./format";
import { codeKey } from "./text";

/** Các trường trong chi tiết nhật ký được phép hiện. Trường ngoài danh sách (mã định danh, khóa kỹ thuật) không hiện. */
const DETAIL_FIELDS = ["title", "name", "displayname", "email", "reason", "note", "oldname", "newname", "oldstreak", "restoredstreak", "previousroles", "newrole",
  "revokedcount", "revokedtokens", "audiencesegment", "targetcount", "status", "isactive", "lockreporteduser", "price", "units", "lessons", "count", "sizebytes",
  "storagekey", "valuejson", "before", "after", "platform", "version", "weekkey", "tier", "days", "amount", "coins", "gems", "code", "feature", "store", "emergencydisabled",
  "setting", "on", "audience", "percent", "onat", "offat", "state", "announceat", "currentversion", "notesvi", "notesen", "minos", "testedos", "endson", "notevi", "noteen", "isbeta",
  "minimumversion", "nudge", "nudgevi", "nudgeen", "submittedon", "link", "autoannounce", "textvi", "texten", "startsatutc", "endsatutc", "rows",
  "lessonpasscoins", "perfectlessonbonuscoins", "dailygoalcoins", "dailycoinearncap", "streakmilestonecoins", "streakmilestonegems", "achievementunlockgems",
  "deltaamount", "currency", "periods", "confirmdisqualify", "removetext", "resolutionstatus", "credited", "ordercode", "gemsrevoked", "behavior", "revokedatutc", "islocked", "lockoutend", "lockreason", "quantity", "expiresatutc", "isdeleted", "username", "selectedtitlecode", "backgroundcode", "bodycode", "facecode", "haircode", "hatcode", "accessorycode", "framecode", "description", "sortorder", "totalxp", "xpawarded", "sourcekind", "timezoneid", "reconcileddays", "reconciledweeks", "period", "ruletype", "targetvalue", "rewardcoins", "rewardgems", "slug", "subtitle", "cefrlevel", "topic", "isdialogue", "estimatedminutes", "ispublished", "word", "ipa", "partofspeech", "meaningvi", "featuredate", "isidiom", "expression", "inboxonly", "inboxdeliveredcount", "pushacceptedcount", "dailynewcardlimit", "fronttext", "backtext", "phonetic", "examplesentence", "notes", "restoredcards"] as const;
type DetailField = (typeof DETAIL_FIELDS)[number];
const isField = (key: string): key is DetailField => (DETAIL_FIELDS as readonly string[]).includes(key);

/** Đổi mã nội bộ của máy chủ sang chữ cho người quản trị đọc. Không hiện mã hay số enum trên giao diện. */
export function useLabels() {
  const t = useTranslations("admin.labels");
  const common = useTranslations("common");
  const fmt = useFmt();
  return useMemo(() => {
    const find = (group: string, code: string): string | null => {
      const key = `${group}.${code}` as "auditAction.other";
      return /^[A-Za-z0-9_]+$/.test(code) && t.has(key) ? t(key) : null;
    };
    const plainValue = (field: string, value: unknown): string | null => {
      if (value === null || value === undefined || value === "") return null;
      if (typeof value === "boolean") return ["on", "isactive", "autoannounce", "emergencydisabled"].includes(field) ? common(value ? "on" : "off") : common(value ? "yes" : "no");
      if (typeof value === "number") return field === "sizebytes" ? fmt.bytes(value) : field === "tier" ? find("tier", String(value)) : field === "currency" ? find("currency", String(value)) : field === "resolutionstatus" ? find("reportStatus", String(value)) : field === "period" ? find("questPeriod", String(value)) : field === "ruletype" ? find("questRule", String(value)) : field === "cefrlevel" ? find("cefr", String(value)) : fmt.num(value);
      if (Array.isArray(value)) return value.map((v) => find("role", String(v)) ?? String(v)).join(", ") || common("none");
      if (typeof value === "object") return null;
      const text = String(value);
      switch (field) {
        case "behavior": return find("behavior", text);
        case "newrole": return find("role", text) ?? text;
        case "audiencesegment": return find("segment", text);
        case "status": return find("contentStatus", text) ?? find("campaignStatus", text) ?? find("releaseState", text) ?? find("storeState", text);
        case "platform": return find("platform", text);
        case "storagekey": return text.split("/").pop() ?? null;
        case "feature": case "setting": return find(field, codeKey(text));
        case "state": return find("releaseState", text.toLowerCase()) ?? find("storeState", text.toLowerCase());
        case "audience": case "nudge": return find(field, text);
        case "onat": case "offat": case "announceat": case "startsatutc": case "endsatutc": case "revokedatutc": case "lockoutend": case "expiresatutc": return fmt.dateTime(text);
        case "endson": case "submittedon": return fmt.date(text);
        case "valuejson": case "before": case "after":
          return text === "true" ? common("on") : text === "false" ? common("off") : /^-?\d+([.,]\d+)?$/.test(text) ? text : /^[[{]/.test(text) ? null : text;
        default: return text;
      }
    };
    const details = (json?: string | null): { label: string; value: string }[] => {
      let data: unknown;
      try { data = JSON.parse(json ?? ""); } catch { return []; }
      if (typeof data !== "object" || data === null) return [];
      const rows = Object.entries(data).map(([k, v]) => [k.toLowerCase(), v] as const);
      const before = rows.find(([k]) => k === "before")?.[1], after = rows.find(([k]) => k === "after")?.[1];
      const isMap = (v: unknown): v is Record<string, unknown> => typeof v === "object" && v !== null && !Array.isArray(v);
      // Hai bản trước và sau là đối tượng: chỉ kể trường nào đổi và có tên đọc được
      const changed = isMap(before) && isMap(after)
        ? Object.keys(after).filter((k) => JSON.stringify(before[k]) !== JSON.stringify(after[k])).flatMap((k) => {
            const field = k.toLowerCase();
            if (!isField(field)) return [];
            const from = plainValue(field, before[k]) ?? common("none"), to = plainValue(field, after[k]) ?? common("none");
            return [{ label: t(`field.${field}`), value: t("fromTo", { from, to }) }];
          })
        : [];
      return [...changed, ...rows.flatMap(([field, raw]) => {
        const value = isField(field) ? plainValue(field, raw) : null;
        return isField(field) && value !== null ? [{ label: t(`field.${field}`), value }] : [];
      })];
    };
    return {
      find, details,
      auditAction: (code: string) => find("auditAction", code) ?? t("auditAction.other"),
      entity: (name: string) => find("entity", name) ?? t("entity.other"),
      contentStatus: (status: string | number) => find("contentStatus", String(status)) ?? t("unknown"),
      campaignStatus: (status: string) => find("campaignStatus", status) ?? t("unknown"),
      role: (role: string) => find("role", role) ?? role,
      segment: (code: string) => find("segment", code) ?? t("unknown"),
    };
  }, [t, common, fmt]);
}

export const contentTone = (status: string | number) => (status === 1 || status === "Published" ? "success" : status === 2 || status === "InReview" ? "warning" : "neutral") as "success" | "warning" | "neutral";
