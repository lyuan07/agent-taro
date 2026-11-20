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
        selectedProject="test-website"
        onProjectSelected={onProjectSelected}
      />,
    );

    const selected = screen.getByRole("button", { name: "Select test-website project" });
    const other = screen.getByRole("button", { name: "Select wasatch-map project" });
    expect(selected).toHaveAttribute("aria-pressed", "true");
    expect(other).toHaveAttribute("aria-pressed", "false");

    fireEvent.click(selected);
    fireEvent.keyDown(other, {
      key: "Enter",
    });

    expect(onProjectSelected).toHaveBeenNthCalledWith(1, "test-website");
    expect(onProjectSelected).toHaveBeenNthCalledWith(2, "wasatch-map");
    expect(screen.getByText("Select a project below. The active project is highlighted."))
      .toBeInTheDocument();
    expect(screen.queryByText("Choose this project →")).not.toBeInTheDocument();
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

    expect(screen.queryByRole("button", { name: /Select .* project/ })).not.toBeInTheDocument();
    expect(screen.getByTestId("dialog-scope-project-test-website")).not.toHaveAttribute("tabindex");
  });
});
