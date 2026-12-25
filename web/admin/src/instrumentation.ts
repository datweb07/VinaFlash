import { reportError } from "@/lib/report-error";

export async function onRequestError(error: unknown, _request: unknown, context: { routePath: string }) {
  await reportError(error, `server ${context.routePath}`);
}
