import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { TicketChangeReview as Review, TicketDetail } from "@/types/tickets";

const api = vi.hoisted(() => ({
  read: vi.fn(),
  feedback: vi.fn(),
  restore: vi.fn(),
  approve: vi.fn(),
}));

vi.mock("@/hooks/useLacksPermission", () => ({ useLacksPermission: () => false }));
vi.mock("@/lib/ticketsApi", () => ({
  fetchTicketChangeReview: api.read,
  postTicketReviewFeedback: api.feedback,
  restoreTicketReviewVersion: api.restore,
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
  buildState: "ready",
  buildMessage: null,
  initialRequest: "Make the website pink.",
  requests: [],
  versions: [
    {
      repo: "test-website", commitSha: "abcdef1234567890", message: "Initial version",
      at: "2026-11-20T09:00:00Z", author: "agent-taro", current: false,
    },
    {
      repo: "test-website", commitSha: "1234567890abcdef", message: "Make the website pink",
      at: "2026-11-20T10:00:00Z", author: "agent-taro", current: true,
    },
  ],
};

beforeEach(() => {
  api.read.mockReset().mockResolvedValue(review);
  api.feedback.mockReset().mockResolvedValue({ success: true, message: "Revision requested.", merged: false, published: false });
  api.restore.mockReset().mockResolvedValue({ success: true, message: "Version restored.", merged: false, published: false });
  api.approve.mockReset().mockResolvedValue({ success: true, message: "Published.", merged: true, published: true });
});

describe("TicketChangeReview", () => {
  it("shows the current and proposed previews in sandboxed frames", async () => {
    render(<TicketChangeReview detail={detail} />);

    const panel = await screen.findByTestId("ticket-change-review");
    expect(panel).toHaveTextContent("Before and after");
    expect(panel).not.toHaveTextContent("Attempt 1");
    expect(panel).toHaveTextContent("Make the website pink.");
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
    expect((await screen.findAllByRole("status")).some((status) => status.textContent?.includes("Revision queued"))).toBe(true);
  });

  it("shows a live build state without an attempt number", async () => {
    api.read.mockResolvedValue({ ...review, buildState: "building", approvable: false });
    render(<TicketChangeReview detail={detail} />);

    expect(await screen.findByText("Building attempt")).toBeInTheDocument();
    expect(screen.queryByText(/Building attempt \d/)).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Approve, merge & publish" })).toBeDisabled();
  });

  it("restores an earlier version without rewriting history", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(true);
    render(<TicketChangeReview detail={detail} />);

    fireEvent.click(await screen.findByRole("button", { name: "Restore this version" }));

    await waitFor(() => expect(api.restore).toHaveBeenCalledWith(
      "test-website", "5", "test-website", "abcdef1234567890",
    ));
    expect(confirm).toHaveBeenCalledWith("Restore this version on the ticket branch? The history will be preserved.");
    confirm.mockRestore();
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
