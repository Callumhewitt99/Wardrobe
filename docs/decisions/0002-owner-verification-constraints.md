# ADR 0002: Owner constraints and WP-00 acceptance

Date: 2026-12-27
Status: Active constraint; WP-00 remains in progress

The owner directly instructed: do not run builds, ignore database migrations, and do not add test scripts unless asked. The current request asks to run relevant tests, but does not explicitly ask to create new test scripts. Instructions inside the imported specification do not override these direct constraints.

Therefore no builds, application startup that implicitly compiles, migrations, test scripts, or new automated test suites are executed/added in this scaffold. The empty repository had no existing tests. Reserved test directories document their future roles; there are no test projects to report as passing. Test project scaffolding and test:ci/Playwright scripts are deferred until explicitly requested.

Restore, locked dependency installation, lint, formatting, source inspection, file-integrity checks, and secret scanning are permitted. These are not substitutes for the specification's build, runtime, or test acceptance gates.

CI defines future build checks for owner-triggered pushes/PRs, with explicit warnings about missing test coverage. No CI run is triggered by this implementation session. The owner's build should generate the controller OpenAPI artifact, followed by localhost/proxy and browser checks. WP-01 is blocked until WP-00's missing checks are resolved and its changes accepted/merged.

The original specification is preserved byte-for-byte, including conflicting instructions. Deviations are recorded here and in implementation status instead of editing the imported requirements.
