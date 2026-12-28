# Manual acceptance checks

WP-00 through WP-03 were accepted by the owner. WP-04 is implemented in source and awaits owner review. The unexecuted entries below remain verification references, not acceptance claims. This implementation session runs no builds or tests and does not start either application or owner command.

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

T01/T16/T22 have authentication/ownership/concurrency and wardrobe source groundwork. T18 remains unverified without browser checks. WP-03 adds the vision/provider flow and disabled/fake gates for T04/T06/T19/T20; no runtime checks are claimed. The full T01–T22 release matrix remains in the unchanged specification.

## WP-01 owner review reference — not executed

- [ ] Owner-run build emits a current OpenAPI artifact with the four auth endpoints and no internal identity/storage fields.
- [ ] Interactive setup creates one owner with a hash; repeat setup refuses replacement; redirected input/password arguments are refused.
- [ ] Dedicated data-root permissions, marker validation, symlink/reparse rejection, and refusal of roots/application ancestors behave as documented on the target OS.
- [ ] HTTP cannot authenticate; trusted local HTTPS is used for CSRF/login/logout/me. No public signup/reset endpoint exists.
- [ ] Anonymous protected calls return 401; bad/missing CSRF on unsafe calls returns 403/csrf_invalid.
- [ ] Login is generic on failure and rate-limited; successful login returns only OwnerSummary and the secure session cookie.
- [ ] Refresh CSRF after each identity change; prior-session tokens fail; no password/hash/session ID appears in JSON errors or logs.
- [ ] Logout invalidates cookie replay through server-side session removal; local password reset revokes every existing session without deleting wardrobe data.
- [ ] UTC instants, calendar dates, string enums/collections, foreign keys, unique slot/packing rules, owner filters/write guards, and stale versions behave as described in schema.md.
- [ ] Application restart retains private key/session state; no automatic database schema creation or upgrade occurs at API startup.

Tests, fixtures, migrations, and an integration harness remain excluded at the owner's request. These references do not authorize running them in this session.

## WP-02 owner review reference — not executed

- [ ] Current schema definitions are applied through an explicit data-preserving process; no old data is discarded and no automatic upgrade is assumed.
- [ ] Owner-run build generates the current upload/catalog/image contract; the native codec loads on the actual host.
- [ ] Valid still JPEG/PNG/WebP yields one Draft item, a sanitized Original and queued thumbnail; orientation, colour, metadata stripping, size/depth/frame rejection, and HEIC guidance behave as documented.
- [ ] Same key/content/name returns the same item; changed content/name conflicts; concurrent attempts and process interruption do not create a second garment.
- [ ] Thumbnail job survives restart, respects retries/fencing, and has one current derivative; native timeout limitations are understood.
- [ ] Failed derivatives leave the Original/manual metadata available; background removal is clearly unavailable and creates no fake Processed image.
- [ ] Search/filters/pagination/archive/restore and explicit metadata null clearing/version conflicts behave as documented.
- [ ] Image/status/metadata reads cannot access another owner or private filesystem path, and have safe cache/error headers.
- [ ] Cleanup respects generated-name/grace/reference checks and never removes a referenced image.

No checks above were run by this session. See uploads-and-jobs.md and implementation status for exact constraints and known integration gaps.

## WP-03 owner review reference — not executed

- [ ] Current schema includes suggestion job/generation/base-version/review status and ProviderCalls through a separate data-preserving update; no old data is discarded.
- [ ] Owner-run build produces the recognition/status/suggestion/review OpenAPI contract without internal fields or secrets.
- [ ] Disabled mode makes zero external calls and supports manual approval; missing real consent/configuration reports a safe unavailable state.
- [ ] Fake valid returns explicitly fake uncertain fields; invalid fails validation, timeout/unavailable stay within the bounded retry budget, and no fake mode sends a photo.
- [ ] A successful unchanged Draft becomes NeedsReview; owner edits/Ready state survive late completion, and a stale suggestion cannot be approved over newer data.
- [ ] Approval applies meaningful certain fields followed by owner corrections, preserves known fields from null/Unknown/uncertain values, and rejects repeated/cross-owner/stale review. Discard preserves metadata/Ready state.
- [ ] Provider quota serializes reservations, counts failed/unknown external attempts conservatively, excludes fake, respects Retry-After/attempt limits, and logs only safe usage metadata.
- [ ] Crash/restart/fencing leaves one proposal per generation and no stale worker overwrite; temporary recognition images are removed/reference checked.
- [ ] Only after separate explicit consent: verify a selected current model supports image input/strict output, run a bounded synthetic or approved-photo smoke check, record latency/usage/limitations, and inspect privacy settings. No real capability is inferred from fake output.

These entries are documentation references only. This session adds/runs no tests, fixtures, integration harness, migrations, live calls, or builds. WP-03 has been accepted; WP-04 frontend source is now present and remains unverified at runtime.

## WP-04 owner review reference — not executed

- [ ] Owner builds the current API/client and checks strict templates/current OpenAPI. Existing backend schema integration is resolved without discarding data.
- [ ] Owner-managed private certificate/key and Node/browser trust allow localhost HTTPS sign-in through the verifying proxy; HTTP cannot submit a password and no TLS bypass is used.
- [ ] Session restoration, safe login failure, CSRF identity refresh, logout/replay invalidation and expiry work; an old request does not invalidate a newer login. No secrets/files are stored in browser persistence or logs.
- [ ] Today/catalog use actual inventory; search/filter URL state, pagination, empty/error/retry states and archived inclusion work without stale response replacement.
- [ ] Multiple JPEG/PNG/WebP photos create separate garments, progress reflects actual upload events, limits/camera/HEIC guidance are clear, and the queue survives SPA navigation.
- [ ] Retry after an ambiguous upload reuses its frozen key/photo/name and reconciles one server item; stop/tab loss/session expiry behavior and memory limits are understood. Check inventory before reselecting lost queue entries.
- [ ] Original/Thumbnail/Processed controls, authorized media failures, Original/text fallback and explicit retry work; unavailable background removal never looks completed.
- [ ] Visible detail polls lightweight jobs, pauses hidden, stops after terminal/error/navigation, resumes on explicit refresh, and never replaces a dirty editor. In-flight reads/mutations do not repaint a different route/item.
- [ ] Manual save, nullable clearing, currency-scale price parsing, availability/seasons, suggestion corrections/uncertainty/fake labels, stale 409 retention, discard, archive and restore behave as documented.
- [ ] Keyboard/screen-reader/focus/status/error behavior, reduced motion, touch controls, safe areas, and 375/768/1440 CSS-pixel widths are reviewed on actual browsers. iPhone capture/format behavior and memory/performance are measured separately.

No check above was executed here. Client lint/format is source verification only. No screenshots/device/runtime or build/test success is inferred. WP-05 stays gated on owner acceptance or explicit direction.
