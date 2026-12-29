# ADR 0017 — Isolated release verification

Status: First slice accepted by owner

Date: 2026-12-29

Use the owner-built API and browser bundle for integration, browser and performance work. A shared fixture creates a fresh disposable SQLite data root with the normal owner setup service and synthetic garment records. It starts a loopback-only HTTPS child with deterministic or disabled adapters and explicit false cloud consent. Each fixture generates its own credentials and certificate and closes the child on disposal. Database migrations remain outside the fixture.

Keep HTTPS in the harness. Integration validates the fixture’s exact certificate. Playwright pins its ephemeral public key in a disposable Chromium session and restricts browser requests to the exact fixture origin. The child passes generated credentials to Playwright through a private pipe. The benchmark emits only timings and workload information. [Release verification suite](../release-verification-suite.md)

The owner requested test source and a runnable performance fixture and excluded execution during implementation. The verification workflow is manually dispatched. Fixture output and tests remain unverified until the owner runs them.
