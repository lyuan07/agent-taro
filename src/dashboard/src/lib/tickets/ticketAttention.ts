import { SERVER_BUCKET, type TicketBucket, type TicketListView, type TicketSummary } from "@/types/tickets";

export const ATTENTION_BUCKETS = ["needs-you", "waiting-on-review", "stuck", "failed"] as const;
export type AttentionBucket = (typeof ATTENTION_BUCKETS)[number];
export type AttentionTone = "warning" | "danger";

export interface AttentionSnapshot {
  count: number;
  keys: string[];
}

export type SeenAttention = Partial<Record<AttentionBucket, AttentionSnapshot>>;

export const TICKET_ATTENTION_STORAGE_KEY = "agent-taro:ticket-attention:v1";

export const ATTENTION_TONE: Readonly<Record<AttentionBucket, AttentionTone>> = {
  "needs-you": "warning",
  "waiting-on-review": "warning",
  stuck: "danger",
  failed: "danger",
};

export function isAttentionBucket(bucket: TicketBucket | "all"): bucket is AttentionBucket {
  return ATTENTION_BUCKETS.includes(bucket as AttentionBucket);
}

export function attentionSnapshot(list: TicketListView, bucket: AttentionBucket, count: number): AttentionSnapshot {
  const serverBucket = SERVER_BUCKET[bucket];
  const keys = list.tickets
    .filter((ticket) => ticket.bucket === serverBucket)
    .map(ticketAttentionKey)
    .sort();
  return { count, keys };
}

export function hasUnseenAttention(current: AttentionSnapshot, seen: AttentionSnapshot | undefined): boolean {
  if (current.count <= 0) return false;
  if (!seen) return true;
  if (current.count > seen.count) return true;
  const seenKeys = new Set(seen.keys);
  return current.keys.some((key) => !seenKeys.has(key));
}

export function readSeenAttention(storage: Pick<Storage, "getItem">): SeenAttention {
  try {
    const raw = storage.getItem(TICKET_ATTENTION_STORAGE_KEY);
    if (!raw) return {};
    const parsed = JSON.parse(raw) as unknown;
    if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) return {};
    const source = parsed as Record<string, unknown>;
    const valid: SeenAttention = {};
    for (const bucket of ATTENTION_BUCKETS) {
      const value = source[bucket];
      if (!value || typeof value !== "object" || Array.isArray(value)) continue;
      const snapshot = value as { count?: unknown; keys?: unknown };
      if (typeof snapshot.count !== "number" || !Array.isArray(snapshot.keys)
        || !snapshot.keys.every((key) => typeof key === "string")) continue;
      valid[bucket] = { count: snapshot.count, keys: snapshot.keys };
    }
    return valid;
  } catch {
    return {};
  }
}

export function writeSeenAttention(storage: Pick<Storage, "setItem">, seen: SeenAttention): void {
  try {
    storage.setItem(TICKET_ATTENTION_STORAGE_KEY, JSON.stringify(seen));
  } catch {
    // Private browsing or a locked-down browser can reject storage. The rail still works;
    // the attention color simply returns on the next page load.
  }
}

function ticketAttentionKey(ticket: TicketSummary): string {
  const pullRequests = (ticket.pullRequests ?? [])
    .map((pr) => [pr.repo, pr.number, pr.state, pr.decision, pr.lastActivityAt ?? ""].join(":"))
    .sort()
    .join(",");
  return [
    ticket.project,
    ticket.ticketId,
    ticket.newestRunId,
    ticket.status,
    ticket.since ?? "",
    ticket.pendingQuestion?.runId ?? "",
    pullRequests,
  ].join("|");
}
