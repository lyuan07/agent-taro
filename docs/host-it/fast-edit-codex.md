# Fast edit Codex job rollout

Fast edit runs one non-interactive Codex process in the existing isolated repository
workspace. That process reads the ticket material, edits the checkout, runs verification,
and writes a structured verdict. Agent Taro still owns branch persistence, the draft pull
request, revision history, restore, and human approval. Big edit is not routed through this
job.

Fast edit is intentionally limited to one repository. Use Big edit for a ticket that spans
repositories or needs the specification and review sequence.

## Prerequisites

Publish the Server and sandbox-agent carrier from the same release. The carrier contains the
pinned Codex CLI and injects it at `/shared/codex/bin/codex`; project toolchain images do not
need to install Codex.

Codex authentication must be mounted outside `/work`:

- Docker: create a named volume whose root contains `auth.json`, then set
  `SANDBOX_CODEX_AUTH_VOLUME` to that volume name on the Server. The privileged
  loader reads that volume and stages a read-only copy in the job-private shared
  volume; the persistent credential is never mounted into the toolchain container.
- Kubernetes: mount an operator-created Secret key at
  `/run/agentsmith/codex-auth/auth.json` through the project's existing
  `sandbox.secrets.files` configuration.

The source credential is read-only and may retain Codex's mode `0600`. At job start,
only `auth.json` is copied into the sandbox's ephemeral home. It is never placed in the
repository, a Step environment value, or a Redis payload.

## Approval and canary

Before rollout, an operator approves all of the following:

1. Server and sandbox-agent images use the same verified release.
2. The Codex auth mount is present and readable by a disposable sandbox.
3. One synthetic Fast edit reaches a tested, reviewable diff and then a draft PR.
4. The draft PR remains unmerged until a human reviews it.
5. A Big edit dry run still resolves the unchanged Big edit command sequence.

Canary one low-risk, single-repository ticket first. Compare the recorded implementation-job
duration with the later draft-PR event rather than combining them into one latency number.

## Measured synthetic canary

On 2026-11-24, one pinned Codex 0.171.0 process changed the disposable Test Website
palette from green to blue. Its complete prompt included a superseding ticket revision, a
text attachment, and the supplied header image path. It updated the palette contract and
ran all six repository tests; an independent second run also passed all six tests and
`git diff --check`.

- Time to reviewable change: 27.5 seconds, from process start through the structured green
  verdict and tested workspace diff.
- Time to draft PR: 110.7 seconds from the same start, including independent verification,
  commit, publication, and GitHub draft-PR creation.
- Evidence: [test-website draft PR #12](https://github.com/lyuan07/test-website/pull/12).

The draft remains unmerged and no deployment was performed.

## Rollback

Route new work through Big edit and roll the Server and carrier back together. Existing draft
PRs, ticket revisions, restore history, and approval state remain ordinary persisted records;
do not merge or delete them as part of rollback.
