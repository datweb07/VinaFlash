"use client";

import { useTranslations } from "next-intl";
import { useAsk } from "@/components/ui/dialog";
import { sendJson } from "@/lib/api-client";

type Person = { id: string; displayName: string; email: string };
const REFRESH = ["users", "user", "todo"];

/** Các việc với một tài khoản, dùng ở danh sách và ở trang chi tiết. */
export function useUserActions() {
  const t = useTranslations("admin.users");
  const ask = useAsk();
  const post = (u: Person, what: string, reason?: string) => sendJson(`api/admin/users/${u.id}/${what}`, "POST", { reason });
  const name = (u: Person) => ({ name: u.displayName, email: u.email });
  return {
    lock: (u: Person) => ask({ title: t("lockTitle", name(u)), text: t("lockText", name(u)), confirm: t("lock"), danger: true, reason: true, done: t("locked", name(u)), refresh: REFRESH, run: (reason) => post(u, "lock", reason) }),
    unlock: (u: Person) => ask({ title: t("unlockTitle", name(u)), text: t("unlockText", name(u)), confirm: t("unlock"), done: t("unlocked", name(u)), refresh: REFRESH, run: () => post(u, "unlock") }),
    signOut: (u: Person) => ask({ title: t("signOutTitle", name(u)), text: t("signOutText"), confirm: t("signOut"), done: t("signedOut", name(u)), refresh: REFRESH, run: () => post(u, "revoke-tokens") }),
    promote: (u: Person) => ask({ title: t("promoteTitle", name(u)), text: t("promoteText", name(u)), confirm: t("promote"), danger: true, reason: true, word: t("promoteWord"), done: t("promoted", name(u)), refresh: REFRESH, run: (reason) => sendJson(`api/admin/users/${u.id}/role`, "PUT", { role: "Admin", reason }) }),
    demote: (u: Person) => ask({ title: t("demoteTitle", name(u)), text: t("demoteText", name(u)), confirm: t("demote"), danger: true, reason: true, done: t("demoted", name(u)), refresh: REFRESH, run: (reason) => sendJson(`api/admin/users/${u.id}/role`, "PUT", { role: "User", reason }) }),
  };
}
