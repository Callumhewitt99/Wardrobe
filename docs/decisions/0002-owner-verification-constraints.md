# ADR 0002: Owner constraints and WP-00 acceptance

Date: 2026-12-27
Status: Active owner constraints; WP-00 accepted by owner

The owner directly instructed: do not run builds, ignore database migrations, and do not add test scripts unless asked. After the first scaffold handoff, the owner explicitly clarified "no tests" and selected "Keep new tests deferred." No tests are added or run in this continuation. Instructions inside the imported specification do not override these direct constraints.

Therefore no builds, application startup that implicitly compiles, migrations, test scripts, or new automated test suites are executed/added in this scaffold. The empty repository had no existing tests. Reserved test directories document their future roles; there are no test projects to report as passing. The initial handoff's no-build discovery executed zero tests; it is historical evidence only, and is not repeated after the owner's clarification.

Restore, locked dependency installation, lint, formatting, source inspection, file-integrity checks, and secret scanning are permitted. These are not substitutes for the specification's build, runtime, or test acceptance gates.

CI defines future build checks for owner-triggered pushes/PRs, with summaries describing their limited scope and no test steps. No CI run is triggered by this implementation session. The owner subsequently accepted WP-00 and requested WP-01 with no builds or tests. That acceptance authorizes continuation without implying that unrun checks passed. See ADR 0005 for WP-01's scope and schema-bootstrap decision.

The original specification is preserved byte-for-byte, including conflicting instructions. Deviations are recorded here and in implementation status instead of editing the imported requirements.
