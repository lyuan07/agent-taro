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
}

export function fetchDirectTicketProjects(signal?: AbortSignal): Promise<DirectTicketProject[]> {
  return getJson<DirectTicketProject[]>("/api/direct-tickets/projects", signal);
}

export function createAndRunTicket(
  project: string,
  title: string,
  description: string,
  signal?: AbortSignal,
): Promise<DirectTicketResult> {
  return sendJson<DirectTicketResult>(
    "POST",
    `/api/direct-tickets/${encodeURIComponent(project)}`,
    { title, description },
    signal,
  );
}

export function startDirectTicketRun(
  project: string,
  ticketId: string,
  signal?: AbortSignal,
): Promise<DirectTicketResult> {
  return sendJson<DirectTicketResult>(
    "POST",
    `/api/direct-tickets/${encodeURIComponent(project)}/${encodeURIComponent(ticketId)}/run`,
    {},
    signal,
  );
}
