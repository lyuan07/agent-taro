import { describe, expect, it } from "vitest";
import { list, ticket } from "@/components/tickets/__tests__/ticketFixtures";
import {
  attentionSnapshot,
  hasUnseenAttention,
  readSeenAttention,
  writeSeenAttention,
  TICKET_ATTENTION_STORAGE_KEY,
} from "../ticketAttention";

describe("ticket attention", () => {
  it("alerts for a new item and clears after the current snapshot is seen", () => {
    const current = attentionSnapshot(
      list([ticket({ ticketId: "1", bucket: "stuck", newestRunId: "r-1", status: "failed" })], { stuck: 1 }),
      "stuck",
      1,
    );
    expect(hasUnseenAttention(current, undefined)).toBe(true);
    expect(hasUnseenAttention(current, current)).toBe(false);
  });

  it("does not re-alert when a seen item disappears, but does for a replacement at the same count", () => {
    const first = attentionSnapshot(
      list([
        ticket({ ticketId: "1", bucket: "waiting_on_review", newestRunId: "r-1" }),
        ticket({ ticketId: "2", bucket: "waiting_on_review", newestRunId: "r-2" }),
      ], { waitingOnReview: 2 }),
      "waiting-on-review",
      2,
    );
    const removal = attentionSnapshot(
      list([ticket({ ticketId: "1", bucket: "waiting_on_review", newestRunId: "r-1" })], { waitingOnReview: 1 }),
      "waiting-on-review",
      1,
    );
    const replacement = attentionSnapshot(
      list([ticket({ ticketId: "3", bucket: "waiting_on_review", newestRunId: "r-3" })], { waitingOnReview: 1 }),
      "waiting-on-review",
      1,
    );
    expect(hasUnseenAttention(removal, first)).toBe(false);
    expect(hasUnseenAttention(replacement, first)).toBe(true);
  });

  it("persists and safely recovers the seen snapshots", () => {
    const values = new Map<string, string>();
    const storage = {
      getItem: (key: string) => values.get(key) ?? null,
      setItem: (key: string, value: string) => void values.set(key, value),
    };
    const seen = { failed: { count: 1, keys: ["shop|1|r-1"] } };
    writeSeenAttention(storage, seen);
    expect(values.has(TICKET_ATTENTION_STORAGE_KEY)).toBe(true);
    expect(readSeenAttention(storage)).toEqual(seen);
    values.set(TICKET_ATTENTION_STORAGE_KEY, "not-json");
    expect(readSeenAttention(storage)).toEqual({});
  });
});
