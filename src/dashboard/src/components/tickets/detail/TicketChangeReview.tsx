"use client";

import { useEffect, useState } from "react";
import { useLacksPermission } from "@/hooks/useLacksPermission";
import {
  approveTicketChange, fetchTicketChangeReview, postTicketReviewFeedback, restoreTicketReviewVersion,
} from "@/lib/ticketsApi";
import type { TicketChangeReview as Review, TicketDetail, TicketReviewVersion } from "@/types/tickets";
import { RUNS_CONTROL } from "./RetryUnchanged";

type Notice = { tone: "ok" | "bad"; text: string } | null;

export function TicketChangeReview({ detail }: { detail: TicketDetail }) {
  const { project, ticketId, bucket } = detail.summary;
  const lacks = useLacksPermission(RUNS_CONTROL, project);
  const [review, setReview] = useState<Review | null>(null);
  const [feedback, setFeedback] = useState("");
  const [busy, setBusy] = useState<"feedback" | "approve" | "restore" | null>(null);
  const [restoring, setRestoring] = useState<string | null>(null);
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

  useEffect(() => {
    if (!mayHaveReview || !review || !["queued", "building"].includes(review.buildState)) return;
    const refresh = window.setInterval(() => {
      void fetchTicketChangeReview(project, ticketId).then(setReview).catch(() => undefined);
    }, 2000);
    return () => window.clearInterval(refresh);
  }, [mayHaveReview, project, ticketId, review]);

  if (!mayHaveReview || !review || review.pullRequests.length === 0) return null;

  const requestRevision = async () => {
    const requested = feedback.trim();
    setBusy("feedback");
    setNotice(null);
    try {
      const action = await postTicketReviewFeedback(project, ticketId, feedback);
      setNotice({ tone: action.success ? "ok" : "bad", text: action.message });
      if (action.success) {
        setFeedback("");
        setReview({
          ...review,
          approvable: false,
          buildState: "queued",
          buildMessage: null,
          requests: [...review.requests, {
            id: `pending-${Date.now()}`, text: requested, author: null,
            at: new Date().toISOString(), state: "queued", message: null,
          }],
        });
      }
    } catch (thrown) {
      setNotice({ tone: "bad", text: thrown instanceof Error ? thrown.message : String(thrown) });
    } finally {
      setBusy(null);
    }
  };

  const restore = async (version: TicketReviewVersion) => {
    if (!window.confirm("Restore this version on the ticket branch? The history will be preserved.")) return;
    setBusy("restore");
    setRestoring(version.commitSha);
    setNotice(null);
    try {
      const action = await restoreTicketReviewVersion(project, ticketId, version.repo, version.commitSha);
      setNotice({ tone: action.success ? "ok" : "bad", text: action.message });
      if (action.success) setReview(await fetchTicketChangeReview(project, ticketId));
    } catch (thrown) {
      setNotice({ tone: "bad", text: thrown instanceof Error ? thrown.message : String(thrown) });
    } finally {
      setRestoring(null);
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
          <p>Working on <span className="mono">{review.branch}</span>. The live project stays unchanged until you approve.</p>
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

      {review.buildState !== "ready" && (
        <div className={`change-review-build ${review.buildState}`} role="status">
          <strong>{review.buildState === "queued" ? "Revision queued" : review.buildState === "building" ? "Building attempt" : "Revision failed"}</strong>
          {review.buildMessage && <span>{review.buildMessage}</span>}
        </div>
      )}

      <div className="change-review-history">
        <div>
          <h3>Conversation</h3>
          <ol>
            {review.initialRequest && <li><span className="change-review-state ready">Ticket</span><p>{review.initialRequest}</p></li>}
            {review.requests.map((request) => (
              <li key={request.id}>
                <span className={`change-review-state ${request.state}`}>{request.state === "building" ? "Building" : request.state}</span>
                <p>{request.text}</p>
                {request.message && <small>{request.message}</small>}
              </li>
            ))}
          </ol>
        </div>
        <div>
          <h3>Versions</h3>
          <ol>
            {review.versions.map((version) => (
              <li key={`${version.repo}-${version.commitSha}`}>
                <div><span className="mono">{version.commitSha.slice(0, 7)}</span> {version.message}</div>
                {version.current ? <span className="change-review-state ready">Current</span> : (
                  <button type="button" className="btn" disabled={busy !== null}
                    onClick={() => void restore(version)}>
                    {restoring === version.commitSha ? "Restoring…" : "Restore this version"}
                  </button>
                )}
              </li>
            ))}
          </ol>
        </div>
      </div>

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
            <button type="button" className="btn primary" disabled={!review.approvable || busy !== null || review.buildState !== "ready"}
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
