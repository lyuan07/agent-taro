"use client";

import { FormEvent, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import {
  createAndRunTicket,
  fetchDirectTicketProjects,
  type DirectTicketProject,
} from "@/lib/directTicketsApi";

export function NewTicketForm() {
  const router = useRouter();
  const [projects, setProjects] = useState<DirectTicketProject[]>([]);
  const [project, setProject] = useState("");
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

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
    try {
      const result = await createAndRunTicket(project, title.trim(), description.trim());
      router.push(`/tickets/${encodeURIComponent(result.project)}/${encodeURIComponent(result.ticketId)}`);
    } catch (caught) {
      setError(messageOf(caught));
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

      {error && <p role="alert" className="mt-4 rounded-lg bg-rose-50 p-3 text-sm text-rose-700">{error}</p>}

      <div className="mt-6 flex flex-col gap-3 border-t border-stone-200 pt-5 sm:flex-row sm:items-center sm:justify-between">
        <p className="text-xs text-stone-500">This skips Work it out, creates the tracker ticket, and starts the coding run immediately.</p>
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

function messageOf(caught: unknown): string {
  return caught instanceof Error ? caught.message : String(caught);
}
