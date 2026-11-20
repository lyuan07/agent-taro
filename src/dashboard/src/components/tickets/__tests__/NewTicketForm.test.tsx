import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { NewTicketForm } from "../NewTicketForm";

const push = vi.fn();
const fetchProjects = vi.fn();
const createTicket = vi.fn();
const retryTicket = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
vi.mock("@/lib/directTicketsApi", () => ({
  fetchDirectTicketProjects: (...args: unknown[]) => fetchProjects(...args),
  createAndRunTicket: (...args: unknown[]) => createTicket(...args),
  startDirectTicketRun: (...args: unknown[]) => retryTicket(...args),
}));

beforeEach(() => {
  push.mockReset();
  createTicket.mockReset();
  retryTicket.mockReset();
  fetchProjects.mockReset().mockResolvedValue([
    { name: "agent-taro", repos: ["agent-taro"] },
    { name: "test-website", repos: ["test-website"] },
  ]);
});

describe("NewTicketForm", () => {
  it("lets known work choose a project and start without a design conversation", async () => {
    createTicket.mockResolvedValue({
      project: "test-website", ticketId: "42", title: "Make it pink",
      ticketUrl: "https://github.test/issues/42", runId: "r-42", state: "running", note: null,
      executionMode: "fast",
    });
    render(<NewTicketForm />);

    await screen.findByRole("button", { name: /test-website/i });
    fireEvent.click(screen.getByRole("button", { name: /test-website/i }));
    fireEvent.change(screen.getByLabelText("Ticket title"), { target: { value: "Make it pink" } });
    fireEvent.change(screen.getByLabelText("What should change?"), { target: { value: "Use a blush background." } });
    fireEvent.click(screen.getByRole("button", { name: "Create ticket & run" }));

    await waitFor(() => expect(createTicket).toHaveBeenCalledWith(
      "test-website", "Make it pink", "Use a blush background.", "fast",
    ));
    expect(push).toHaveBeenCalledWith("/jobs/r-42");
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

    await screen.findByRole("button", { name: /test-website/i });
    fireEvent.click(screen.getByRole("button", { name: /test-website/i }));
    fireEvent.change(screen.getByLabelText("Ticket title"), { target: { value: "Make it pink" } });
    fireEvent.click(screen.getByRole("button", { name: "Create ticket & run" }));

    expect(await screen.findByText("Ticket #1 was created, but its coding run did not start.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Open GitHub issue" })).toHaveAttribute("href", "https://github.test/issues/1");
    expect(push).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Try starting this ticket again" }));
    await waitFor(() => expect(retryTicket).toHaveBeenCalledWith("test-website", "1", "fast"));
    expect(push).toHaveBeenCalledWith("/jobs/r-1");
  });

  it("lets the operator choose the full Big edit pipeline", async () => {
    createTicket.mockResolvedValue({
      project: "agent-taro", ticketId: "7", title: "Change the architecture",
      ticketUrl: "https://github.test/issues/7", runId: "r-7", state: "running", note: null,
      executionMode: "big",
    });
    render(<NewTicketForm />);

    await screen.findByRole("button", { name: /agent-taro/i });
    fireEvent.change(screen.getByLabelText("Ticket title"), { target: { value: "Change the architecture" } });
    fireEvent.click(screen.getByRole("radio", { name: /Big edit/i }));
    fireEvent.click(screen.getByRole("button", { name: "Create ticket & run" }));

    await waitFor(() => expect(createTicket).toHaveBeenCalledWith(
      "agent-taro", "Change the architecture", "", "big",
    ));
  });
});
