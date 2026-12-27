# Manual acceptance checks

All entries below are pending; this implementation session does not run builds or compile/start either application.

## WP-00 owner verification

- [ ] Restore from a fresh checkout using the pinned SDK and npm lockfile.
- [ ] Build the API solution and Angular production client using README commands.
- [ ] Confirm docs/api/wardrobe-v1.json is generated, contains the actual health controller, and contains no internal configuration.
- [ ] Start the API on loopback and confirm GET /api/v1/health returns only {"status":"ok"} and no-store.
- [ ] Start the Angular dev server and confirm /api/v1/health succeeds through port 4200 with no CORS configuration.
- [ ] Stop the API; Check again presents an accessible unavailable state without raw errors. Restart; retry recovers.
- [ ] Check keyboard order, skip link, visible focus, status announcements, sign-in shell, and absence of enabled unfinished features.
- [ ] Inspect 375, 768, and 1440 CSS-pixel widths; no horizontal scroll or duplicated navigation.
- [ ] Confirm default/fake profiles log only mode names; no external provider requests occur.
- [ ] Verify invalid mode, numeric mode, invalid limits, LAN enablement, public/empty URL, URL credentials/path/query/fragment, repeated/zero ports, and custom Kestrel endpoint settings are rejected.
- [ ] Verify fake mode is rejected outside Development/Testing and DATA_ROOT cannot be inside wwwroot or a custom configured web root.
- [ ] Verify unexpected/status-only errors use safe application/problem+json with code, traceId, and no-store, including browser Accept headers.
- [ ] Run CI after publication; record the actual run URL and outcomes.

Automated tests are excluded from the current implementation at the owner's explicit request. The specification's test-based acceptance is not claimed satisfied.

T01/T16/T22 require WP-01 resources/auth/concurrency; T18 is not accepted until actual browser checks. T20's network-free configuration groundwork is present, but there is no vision/provider flow to test yet. The full T01–T22 release matrix remains in the unchanged specification.
