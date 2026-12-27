/** Lấy đúng phần lời một nhóm trang cần, để trang công khai không tải kèm lời của trang quản trị. */
export function pick<T extends object, K extends keyof T>(messages: T, ...keys: K[]): Pick<T, K> {
  return Object.fromEntries(keys.map((k) => [k, messages[k]])) as Pick<T, K>;
}
