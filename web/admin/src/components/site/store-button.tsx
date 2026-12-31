import type { SiteStore } from "@/lib/platforms";
import { thick } from "./button";

const MicrosoftLogo = () => (
  <svg viewBox="0 0 21 21" className="h-6 w-6 shrink-0" aria-hidden>
    <path fill="#f25022" d="M0 0h10v10H0z" /><path fill="#7fba00" d="M11 0h10v10H11z" />
    <path fill="#00a4ef" d="M0 11h10v10H0z" /><path fill="#ffb900" d="M11 11h10v10H11z" />
  </svg>
);

const UptodownLogo = () => (
  <svg viewBox="0 0 32 32" className="h-6 w-6 shrink-0" aria-hidden>
    <path fill="#00aad5" d="M16 1l4 4-4 4-4-4zm0 10l5 5 5-5 5 5-15 15L1 16l5-5 5 5z" />
  </svg>
);

/** Nút sang trang của app trên một cửa hàng. */
export const StoreButton = ({ store, label }: { store: SiteStore; label: string }) => (
  <a href={store.link} className={thick("plain", "px-8 py-4 text-lg")}>
    {store.link.startsWith("https://apps.microsoft.com/") && <MicrosoftLogo />}
    {/^https:\/\/(?:[^/]+\.)?uptodown\.com\//i.test(store.link) && <UptodownLogo />}
    {label}
  </a>
);
