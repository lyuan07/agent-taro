"use client";

import { useState } from "react";
import type { ConfigEntityKind, StudioEntity } from "@/lib/configApi";
import { EntityCard } from "./EntityCard";
import { EntityDrawer } from "./EntityDrawer";
import { ChangesView } from "./ChangesView";
import { RepoInventory } from "./RepoInventory";
import { blankEntity, ENTITY_ICON, ENTITY_LABEL, ENTITY_SINGULAR, ENTITY_SUBTITLE } from "./entities";
import { useCapabilities } from "./useCapabilities";
import { useConfigCatalogContext } from "./ConfigCatalogProvider";
import { refusalIn } from "@/lib/apiResponse";
import { RefusalSurface } from "@/components/shell/RefusalSurface";

// p0345: the Configuration studio — the catalog of the editable entity kinds
// plus the Changes audit view. It loads the whole catalog once (the FK pickers
// need every list), renders the active kind's cards with a New button, and
// drives the create/edit drawer. The section is supplied by the route.
// p0343c (pixel identity): emits the config-studio.html DOM verbatim — the
// .m-head title row with the green "New X" .btn, the dashed .yaml-note thesis
// with the working agentsmith.yml export, the .list of .ecard cards, and the
// mock .empty state.

export type StudioSection = ConfigEntityKind | "changes";

interface DrawerState {
  kind: ConfigEntityKind;
  initial: StudioEntity;
  isNew: boolean;
}

export function ConfigStudio({ section }: { section: StudioSection }) {
  // p0353: the SHARED catalog instance (provided in the shell layout) — reload()
  // here also refreshes the left rail's count badges, not just this pane.
  const { catalog, inheritedSandbox, loading, error, reload } = useConfigCatalogContext();
  // p0345c: the capabilities descriptor is loaded ONCE (module-cached) and
  // feeds every type/provider/strategy dropdown in the drawer forms.
  const { capabilities } = useCapabilities();
  const [drawer, setDrawer] = useState<DrawerState | null>(null);
  const refusal = refusalIn(error);

  const openNew = (kind: ConfigEntityKind) =>
    setDrawer({ kind, initial: blankEntity(kind), isNew: true });
  const openEdit = (kind: ConfigEntityKind, entity: StudioEntity) =>
    setDrawer({ kind, initial: entity, isNew: false });

  const onSaved = () => {
    setDrawer(null);
    void reload();
  };

  return (
    <div className="mock-shell mock-config" data-testid="config-studio">
      <main className="main">
        <div className="m-head">
          <div className="mt">
            <h1>{section === "changes" ? "Changes" : ENTITY_LABEL[section]}</h1>
            <div className="msub">
              {section === "changes"
                ? "Every config edit — who, when, what — revertible. The audit trail a hand-edited config map never had."
                : ENTITY_SUBTITLE[section]}
            </div>
          </div>
          {section !== "changes" && (
            <button
              type="button"
              className="btn primary"
              onClick={() => openNew(section)}
              data-testid={`config-new-${section}`}
            >
              <svg width="14" height="14" viewBox="0 0 16 16" fill="none" aria-hidden="true">
                <path d="M8 3v10M3 8h10" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
              </svg>
              New {ENTITY_SINGULAR[section]}
            </button>
          )}
        </div>

        {refusal ? (
          <RefusalSurface refusal={refusal} surface="the configuration catalog" />
        ) : (
          error && (
            <p data-testid="config-load-error" className="msub" style={{ color: "var(--bad)" }}>
              Failed to load configuration: {error.message}
            </p>
          )
        )}

        {section === "changes" ? (
          <ChangesView onReverted={reload} />
        ) : (
          <EntityCatalog
            kind={section}
            loading={loading}
            catalog={catalog}
            onEdit={(entity) => openEdit(section, entity)}
          />
        )}

        {drawer && (
          <EntityDrawer
            kind={drawer.kind}
            initial={drawer.initial}
            isNew={drawer.isNew}
            catalog={catalog}
            capabilities={capabilities}
            inheritedSandbox={inheritedSandbox}
            onClose={() => setDrawer(null)}
            onSaved={onSaved}
          />
        )}
      </main>
    </div>
  );
}

function EntityCatalog({
  kind,
  loading,
  catalog,
  onEdit,
}: {
  kind: ConfigEntityKind;
  loading: boolean;
  catalog: ReturnType<typeof useConfigCatalogContext>["catalog"];
  onEdit: (entity: StudioEntity) => void;
}) {
  const items = catalog[kind];
  const cards = loading ? (
    <div className="empty">Loading…</div>
  ) : items.length === 0 ? (
    <div className="empty" data-testid={`config-empty-${kind}`}>
      <div className="ei">{ENTITY_ICON[kind]}</div>
      No {ENTITY_LABEL[kind].toLowerCase()} yet. Create your first one.
    </div>
  ) : (
    items.map((entity) => (
      <EntityCard
        key={entity.id}
        kind={kind}
        entity={entity}
        catalog={catalog}
        onEdit={() => onEdit(entity)}
      />
    ))
  );

  // p0345c: the Repositories page shows BOTH worlds — the per-connection
  // DISCOVERED inventory (read-only, referenced-by badges) above the legacy
  // standalone catalog under its own section rule.
  if (kind === "repos") {
    return (
      <div data-testid="config-catalog-repos">
        <section>
          <div className="section-head">
            <h2>Discovered per connection</h2>
            <span className="sh-sub">what the discovery cache actually found — wire these as conn/Name</span>
          </div>
          {loading ? (
            <div className="empty">Loading…</div>
          ) : (
            <RepoInventory connections={catalog.connections} projects={catalog.projects} />
          )}
        </section>
        <section>
          <div className="section-head">
            <h2>Standalone catalog</h2>
            <span className="sh-sub">individually registered repos — the legacy world</span>
          </div>
          <div className="list">{cards}</div>
        </section>
      </div>
    );
  }

  return (
    <div className="list" data-testid={`config-catalog-${kind}`}>
      {cards}
    </div>
  );
}
