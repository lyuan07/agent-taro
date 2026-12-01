# Agent Taro

Agent Taro is a self-hosted prototype that turns a GitHub issue into a draft pull request someone can review. I built it to explore how a product lead can take a change from intent to implementation while keeping control over scope and approval.

## The product decision

In an early test, a six-word request to change a website’s color triggered 15 model calls and paused for clarification before changing any code. That was too much overhead for a bounded visual edit. I made ticket creation available directly from the dashboard and gave the operator two paths:

- **Fast edit** handles small, clear changes in an isolated checkout and prepares a draft pull request for review.
- **Big edit** adds specification and review steps for changes that need more up-front analysis.

For supported static sites, the dashboard shows the current and proposed versions side by side. The reviewer can request a revision or explicitly approve the merge.

## See the work

- [Example pull request](https://github.com/lyuan07/test-website/pull/8) shows the color change and its test updates in a sandbox project.
- [Fast edit implementation](https://github.com/lyuan07/agent-taro/commit/f5766d747) shows how the execution choice is wired through the dashboard and backend.
- [Preview and approval implementation](https://github.com/lyuan07/agent-taro/commit/508582d67) shows the dashboard review flow and its server endpoints.

## Credits

I built Taro’s ticket intake, execution choices, and change-review workflow on top of Holger Leichsenring’s Agent Smith v0.187.0. The upstream project provides the orchestration and sandbox infrastructure. See [source provenance](UPSTREAM.md) and the [MIT license](LICENSE).
