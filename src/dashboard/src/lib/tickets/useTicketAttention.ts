"use client";

import { useEffect, useMemo, useState } from "react";
import type { TicketListView } from "@/types/tickets";
import {
  ATTENTION_BUCKETS,
  ATTENTION_TONE,
  attentionSnapshot,
  hasUnseenAttention,
  readSeenAttention,
  writeSeenAttention,
  type AttentionBucket,
  type AttentionTone,
  type SeenAttention,
} from "./ticketAttention";

type Counts = Readonly<Record<AttentionBucket, number>>;

export function useTicketAttention(
  list: TicketListView | null,
  counts: Counts,
  openBucket: AttentionBucket | null,
): Readonly<Partial<Record<AttentionBucket, AttentionTone>>> {
  const [seen, setSeen] = useState<SeenAttention>({});
  const [storageReady, setStorageReady] = useState(false);

  const snapshots = useMemo(() => {
    if (!list) return null;
    return Object.fromEntries(
      ATTENTION_BUCKETS.map((bucket) => [bucket, attentionSnapshot(list, bucket, counts[bucket])]),
    ) as Record<AttentionBucket, ReturnType<typeof attentionSnapshot>>;
  }, [list, counts]);

  useEffect(() => {
    setSeen(readSeenAttention(window.localStorage));
    setStorageReady(true);
  }, []);

  useEffect(() => {
    if (!storageReady || !snapshots || !openBucket) return;
    const snapshot = snapshots[openBucket];
    setSeen((current) => {
      if (sameSnapshot(current[openBucket], snapshot)) return current;
      const next = { ...current, [openBucket]: snapshot };
      writeSeenAttention(window.localStorage, next);
      return next;
    });
  }, [openBucket, snapshots, storageReady]);

  return useMemo(() => {
    if (!storageReady || !snapshots) return {};
    return Object.fromEntries(
      ATTENTION_BUCKETS.flatMap((bucket) =>
        hasUnseenAttention(snapshots[bucket], seen[bucket]) ? [[bucket, ATTENTION_TONE[bucket]]] : [],
      ),
    );
  }, [seen, snapshots, storageReady]);
}

function sameSnapshot(left: { count: number; keys: string[] } | undefined, right: { count: number; keys: string[] }): boolean {
  return Boolean(left && left.count === right.count && left.keys.length === right.keys.length
    && left.keys.every((key, index) => key === right.keys[index]));
}
