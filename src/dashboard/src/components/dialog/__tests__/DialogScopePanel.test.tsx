import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { DialogScopePanel } from "../DialogScopePanel";

const PROJECTS = [
  { name: "test-website", repos: ["test-website"], templates: [] },
  { name: "wasatch-map", repos: ["leverage-lab-os"], templates: [] },
];

describe("DialogScopePanel project selection", () => {
  it("lets an unbound conversation select a project by pointer or keyboard", () => {
    const onProjectSelected = vi.fn();
    render(
      <DialogScopePanel
        session={null}
        projects={PROJECTS}
        onProjectSelected={onProjectSelected}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Start a conversation about test-website" }));
    fireEvent.keyDown(screen.getByRole("button", { name: "Start a conversation about wasatch-map" }), {
      key: "Enter",
    });

    expect(onProjectSelected).toHaveBeenNthCalledWith(1, "test-website");
    expect(onProjectSelected).toHaveBeenNthCalledWith(2, "wasatch-map");
    expect(screen.getByText("Choose a project to start a new conversation:")).toBeInTheDocument();
  });

  it("keeps a single project informational", () => {
    const onProjectSelected = vi.fn();
    render(
      <DialogScopePanel
        session={null}
        projects={[PROJECTS[0]]}
        onProjectSelected={onProjectSelected}
      />,
    );

    expect(screen.queryByRole("button", { name: /Start a conversation/ })).not.toBeInTheDocument();
    expect(screen.getByTestId("dialog-scope-project-test-website")).not.toHaveAttribute("tabindex");
  });
});
