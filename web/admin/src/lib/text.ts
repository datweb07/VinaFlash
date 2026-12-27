/** Hàm thuần, không nhập thư viện để kiểm thử được bằng Node. */

/** Bỏ dấu và viết thường: gõ "nguoi dung" vẫn ra "Người dùng". */
export const plain = (text: string) => text.normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/đ/g, "d").replace(/Đ/g, "D").toLowerCase().trim();

/** Mã có dấu chấm, như "ai.tutor", thành khóa tra trong bảng chữ. */
export const codeKey = (code: string) => code.replace(/[^A-Za-z0-9]/g, "_");

export const slugOf = (text: string) => plain(text).replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "").slice(0, 80);

/** Giờ Việt Nam cho ô datetime-local, và ngược lại. Việt Nam không đổi giờ theo mùa nên luôn là +07:00. */
export const toVnInput = (iso?: string | null) => (iso ? new Date(new Date(iso).getTime() + 7 * 3600_000).toISOString().slice(0, 16) : "");
export const fromVnInput = (value: string) => (value ? new Date(`${value.length === 16 ? `${value}:00` : value}+07:00`).toISOString() : null);

export interface PaneState { width: number; collapsed: boolean }
export const PANE = { min: 208, max: 420, fallback: 256, rail: 72, rest: 480 };

/** Cookie dạng "256" hoặc "256c" (đang thu gọn). Giá trị hỏng thì dùng mặc định. */
export function readPane(value: string | undefined, limits = PANE): PaneState {
  const match = /^(\d{2,4})(c?)$/.exec(value ?? "");
  const width = Number(match?.[1]);
  return match && width >= limits.min && width <= limits.max ? { width, collapsed: match[2] === "c" } : { width: limits.fallback, collapsed: false };
}
export const writePane = (state: PaneState) => `${Math.round(state.width)}${state.collapsed ? "c" : ""}`;

/** Độ rộng cho vị trí con trỏ: dưới mức thấp nhất một khoảng thì thu gọn, và phần phải luôn còn đủ chỗ. */
export function dragPane(pointer: number, container: number, limits = PANE): { width: number; collapsed: boolean } {
  const max = Math.max(limits.min, Math.min(limits.max, container - limits.rest));
  if (pointer < limits.min - 40) return { width: limits.min, collapsed: true };
  return { width: Math.min(max, Math.max(limits.min, Math.round(pointer))), collapsed: false };
}
