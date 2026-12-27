import { cache } from "react";
import { siteReader } from "./platforms";
import { GITHUB_REPO, publicApiUrl } from "./public-config";

let reader: ReturnType<typeof siteReader> | undefined;

/** Dữ liệu trang công khai, mỗi lượt mở trang chỉ hỏi một lần. */
export const getSite = cache(() => (reader ??= siteReader(publicApiUrl(), GITHUB_REPO))());
