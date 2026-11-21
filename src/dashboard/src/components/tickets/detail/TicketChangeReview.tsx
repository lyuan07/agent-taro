"use client";

import { useEffect, useState } from "react";
import { useLacksPermission } from "@/hooks/useLacksPermission";
import {
  approveTicketChange, fetchTicketChangeReview, postTicketReviewFeedback,
} from "@/lib/ticketsApi";
import type { TicketChangeReview as Review, TicketDetail } from "@/types/tickets";
import { RUNS_CONTROL } from "./RetryUnchanged";

type Notice = { tone: "ok" | "bad"; text: string } | null;

export function TicketChangeReview({ detail }: { detail: TicketDetail }) {
  const { project, ticketId, bucket } = detail.summary;
  const lacks = useLacksPermission(RUNS_CONTROL, project);
  const [review, setReview] = useState<Review | null>(null);
  const [feedback, setFeedback] = useState("");
  const [busy, setBusy] = useState<"feedback" | "approve" | null>(null);
  const [notice, setNotice] = useState<Notice>(null);
  const mayHaveReview = bucket === "waiting_on_review"
    || detail.summary.pullRequests?.some((pullRequest) => pullRequest.state === "open") === true;

  useEffect(() => {
    if (!mayHaveReview) return;
    const controller = new AbortController();
    void fetchTicketChangeReview(project, ticketId, controller.signal)
      .then(setReview)
      .catch(() => undefined);
    return () => controller.abort();
  }, [mayHaveReview, project, ticketId]);

  if (!mayHaveReview || !review || review.pullRequests.length === 0) return null;

  const requestRevision = async () => {
    setBusy("feedback");
    setNotice(null);
    try {
      const action = await postTicketReviewFeedback(project, ticketId, feedback);
      setNotice({ tone: action.success ? "ok" : "bad", text: action.message });
      if (action.success) setFeedback("");
    } catch (thrown) {
      setNotice({ tone: "bad", text: thrown instanceof Error ? thrown.message : String(thrown) });
    } finally {
      setBusy(null);
    }
  };

  const approve = async () => {
    const action = review.publishOnApproval ? "merge the pull request and publish the site" : "merge the pull request";
    if (!window.confirm(`Approve this change and ${action}?`)) return;
    setBusy("approve");
    setNotice(null);
    try {
      const answer = await approveTicketChange(project, ticketId);
      setNotice({ tone: answer.success ? "ok" : "bad", text: answer.message });
      if (answer.success) setReview({ ...review, approvable: false, pullRequests: [] });
    } catch (thrown) {
      setNotice({ tone: "bad", text: thrown instanceof Error ? thrown.message : String(thrown) });
    } finally {
      setBusy(null);
    }
  };

  return (
    <section className="change-review" data-testid="ticket-change-review">
      <div className="change-review-head">
        <div>
          <div className="k">Review proposed change</div>
          <h2>Before and after</h2>
          <p>Attempt {review.attempt} on <span className="mono">{review.branch}</span>. The live project stays unchanged until you approve.</p>
        </div>
        <div className="change-review-prs">
          {review.pullRequests.map((pullRequest) => (
            <a key={pullRequest.url} href={pullRequest.url} target="_blank" rel="noreferrer">
              {pullRequest.repo} #{pullRequest.number}
            </a>
          ))}
        </div>
      </div>

      {review.available && review.beforeHtml && review.afterHtml ? (
        <div className="change-review-previews">
          <Preview title="Before · current site" html={review.beforeHtml} />
          <Preview title="After · proposed change" html={review.afterHtml} />
        </div>
      ) : (
        <p className="change-review-note">{review.reason}</p>
      )}

      {!lacks && (
        <div className="change-review-actions">
          <label>
            <span>Request another change</span>
            <textarea value={feedback} onChange={(event) => setFeedback(event.target.value)}
              placeholder="Describe what should change in the next revision…" maxLength={4000} />
          </label>
          <div className="change-review-buttons">
            <button type="button" className="btn" disabled={!feedback.trim() || busy !== null}
              onClick={() => void requestRevision()}>
              {busy === "feedback" ? "Requesting…" : "Create revised preview"}
            </button>
            <button type="button" className="btn primary" disabled={!review.approvable || busy !== null}
              onClick={() => void approve()}>
              {busy === "approve" ? "Approving…" : review.publishOnApproval ? "Approve, merge & publish" : "Approve & merge"}
            </button>
          </div>
        </div>
      )}
      {notice && <p className={`change-review-result ${notice.tone}`} role="status">{notice.text}</p>}
    </section>
  );
}

function Preview({ title, html }: { title: string; html: string }) {
  return (
    <figure>
      <figcaption>{title}</figcaption>
      <iframe title={title} srcDoc={html} sandbox="" />
    </figure>
  );
}
