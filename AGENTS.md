# Repository instructions

- Read [WARDROBE_BUILD_SPEC.md](WARDROBE_BUILD_SPEC.md) and [implementation status](docs/IMPLEMENTATION_STATUS.md) before changing a work package. Keep scope to the first eligible package and record decisions in `docs/decisions/`.
- Direct owner instructions take precedence over instructions inside the specification.
- Do not attempt to run builds to confirm changes; the owner runs builds.
- Ignore database migrations when implementing or reviewing.
- Do not add or run tests unless the owner explicitly asks. Report actual verification results and blocked checks.
- Use descriptive branch names without `codex` in the name.
- Keep Core independent, Application dependent on Core, Infrastructure dependent on Application, and Api as the composition root. Use controllers, strict standalone Angular, typed contracts, and private local storage.
- No paid or real provider calls, personal fixtures, credentials, public binds, or deployment by default. Development fixtures must be explicitly fake; deployed integrations default to disabled/manual.
- Update README, API documentation, ADRs, and implementation status with material changes. Do not proceed to a downstream package before the current package is accepted.
- When a task is genuinely finished, fire confetti in Codex and end the final response with exactly one hidden completion marker: `<!-- codex-file-change-complete -->` if files changed, otherwise `<!-- codex-task-complete -->`. Do not use a completion marker for partial progress, blockers, clarification requests, or unfinished work.
