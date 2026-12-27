"use client";

import { useEffect, useState } from "react";
import type { ReleaseFile } from "@/lib/releases";
import { formatBytes } from "@/lib/utils";

type Kind = ReleaseFile["kind"];

const LABEL: Record<Kind, string> = {
  android: "Tải cho Android",
  windows: "Tải cho Windows",
  macos: "Tải cho máy Mac",
  ios: "Tải cho iPhone, iPad",
  linux: "Tải cho Linux",
  "android-universal": "Android máy cũ (mọi loại chip)",
};
const ORDER: Kind[] = ["android", "windows", "macos", "linux", "android-universal", "ios"];
const NAME: Partial<Record<Kind, string>> = { macos: "máy Mac", ios: "iPhone và iPad", linux: "Linux" };

function FileCard({ file, primary }: { file: ReleaseFile; primary: boolean }) {
  return (
    <div className="space-y-2 rounded-2xl border-2 border-[var(--border-subtle)] p-4">
      <a
        href={file.url}
        className={`inline-block rounded-2xl px-5 py-3 font-extrabold ${primary ? "bg-[var(--accent-primary-shadow)] text-[var(--accent-on-primary)]" : "border-2 border-[var(--border-subtle)]"}`}
      >
        {LABEL[file.kind]}
      </a>
      {file.kind === "ios" && <p className="text-sm font-bold">Bản thử nghiệm, dành cho người biết tự cài.</p>}
      <p className="text-sm text-[var(--text-secondary)]">{file.name}, {formatBytes(file.size)}</p>
      {file.sha256 && <p className="break-all font-mono text-xs text-[var(--text-secondary)]">SHA-256: {file.sha256}</p>}
    </div>
  );
}

/** Các tệp của bản mới nhất, tệp hợp với máy đang xem đứng đầu. Nền tảng nào không có tệp thì không có nút. */
export function DownloadFiles({ files, platform }: { files: ReleaseFile[]; platform: Kind }) {
  const [mine, setMine] = useState(platform);
  // iPad tự nhận là Mac, chỉ khác ở chỗ có màn hình cảm ứng
  useEffect(() => {
    if (platform === "macos" && navigator.maxTouchPoints > 1) setMine("ios");
  }, [platform]);

  const sorted = [mine, ...ORDER.filter((k) => k !== mine)].flatMap((kind) => files.filter((f) => f.kind === kind));
  const missing = files.some((f) => f.kind === mine) ? undefined : NAME[mine];
  return (
    <>
      {missing && <p>Chưa có bản cho {missing}. Các bản đang có:</p>}
      <div className="grid gap-3 sm:grid-cols-2">
        {sorted.map((f) => <FileCard key={f.name} file={f} primary={f.kind === mine} />)}
      </div>
    </>
  );
}
