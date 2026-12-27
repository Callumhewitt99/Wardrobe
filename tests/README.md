# Test suites reserved

The starting repository contained no tests. The owner's direct instructions prohibit adding test scripts unless requested, so WP-00 adds no automated suites or test package scripts. No test pass is claimed.

When explicitly requested, add xUnit projects Wardrobe.UnitTests and Wardrobe.IntegrationTests to Wardrobe.sln, Angular component tests/test:ci, and a Playwright project in e2e. Pin supported versions then. Integration coverage must use real temporary SQLite, not only EF in-memory. See the specification's requirement IDs and tests T01–T22.

WP-00 needs health/ProblemDetails/configuration tests and a same-origin browser smoke check before it can be accepted. Fakes must never make paid calls or transmit personal data.
