"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { refusalIn, type ApiRefusal } from "@/lib/apiResponse";
import { fetchTickets } from "@/lib/ticketsApi";
import { SERVER_BUCKET, type TicketBucket, type TicketListView, type TicketSummary } from "@/types/tickets";
import { useTicketList } from "./TicketListProvider";

// 2026-10-13-9a59p: a bucket view reads its own pages — the shared first page holds every bucket,
// so a section filtered from it would show fewer rows than its count. The first page is reread
// whenever the shared list lands (the shared store already coalesced the nudges); pages loaded
// past it are kept and paged on with the server's cursor. 2026-11-12-aedda: the unfiltered list pages
// too — its first page is the shared one, so only the pages past it are read here.

export interface TicketBucketPage {
  first: TicketListView | null;
  rows: TicketSummary[];
  hasMore: boolean;
  loadingMore: boolean;
  refusal: ApiRefusal | null;
  failed: boolean;
  loadMore: () => void;
}

export function useTicketBucketPage(bucket: TicketBucket | null): TicketBucketPage {
  const { version, list: shared, applyWorkingCounts } = useTicketList();
  const [own, setOwn] = useState<{ bucket: TicketBucket; page: TicketListView } | null>(null);
  const [older, setOlder] = useState<{ rows: TicketSummary[]; next: string | null } | null>(null);
  const [loadingMore, setLoadingMore] = useState(false);
  const [failed, setFailed] = useState(false);
  const [refusal, setRefusal] = useState<ApiRefusal | null>(null);

  useEffect(() => {
    setOwn(null);
    setOlder(null);
    setRefusal(null);
    setFailed(false);
  }, [bucket]);

  useEffect(() => {
    if (bucket === null) return;
    const ctrl = new AbortController();
    fetchTickets({ bucket: SERVER_BUCKET[bucket] }, ctrl.signal)
      .then((page) => {
        if (ctrl.signal.aborted) return;
        setOwn({ bucket, page });
        setRefusal(null);
        setFailed(false);
        if (bucket === "working") applyWorkingCounts(version, page.counts);
      })
      .catch((thrown: unknown) => {
        if (ctrl.signal.aborted) return;
        const refusal = refusalIn(thrown);
        setRefusal(refusal);
        setFailed(refusal === null);
      });
    return () => ctrl.abort();
  }, [bucket, version, applyWorkingCounts]);

  const first = bucket === null ? shared : own?.bucket === bucket ? own.page : null;
  const firstCursor = first?.nextCursor ?? null;
  const next = firstCursor === null ? null : older ? older.next : firstCursor;
  const loadMore = useCallback(() => {
    if (next === null || loadingMore) return;
    setLoadingMore(true);
    fetchTickets(bucket === null ? { cursor: next } : { bucket: SERVER_BUCKET[bucket], cursor: next })
      .then((page) => setOlder((prev) => ({ rows: [...(prev?.rows ?? []), ...page.tickets], next: page.nextCursor })))
      .catch(() => setOlder((prev) => ({ rows: prev?.rows ?? [], next: null })))
      .finally(() => setLoadingMore(false));
  }, [bucket, next, loadingMore]);

  const rows = useMemo(() => unique([...(first?.tickets ?? []), ...(firstCursor ? older?.rows ?? [] : [])]),
    [first, firstCursor, older]);
  return { first, rows, hasMore: next !== null, loadingMore, refusal, failed, loadMore };
}

function unique(rows: TicketSummary[]): TicketSummary[] {
  const seen = new Set<string>();
  return rows.filter((row) => {
    const key = `${row.project}\u0000${row.ticketId}`;
    if (seen.has(key)) return false;
    seen.add(key);
    return true;
  });
}
