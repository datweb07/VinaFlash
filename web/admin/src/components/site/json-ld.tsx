import { withLocale } from "@/lib/paths";
import { MICROSOFT_STORE, UPTODOWN_STORE } from "@/lib/platforms";
import { GITHUB_REPO, siteUrl } from "@/lib/public-config";

interface FaqItem { question: string; answer: string }

interface Props {
  locale: "vi" | "en";
  description: string;
  faq: FaqItem[];
}

const safeJson = (data: unknown) => JSON.stringify(data).replace(/</g, "\\u003c");

/** Dữ liệu có cấu trúc JSON-LD cho Google (SoftwareApplication và FAQPage khớp đúng nội dung trang chủ). */
export function VinaFlashJsonLd({ locale, description, faq }: Props) {
  const base = siteUrl();
  const softwareSchema = {
    "@context": "https://schema.org",
    "@type": "SoftwareApplication",
    name: "VinaFlash",
    applicationCategory: "EducationalApplication",
    operatingSystem: "Windows, Android",
    inLanguage: ["vi", "en"],
    url: `${base}${withLocale(locale, "/")}`,
    downloadUrl: `${base}${withLocale(locale, "/download")}`,
    image: `${base}/share/${locale}.png`,
    description,
    offers: {
      "@type": "Offer",
      price: "0",
      priceCurrency: locale === "en" ? "USD" : "VND",
    },
    author: {
      "@type": "Person",
      name: "Dat Truong",
      url: "https://github.com/datweb07",
    },
    sameAs: [
      `https://github.com/${GITHUB_REPO}`,
      MICROSOFT_STORE.link,
      UPTODOWN_STORE.link,
    ],
  };

  const faqSchema = {
    "@context": "https://schema.org",
    "@type": "FAQPage",
    mainEntity: faq.map(({ question, answer }) => ({
      "@type": "Question",
      name: question,
      acceptedAnswer: { "@type": "Answer", text: answer },
    })),
  };

  return (
    <>
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: safeJson(softwareSchema) }} />
      {faq.length > 0 && <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: safeJson(faqSchema) }} />}
    </>
  );
}
