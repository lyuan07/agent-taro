import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { NewTicketForm } from "../NewTicketForm";

const push = vi.fn();
const fetchProjects = vi.fn();
const createTicket = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
vi.mock("@/lib/directTicketsApi", () => ({
  fetchDirectTicketProjects: (...args: unknown[]) => fetchProjects(...args),
  createAndRunTicket: (...args: unknown[]) => createTicket(...args),
}));

beforeEach(() => {
  push.mockReset();
  createTicket.mockReset();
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
    });
    render(<NewTicketForm />);

    await screen.findByRole("button", { name: /test-website/i });
    fireEvent.click(screen.getByRole("button", { name: /test-website/i }));
    fireEvent.change(screen.getByLabelText("Ticket title"), { target: { value: "Make it pink" } });
    fireEvent.change(screen.getByLabelText("What should change?"), { target: { value: "Use a blush background." } });
    fireEvent.click(screen.getByRole("button", { name: "Create ticket & run" }));

    await waitFor(() => expect(createTicket).toHaveBeenCalledWith(
      "test-website", "Make it pink", "Use a blush background.",
    ));
    expect(push).toHaveBeenCalledWith("/tickets/test-website/42");
  });
});
