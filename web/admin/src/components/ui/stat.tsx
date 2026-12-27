/** Một con số có tên và lời giải thích, đặt trong thẻ dl. */
export function Stat({ label, value, note }: { label: React.ReactNode; value: React.ReactNode; note?: React.ReactNode }) {
  return (
    <div className="min-w-0">
      <dt className="text-sm text-[var(--web-soft)]">{label}</dt>
      <dd className="mt-0.5 break-words text-2xl font-extrabold tabular-nums">{value}</dd>
      {note && <dd className="mt-0.5 text-[13px] text-[var(--web-soft)]">{note}</dd>}
    </div>
  );
}
