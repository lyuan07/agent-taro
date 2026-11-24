import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { NewTicketForm } from "../NewTicketForm";

const push = vi.fn();
const fetchProjects = vi.fn();
const createTicket = vi.fn();
const retryTicket = vi.fn();
const uploadImage = vi.fn();
const uploadReferences = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
vi.mock("@/lib/directTicketsApi", () => ({
  fetchDirectTicketProjects: (...args: unknown[]) => fetchProjects(...args),
  createAndRunTicket: (...args: unknown[]) => createTicket(...args),
  startDirectTicketRun: (...args: unknown[]) => retryTicket(...args),
}));
vi.mock("@/lib/specDialogApi", () => ({
  uploadSpecDialogImage: (...args: unknown[]) => uploadImage(...args),
  uploadSpecDialogReferences: (...args: unknown[]) => uploadReferences(...args),
  deleteSpecDialogImage: vi.fn().mockResolvedValue(undefined),
  deleteSpecDialogReference: vi.fn().mockResolvedValue(undefined),
}));

beforeEach(() => {
  push.mockReset();
  createTicket.mockReset();
  retryTicket.mockReset();
  fetchProjects.mockReset().mockResolvedValue([
    { name: "agent-taro", repos: ["agent-taro"] },
    { name: "test-website", repos: ["test-website"] },
  ]);
  uploadImage.mockReset().mockResolvedValue({ id: 17, mediaType: "image/png", at: "2026-11-20", bytes: 4 });
  uploadReferences.mockReset().mockResolvedValue({ setId: "set-1", name: "notes.txt", files: 1, bytes: 4, at: "2026-11-20", leftOut: [], leftOutCount: 0, credentialFiles: [] });
  const stored = new Map<string, string>();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (key: string) => stored.get(key) ?? null,
      setItem: (key: string, value: string) => void stored.set(key, value),
      removeItem: (key: string) => void stored.delete(key),
      clear: () => stored.clear(),
      key: (index: number) => [...stored.keys()][index] ?? null,
      get length() { return stored.size; },
    },
  });
  Object.defineProperty(URL, "createObjectURL", { configurable: true, value: vi.fn(() => "blob:preview") });
  Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: vi.fn() });
});

async function chooseProject(name: string) {
  fireEvent.click(await screen.findByRole("button", { name: "Change" }));
  fireEvent.click(screen.getByRole("button", { name: new RegExp(name, "i") }));
}

describe("NewTicketForm", () => {
  it("opens the newly created ticket after starting its run", async () => {
    createTicket.mockResolvedValue({
      project: "test-website", ticketId: "42", title: "Make it pink",
      ticketUrl: "https://github.test/issues/42", runId: "r-42", state: "running", note: null,
      executionMode: "fast",
    });
    render(<NewTicketForm />);

    await chooseProject("test-website");
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Make it pink" } });
    fireEvent.change(screen.getByLabelText("Details"), { target: { value: "Use a blush background." } });
    fireEvent.click(screen.getByRole("button", { name: "Create & run" }));

    await waitFor(() => expect(createTicket).toHaveBeenCalledWith(
      "test-website", "Make it pink", "Use a blush background.", "fast", undefined,
    ));
    expect(push).toHaveBeenCalledWith("/tickets/test-website/42");
  });

  it("keeps a created ticket visible and retries when its run could not start", async () => {
    createTicket.mockResolvedValue({
      project: "test-website", ticketId: "1", title: "Make it pink",
      ticketUrl: "https://github.test/issues/1", runId: null, state: "created", note: "HTTP 400",
      executionMode: "fast",
    });
    retryTicket.mockResolvedValue({
      project: "test-website", ticketId: "1", title: "", ticketUrl: null,
      runId: "r-1", state: "running", note: null, executionMode: "fast",
    });
    render(<NewTicketForm />);

    await chooseProject("test-website");
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Make it pink" } });
    fireEvent.click(screen.getByRole("button", { name: "Create & run" }));

    expect(await screen.findByText("Ticket #1 was created, but its coding run did not start.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Open GitHub issue" })).toHaveAttribute("href", "https://github.test/issues/1");
    expect(push).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await waitFor(() => expect(retryTicket).toHaveBeenCalledWith("test-website", "1", "fast"));
    expect(push).toHaveBeenCalledWith("/tickets/test-website/1");
  });

  it("lets the operator choose the full Big edit pipeline", async () => {
    createTicket.mockResolvedValue({
      project: "agent-taro", ticketId: "7", title: "Change the architecture",
      ticketUrl: "https://github.test/issues/7", runId: "r-7", state: "running", note: null,
      executionMode: "big",
    });
    render(<NewTicketForm />);

    await screen.findByTestId("selected-project");
    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Change the architecture" } });
    fireEvent.click(screen.getByRole("radio", { name: /Big edit/i }));
    fireEvent.click(screen.getByRole("button", { name: "Create & run" }));

    await waitFor(() => expect(createTicket).toHaveBeenCalledWith(
      "agent-taro", "Change the architecture", "", "big", undefined,
    ));
  });

  it("searches projects and carries pasted screenshots into the ticket run", async () => {
    createTicket.mockResolvedValue({
      project: "test-website", ticketId: "9", title: "Match screenshot",
      ticketUrl: null, runId: "r-9", state: "running", note: null, executionMode: "fast",
    });
    render(<NewTicketForm />);

    fireEvent.click(await screen.findByRole("button", { name: "Change" }));
    fireEvent.change(screen.getByLabelText("Find a project"), { target: { value: "test" } });
    expect(screen.queryByRole("button", { name: /agent-taro/i })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: /test-website/i }));

    const image = new File(["shot"], "screen.png", { type: "image/png" });
    fireEvent.paste(screen.getByLabelText("Details"), { clipboardData: { files: [image] } });
    expect(await screen.findByText("screen.png")).toBeInTheDocument();
    await waitFor(() => expect(uploadImage).toHaveBeenCalled());

    fireEvent.change(screen.getByLabelText("Title"), { target: { value: "Match screenshot" } });
    fireEvent.click(screen.getByRole("button", { name: "Create & run" }));
    await waitFor(() => expect(createTicket).toHaveBeenCalledWith(
      "test-website", "Match screenshot", "", "fast", expect.stringMatching(/^ticket-/),
    ));
  });
});
