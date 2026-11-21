import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { TicketChangeReview as Review, TicketDetail } from "@/types/tickets";

const api = vi.hoisted(() => ({
  read: vi.fn(),
  feedback: vi.fn(),
  approve: vi.fn(),
}));

vi.mock("@/hooks/useLacksPermission", () => ({ useLacksPermission: () => false }));
vi.mock("@/lib/ticketsApi", () => ({
  fetchTicketChangeReview: api.read,
  postTicketReviewFeedback: api.feedback,
  approveTicketChange: api.approve,
}));

const { TicketChangeReview } = await import("../TicketChangeReview");

const detail = {
  summary: {
    project: "test-website",
    ticketId: "5",
    bucket: "waiting_on_review",
    pullRequests: [{ state: "open" }],
  },
} as TicketDetail;

const review: Review = {
  available: true,
  reason: null,
  branch: "agent-taro/5",
  attempt: 1,
  runId: "run-1",
  beforeHtml: "<html><body>Before</body></html>",
  afterHtml: "<html><body>After</body></html>",
  pullRequests: [{
    number: "6", url: "https://github.com/lyuan07/test-website/pull/6", repo: "test-website",
    state: "open", decision: "none", by: null, lastActivityAt: null, stateAt: null, note: null,
  }],
  approvable: true,
  publishOnApproval: true,
};

beforeEach(() => {
  api.read.mockReset().mockResolvedValue(review);
  api.feedback.mockReset().mockResolvedValue({ success: true, message: "Revision requested.", merged: false, published: false });
  api.approve.mockReset().mockResolvedValue({ success: true, message: "Published.", merged: true, published: true });
});

describe("TicketChangeReview", () => {
  it("shows the current and proposed previews in sandboxed frames", async () => {
    render(<TicketChangeReview detail={detail} />);

    const panel = await screen.findByTestId("ticket-change-review");
    expect(panel).toHaveTextContent("Before and after");
    const frames = within(panel).getAllByTitle(/site|change/);
    expect(frames).toHaveLength(2);
    expect(frames[0]).toHaveAttribute("sandbox", "");
    expect(frames[1]).toHaveAttribute("sandbox", "");
    expect(screen.getByRole("button", { name: "Approve, merge & publish" })).toBeEnabled();
  });

  it("sends feedback as a new revision request", async () => {
    render(<TicketChangeReview detail={detail} />);
    const field = await screen.findByPlaceholderText("Describe what should change in the next revision…");

    fireEvent.change(field, { target: { value: "Make the pink softer." } });
    fireEvent.click(screen.getByRole("button", { name: "Create revised preview" }));

    await waitFor(() => expect(api.feedback).toHaveBeenCalledWith("test-website", "5", "Make the pink softer."));
    expect(await screen.findByRole("status")).toHaveTextContent("Revision requested.");
  });

  it("asks for confirmation before approving and publishing", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(true);
    render(<TicketChangeReview detail={detail} />);

    fireEvent.click(await screen.findByRole("button", { name: "Approve, merge & publish" }));

    expect(confirm).toHaveBeenCalledWith("Approve this change and merge the pull request and publish the site?");
    await waitFor(() => expect(api.approve).toHaveBeenCalledWith("test-website", "5"));
    confirm.mockRestore();
  });
});
