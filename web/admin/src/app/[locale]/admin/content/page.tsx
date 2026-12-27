import { cookies } from "next/headers";
import { readPane } from "@/lib/text";
import { LESSON_PANE } from "./lesson-pane";
import { ContentPage } from "./content-page";

/** Độ rộng cây bài học đọc từ cookie ở máy chủ để trang không giật lúc mở. */
export default async function Page() {
  return <ContentPage pane={readPane((await cookies()).get("vf_lessons")?.value, LESSON_PANE)} />;
}
