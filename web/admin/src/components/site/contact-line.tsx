import { getTranslations } from "next-intl/server";
import { contactEmail } from "@/lib/public-config";
import { textLink } from "./button";

export async function ContactLine({ subject }: { subject: string }) {
  const t = await getTranslations("site.contact");
  const email = contactEmail();
  return <p>{email ? t.rich("email", { address: email, email: (text) => <a className={textLink} href={`mailto:${email}?subject=${encodeURIComponent(subject)}`}>{text}</a> }) : t("noEmail")}</p>;
}
