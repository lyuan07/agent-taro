"use client";

import { FormEvent, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import {
  createAndRunTicket,
  fetchDirectTicketProjects,
  startDirectTicketRun,
  type DirectTicketProject,
  type DirectTicketExecutionMode,
  type DirectTicketResult,
} from "@/lib/directTicketsApi";

export function NewTicketForm() {
  const router = useRouter();
  const [projects, setProjects] = useState<DirectTicketProject[]>([]);
  const [project, setProject] = useState("");
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [executionMode, setExecutionMode] = useState<DirectTicketExecutionMode>("fast");
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [created, setCreated] = useState<DirectTicketResult | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    fetchDirectTicketProjects(controller.signal)
      .then((found) => {
        setProjects(found);
        setProject((held) => held || found[0]?.name || "");
      })
      .catch((caught: unknown) => {
        if (!controller.signal.aborted) setError(messageOf(caught));
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, []);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!project || !title.trim() || submitting) return;
    setSubmitting(true);
    setError(null);
    setCreated(null);
    try {
      const result = await createAndRunTicket(project, title.trim(), description.trim(), executionMode);
      if (result.runId) {
        router.push(`/jobs/${encodeURIComponent(result.runId)}`);
        return;
      }
      setCreated(result);
      setSubmitting(false);
    } catch (caught) {
      setError(messageOf(caught));
      setSubmitting(false);
    }
  }

  async function retryRun() {
    if (!created || submitting) return;
    setSubmitting(true);
    setError(null);
    try {
      const result = await startDirectTicketRun(created.project, created.ticketId, created.executionMode);
      if (result.runId) {
        router.push(`/jobs/${encodeURIComponent(result.runId)}`);
        return;
      }
      setCreated({ ...created, state: result.state, note: result.note });
    } catch (caught) {
      setError(messageOf(caught));
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <form onSubmit={submit} className="mx-auto max-w-3xl rounded-xl border border-stone-200 bg-white p-6 shadow-sm" data-testid="new-ticket-form">
      <div className="mb-6">
        <h2 className="text-lg font-semibold text-stone-900">Choose a project</h2>
        <p className="mt-1 text-sm text-stone-500">The ticket and its coding run stay inside this project.</p>
        <div className="mt-3 grid gap-2 sm:grid-cols-2">
          {projects.map((item) => {
            const selected = item.name === project;
            return (
              <button
                key={item.name}
                type="button"
                onClick={() => setProject(item.name)}
                aria-pressed={selected}
                className={`rounded-lg border p-3 text-left transition ${selected ? "border-emerald-500 bg-emerald-50" : "border-stone-200 hover:border-stone-400"}`}
              >
                <span className="block font-semibold text-stone-900">{item.name}</span>
                <span className="mt-1 block text-xs text-stone-500">{item.repos.join(", ") || "No repository configured"}</span>
              </button>
            );
          })}
        </div>
        {!loading && projects.length === 0 && !error && (
          <p className="mt-3 rounded-lg bg-amber-50 p-3 text-sm text-amber-800">No project is available for direct runs.</p>
        )}
      </div>

      <label htmlFor="ticket-title" className="block text-sm font-semibold text-stone-800">Ticket title</label>
      <input
        id="ticket-title"
        value={title}
        onChange={(event) => setTitle(event.target.value)}
        maxLength={200}
        required
        autoFocus
        placeholder="Example: Make the website pink"
        className="mt-2 w-full rounded-lg border border-stone-300 px-3 py-2.5 text-stone-900 outline-none focus:border-emerald-500 focus:ring-2 focus:ring-emerald-100"
      />

      <label htmlFor="ticket-description" className="mt-5 block text-sm font-semibold text-stone-800">What should change?</label>
      <textarea
        id="ticket-description"
        value={description}
        onChange={(event) => setDescription(event.target.value)}
        maxLength={8000}
        rows={8}
        placeholder="Add the details, constraints, and acceptance criteria you already know."
        className="mt-2 w-full resize-y rounded-lg border border-stone-300 px-3 py-2.5 text-stone-900 outline-none focus:border-emerald-500 focus:ring-2 focus:ring-emerald-100"
      />

      <fieldset className="mt-5">
        <legend className="text-sm font-semibold text-stone-800">How should Agent Taro handle it?</legend>
        <div className="mt-2 grid gap-2 sm:grid-cols-2">
          <ExecutionModeOption
            mode="fast"
            selected={executionMode === "fast"}
            onSelect={setExecutionMode}
            title="Fast edit"
            description="Small, low-impact change. One implementation pass, tests, then your review."
            detail="Skips specification and critic rounds."
          />
          <ExecutionModeOption
            mode="big"
            selected={executionMode === "big"}
            onSelect={setExecutionMode}
            title="Big edit"
            description="Ambiguous, high-impact, architectural, or broad change."
            detail="Uses the full specification and independent review pipeline."
          />
        </div>
      </fieldset>

      {error && <p role="alert" className="mt-4 rounded-lg bg-rose-50 p-3 text-sm text-rose-700">{error}</p>}

      {created && !created.runId && (
        <div role="status" className="mt-4 rounded-lg border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900">
          <p className="font-semibold">Ticket #{created.ticketId} was created, but its coding run did not start.</p>
          {created.note && <p className="mt-1">{created.note}</p>}
          <div className="mt-3 flex flex-wrap items-center gap-3">
            <button
              type="button"
              onClick={retryRun}
              disabled={submitting}
              className="rounded-lg bg-amber-900 px-3 py-2 font-semibold text-white disabled:opacity-50"
            >
              {submitting ? "Trying again…" : "Try starting this ticket again"}
            </button>
            {created.ticketUrl && <a href={created.ticketUrl} target="_blank" rel="noreferrer" className="font-semibold underline">Open GitHub issue</a>}
          </div>
        </div>
      )}

      <div className="mt-6 flex flex-col gap-3 border-t border-stone-200 pt-5 sm:flex-row sm:items-center sm:justify-between">
        <p className="text-xs text-stone-500">
          This skips Work it out, creates the tracker ticket, and starts the selected coding path immediately.
        </p>
        <button
          type="submit"
          disabled={loading || submitting || !project || !title.trim()}
          className="rounded-lg bg-emerald-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-50"
        >
          {submitting ? "Creating and starting…" : "Create ticket & run"}
        </button>
      </div>
    </form>
  );
}

function ExecutionModeOption(props: {
  mode: DirectTicketExecutionMode;
  selected: boolean;
  onSelect: (mode: DirectTicketExecutionMode) => void;
  title: string;
  description: string;
  detail: string;
}) {
  return (
    <label className={`cursor-pointer rounded-lg border p-3 transition ${props.selected ? "border-emerald-500 bg-emerald-50" : "border-stone-200 hover:border-stone-400"}`}>
      <span className="flex items-center gap-2">
        <input
          type="radio"
          name="execution-mode"
          value={props.mode}
          checked={props.selected}
          onChange={() => props.onSelect(props.mode)}
          className="accent-emerald-600"
        />
        <span className="font-semibold text-stone-900">{props.title}</span>
        {props.mode === "fast" && (
          <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-emerald-700">Default</span>
        )}
      </span>
      <span className="mt-2 block text-sm text-stone-600">{props.description}</span>
      <span className="mt-1 block text-xs text-stone-500">{props.detail}</span>
    </label>
  );
}

function messageOf(caught: unknown): string {
  return caught instanceof Error ? caught.message : String(caught);
}
