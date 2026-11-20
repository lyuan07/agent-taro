import { getJson, sendJson } from "@/lib/apiResponse";

export interface DirectTicketProject {
  name: string;
  repos: string[];
}

export interface DirectTicketResult {
  project: string;
  ticketId: string;
  title: string;
  ticketUrl: string | null;
  runId: string | null;
  state: "created" | "queued" | "running";
  note: string | null;
  executionMode: DirectTicketExecutionMode;
}

export type DirectTicketExecutionMode = "fast" | "big";

export function fetchDirectTicketProjects(signal?: AbortSignal): Promise<DirectTicketProject[]> {
  return getJson<DirectTicketProject[]>("/api/direct-tickets/projects", signal);
}

export function createAndRunTicket(
  project: string,
  title: string,
  description: string,
  executionMode: DirectTicketExecutionMode,
  attachmentDialogId?: string,
  signal?: AbortSignal,
): Promise<DirectTicketResult> {
  return sendJson<DirectTicketResult>(
    "POST",
    `/api/direct-tickets/${encodeURIComponent(project)}`,
    { title, description, executionMode, attachmentDialogId: attachmentDialogId || null },
    signal,
  );
}

export function startDirectTicketRun(
  project: string,
  ticketId: string,
  executionMode: DirectTicketExecutionMode,
  signal?: AbortSignal,
): Promise<DirectTicketResult> {
  return sendJson<DirectTicketResult>(
    "POST",
    `/api/direct-tickets/${encodeURIComponent(project)}/${encodeURIComponent(ticketId)}/run`,
    { executionMode },
    signal,
  );
}
