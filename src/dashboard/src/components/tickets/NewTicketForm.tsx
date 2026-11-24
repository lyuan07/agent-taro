"use client";

import {
  type ClipboardEvent,
  type DragEvent,
  type FormEvent,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import { useRouter } from "next/navigation";
import {
  createAndRunTicket,
  fetchDirectTicketProjects,
  startDirectTicketRun,
  type DirectTicketProject,
  type DirectTicketExecutionMode,
  type DirectTicketResult,
} from "@/lib/directTicketsApi";
import {
  deleteSpecDialogImage,
  deleteSpecDialogReference,
  uploadSpecDialogImage,
  uploadSpecDialogReferences,
} from "@/lib/specDialogApi";
import { ticketPath } from "@/lib/tickets/ticketAddress";

type AttachmentState = "uploading" | "ready" | "failed";

interface TicketAttachment {
  key: string;
  name: string;
  bytes: number;
  preview: string | null;
  state: AttachmentState;
  imageId?: number;
  setId?: string;
  error?: string;
}

export function NewTicketForm() {
  const router = useRouter();
  const fileInput = useRef<HTMLInputElement>(null);
  const [projects, setProjects] = useState<DirectTicketProject[]>([]);
  const [project, setProject] = useState("");
  const [pickerOpen, setPickerOpen] = useState(false);
  const [projectSearch, setProjectSearch] = useState("");
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [executionMode, setExecutionMode] = useState<DirectTicketExecutionMode>("fast");
  const [dialogId, setDialogId] = useState(newDialogId);
  const [attachments, setAttachments] = useState<TicketAttachment[]>([]);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [created, setCreated] = useState<DirectTicketResult | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    fetchDirectTicketProjects(controller.signal)
      .then((found) => {
        setProjects(found);
        const remembered = window.localStorage.getItem("agent-taro:last-project");
        const initial = found.some((item) => item.name === remembered) ? remembered! : found[0]?.name || "";
        setProject((held) => held || initial);
        setPickerOpen(!initial);
      })
      .catch((caught: unknown) => {
        if (!controller.signal.aborted) setError(messageOf(caught));
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, []);

  const selectedProject = projects.find((item) => item.name === project) ?? null;
  const visibleProjects = useMemo(() => {
    const query = projectSearch.trim().toLowerCase();
    if (!query) return projects;
    return projects.filter((item) =>
      item.name.toLowerCase().includes(query)
      || item.repos.some((repo) => repo.toLowerCase().includes(query)));
  }, [projectSearch, projects]);
  const hasUploadsInFlight = attachments.some((item) => item.state === "uploading");
  const failedAttachments = attachments.some((item) => item.state === "failed");

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!project || !title.trim() || submitting || hasUploadsInFlight || failedAttachments) return;
    setSubmitting(true);
    setError(null);
    setCreated(null);
    try {
      const result = await createAndRunTicket(
        project,
        title.trim(),
        description.trim(),
        executionMode,
        attachments.length > 0 ? dialogId : undefined,
      );
      if (result.runId) {
        router.push(ticketPath(result.project, result.ticketId));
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
        router.push(ticketPath(result.project, result.ticketId));
        return;
      }
      setCreated({ ...created, state: result.state, note: result.note });
    } catch (caught) {
      setError(messageOf(caught));
    } finally {
      setSubmitting(false);
    }
  }

  function chooseProject(next: string) {
    if (next !== project && attachments.length > 0) clearAttachments();
    setProject(next);
    window.localStorage.setItem("agent-taro:last-project", next);
    setPickerOpen(false);
    setProjectSearch("");
  }

  function clearAttachments() {
    const held = [...attachments];
    setAttachments([]);
    setDialogId(newDialogId());
    for (const item of held) {
      if (item.preview) URL.revokeObjectURL(item.preview);
      if (item.imageId) void deleteSpecDialogImage(dialogId, item.imageId).catch(() => undefined);
      if (item.setId) void deleteSpecDialogReference(dialogId, item.setId).catch(() => undefined);
    }
  }

  async function addFiles(files: File[]) {
    if (!project || files.length === 0) return;
    setError(null);
    for (const file of files) {
      const key = attachmentKey();
      const image = file.type.startsWith("image/");
      const preview = image ? URL.createObjectURL(file) : null;
      setAttachments((held) => [...held, {
        key, name: file.name || "Pasted image", bytes: file.size, preview, state: "uploading",
      }]);
      try {
        if (image) {
          const stored = await uploadSpecDialogImage(dialogId, project, file);
          updateAttachment(key, { state: "ready", imageId: stored.id });
        } else {
          const stored = await uploadSpecDialogReferences(dialogId, project, [file]);
          updateAttachment(key, { state: "ready", setId: stored.setId });
        }
      } catch (caught) {
        updateAttachment(key, { state: "failed", error: messageOf(caught) });
      }
    }
  }

  function updateAttachment(key: string, patch: Partial<TicketAttachment>) {
    setAttachments((held) => held.map((item) => item.key === key ? { ...item, ...patch } : item));
  }

  function removeAttachment(item: TicketAttachment) {
    setAttachments((held) => held.filter((candidate) => candidate.key !== item.key));
    if (item.preview) URL.revokeObjectURL(item.preview);
    if (item.imageId) void deleteSpecDialogImage(dialogId, item.imageId).catch(() => undefined);
    if (item.setId) void deleteSpecDialogReference(dialogId, item.setId).catch(() => undefined);
  }

  function paste(event: ClipboardEvent<HTMLTextAreaElement>) {
    const files = [...event.clipboardData.files];
    if (files.length > 0) void addFiles(files);
  }

  function drop(event: DragEvent<HTMLDivElement>) {
    const files = [...event.dataTransfer.files];
    if (files.length === 0) return;
    event.preventDefault();
    void addFiles(files);
  }

  return (
    <form onSubmit={submit} className="mx-auto box-border w-full min-w-0 max-w-3xl rounded-xl border border-stone-200 bg-white p-4 shadow-sm sm:p-6" data-testid="new-ticket-form">
      <section className="mb-5" aria-labelledby="project-heading">
        <div className="flex items-center justify-between gap-3">
          <div>
            <h2 id="project-heading" className="text-sm font-semibold text-stone-700">Project</h2>
            {selectedProject && !pickerOpen && (
              <div className="mt-1 flex flex-wrap items-center gap-2" data-testid="selected-project">
                <span className="font-semibold text-stone-950">{selectedProject.name}</span>
                {selectedProject.repos.map((repo) => <RepoChip key={repo} repo={repo} />)}
              </div>
            )}
          </div>
          {selectedProject && (
            <button type="button" onClick={() => setPickerOpen((open) => !open)} className="rounded-lg border border-stone-300 px-3 py-2 text-sm font-semibold text-stone-700">
              {pickerOpen ? "Done" : "Change"}
            </button>
          )}
        </div>

        {pickerOpen && (
          <div className="mt-3 rounded-xl border border-stone-200 bg-stone-50 p-3" data-testid="project-picker">
            <label htmlFor="project-search" className="sr-only">Find a project</label>
            <input
              id="project-search"
              value={projectSearch}
              onChange={(event) => setProjectSearch(event.target.value)}
              placeholder="Find a project or repo"
              className="w-full rounded-lg border border-stone-300 bg-white px-3 py-2 text-sm outline-none focus:border-emerald-500 focus:ring-2 focus:ring-emerald-100"
            />
            <div className="mt-2 max-h-56 space-y-1 overflow-y-auto pr-1">
              {visibleProjects.map((item) => {
                const selected = item.name === project;
                return (
                  <button
                    key={item.name}
                    type="button"
                    onClick={() => chooseProject(item.name)}
                    aria-pressed={selected}
                    className={`flex w-full items-center justify-between gap-3 rounded-lg border px-3 py-2.5 text-left ${selected ? "border-emerald-500 bg-emerald-50" : "border-transparent bg-white hover:border-stone-300"}`}
                  >
                    <span className="font-semibold text-stone-900">{item.name}</span>
                    <span className="flex flex-wrap justify-end gap-1">{item.repos.map((repo) => <RepoChip key={repo} repo={repo} />)}</span>
                  </button>
                );
              })}
              {visibleProjects.length === 0 && <p className="p-3 text-sm text-stone-500">No matching project.</p>}
            </div>
          </div>
        )}
        {!loading && projects.length === 0 && !error && (
          <p className="mt-3 rounded-lg bg-amber-50 p-3 text-sm text-amber-800">No project is available.</p>
        )}
      </section>

      <label htmlFor="ticket-title" className="block text-sm font-semibold text-stone-800">Title</label>
      <input
        id="ticket-title"
        value={title}
        onChange={(event) => setTitle(event.target.value)}
        maxLength={200}
        required
        autoFocus
        placeholder="Make the website pink"
        className="mt-2 w-full rounded-lg border border-stone-300 px-3 py-2.5 text-stone-900 outline-none focus:border-emerald-500 focus:ring-2 focus:ring-emerald-100"
      />

      <label htmlFor="ticket-description" className="mt-5 block text-sm font-semibold text-stone-800">Details</label>
      <div className="mt-2 rounded-lg border border-stone-300 focus-within:border-emerald-500 focus-within:ring-2 focus-within:ring-emerald-100" onDrop={drop} onDragOver={(event) => event.preventDefault()}>
        <textarea
          id="ticket-description"
          value={description}
          onChange={(event) => setDescription(event.target.value)}
          onPaste={paste}
          maxLength={8000}
          rows={6}
          placeholder="What should change? Paste screenshots here."
          className="w-full resize-y rounded-t-lg border-0 px-3 py-2.5 text-stone-900 outline-none"
        />
        {attachments.length > 0 && (
          <div className="grid gap-2 border-t border-stone-200 p-3 sm:grid-cols-2" data-testid="ticket-attachments">
            {attachments.map((item) => (
              <div key={item.key} className={`flex min-w-0 items-center gap-2 rounded-lg border p-2 ${item.state === "failed" ? "border-rose-200 bg-rose-50" : "border-stone-200 bg-stone-50"}`}>
                {item.preview ? <img src={item.preview} alt="" className="h-10 w-10 rounded object-cover" /> : <span className="grid h-10 w-10 place-items-center rounded bg-stone-200 text-xs font-bold text-stone-600">FILE</span>}
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-sm font-medium text-stone-800">{item.name}</span>
                  <span className={`block truncate text-xs ${item.state === "failed" ? "text-rose-700" : "text-stone-500"}`}>
                    {item.state === "uploading" ? "Uploading…" : item.state === "failed" ? item.error : fileSize(item.bytes)}
                  </span>
                </span>
                <button type="button" onClick={() => removeAttachment(item)} aria-label={`Remove ${item.name}`} className="rounded p-1 text-stone-500 hover:bg-stone-200">×</button>
              </div>
            ))}
          </div>
        )}
        <div className="flex items-center justify-between border-t border-stone-200 px-3 py-2">
          <button type="button" onClick={() => fileInput.current?.click()} disabled={!project} className="text-sm font-semibold text-stone-700 disabled:opacity-40">＋ Attach</button>
          <span className="hidden text-xs text-stone-400 sm:inline">Paste or drop files</span>
          <input ref={fileInput} type="file" multiple className="sr-only" onChange={(event) => {
            void addFiles([...(event.target.files ?? [])]);
            event.target.value = "";
          }} />
        </div>
      </div>

      <fieldset className="mt-5">
        <legend className="text-sm font-semibold text-stone-800">Edit size</legend>
        <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-2">
          <ExecutionModeOption mode="fast" selected={executionMode === "fast"} onSelect={setExecutionMode} title="Fast edit" description="Quick, low-risk change." />
          <ExecutionModeOption mode="big" selected={executionMode === "big"} onSelect={setExecutionMode} title="Big edit" description="Broad, risky, or unclear." />
        </div>
      </fieldset>

      {error && <p role="alert" className="mt-4 rounded-lg bg-rose-50 p-3 text-sm text-rose-700">{error}</p>}

      {created && !created.runId && (
        <div role="status" className="mt-4 rounded-lg border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900">
          <p className="font-semibold">Ticket #{created.ticketId} was created, but its coding run did not start.</p>
          {created.note && <p className="mt-1">{created.note}</p>}
          <div className="mt-3 flex flex-wrap items-center gap-3">
            <button type="button" onClick={retryRun} disabled={submitting} className="rounded-lg bg-amber-900 px-3 py-2 font-semibold text-white disabled:opacity-50">
              {submitting ? "Trying again…" : "Try again"}
            </button>
            {created.ticketUrl && <a href={created.ticketUrl} target="_blank" rel="noreferrer" className="font-semibold underline">Open GitHub issue</a>}
          </div>
        </div>
      )}

      <div className="mt-6 flex justify-end border-t border-stone-200 pt-5">
        <button
          type="submit"
          disabled={loading || submitting || !project || !title.trim() || hasUploadsInFlight || failedAttachments}
          className="w-full rounded-lg bg-emerald-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-50 sm:w-auto"
        >
          {submitting ? "Starting…" : hasUploadsInFlight ? "Uploading…" : "Create & run"}
        </button>
      </div>
    </form>
  );
}

function RepoChip({ repo }: { repo: string }) {
  return <span className="rounded bg-stone-100 px-2 py-0.5 font-mono text-[11px] text-stone-600">{repo}</span>;
}

function ExecutionModeOption(props: {
  mode: DirectTicketExecutionMode;
  selected: boolean;
  onSelect: (mode: DirectTicketExecutionMode) => void;
  title: string;
  description: string;
}) {
  return (
    <label className={`cursor-pointer rounded-lg border p-3 transition ${props.selected ? "border-emerald-500 bg-emerald-50" : "border-stone-200 hover:border-stone-400"}`}>
      <span className="flex items-center gap-2">
        <input type="radio" name="execution-mode" value={props.mode} checked={props.selected} onChange={() => props.onSelect(props.mode)} className="accent-emerald-600" />
        <span className="font-semibold text-stone-900">{props.title}</span>
      </span>
      <span className="mt-1 block text-xs text-stone-600">{props.description}</span>
    </label>
  );
}

function newDialogId(): string {
  return typeof crypto !== "undefined" && "randomUUID" in crypto
    ? `ticket-${crypto.randomUUID()}`
    : `ticket-${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

function attachmentKey(): string {
  return `${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

function fileSize(bytes: number): string {
  return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

function messageOf(caught: unknown): string {
  return caught instanceof Error ? caught.message : String(caught);
}
